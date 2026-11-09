using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn;

public partial class DmnJointDiagram
{
    private DmnGraphClipboard? _clipboard;
    private (DmnElementHandle[] Elements, DmnSessionGuard Guard)? _pendingDeletion;

    internal async Task<bool> EditAsync(DmnCanvasEdit edit, DmnSessionGuard guard)
    {
        ArgumentNullException.ThrowIfNull(edit);
        ArgumentNullException.ThrowIfNull(guard);
        if (!Session.IsCurrent(guard) || EffectiveReadOnly && edit.Kind is not ("copy" or "cancel"))
        {
            await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", "The canvas source or access state changed."));
            return false;
        }

        if (edit.Kind == "cancel")
        {
            Session.ArmTool(null);
            return true;
        }
        if (Projection.DiagramHandle is not { } diagram)
            return await RejectCanvasAsync("Create or select a diagram before editing its canvas.");

        if (edit.Keys is null || edit.Keys.Length > 1000 || edit.Keys.Any(string.IsNullOrWhiteSpace)
            || edit.Points is null || edit.Points.Length > 10000
            || !double.IsFinite(edit.X) || !double.IsFinite(edit.Y)
            || !double.IsFinite(edit.Width) || !double.IsFinite(edit.Height)
            || edit.Points.Any(point => !double.IsFinite(point.X) || !double.IsFinite(point.Y))
            || edit.Edges is null || edit.Edges.Length > 1000
            || edit.Edges.Any(item => item?.Key is null || item.Points is null || item.Points.Length > 10000
                || item.Points.Any(point => point is null || !double.IsFinite(point.X) || !double.IsFinite(point.Y))))
        {
            await CompleteAsync(DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Canvas geometry is invalid or exceeds the operation limit."));
            return false;
        }

        var commands = new List<IDmnEditCommand>();
        var carriedKeys = new HashSet<string>(StringComparer.Ordinal);
        if (edit.Kind == "move")
        {
            foreach (var service in Projection.View.Shapes.Where(shape => edit.Keys.Contains(shape.Key)
                && shape.Kind == DmnDiagramShapeKind.DecisionService))
            {
                var serviceTarget = Projection.Targets[service.Key];
                if (Projection.Targets.Values.Count(target => target.SemanticHandle == serviceTarget.SemanticHandle
                    && target.OriginalDiagramElement is DmnShape) != 1)
                    return await RejectCanvasAsync("Service movement requires one unambiguous active service depiction.");
                foreach (var key in service.OutputDecisionKeys.Concat(service.InternalDecisionKeys))
                {
                    if (!Projection.Targets.TryGetValue(key, out var member) || member.SemanticHandle is not { } semantic
                        || Projection.Targets.Values.Count(target => target.SemanticHandle == semantic
                            && target.OriginalDiagramElement is DmnShape) != 1)
                        return await RejectCanvasAsync("Service movement requires unambiguous active member depictions.");
                    carriedKeys.Add(key);
                }
            }
            edit = edit with { Keys = edit.Keys.Concat(carriedKeys).Distinct(StringComparer.Ordinal).ToArray() };
        }
        DmnElementHandle? created = null;
        DmnElementHandle? createdDepiction = null;
        if (edit.Kind is "copy" or "cut" or "paste" or "duplicate" or "delete")
        {
            return await ClipboardOrDeleteAsync(edit, guard, diagram);
        }
        if (edit.Kind is "undo" or "redo")
        {
            var history = edit.Kind == "undo" ? Session.Undo(guard) : Session.Redo(guard);
            await CompleteAsync(history);
            return history.IsSuccess;
        }
        if (edit.Kind is "create" or "append")
        {
            var id = $"dmn_{Guid.NewGuid():N}";
            DmnElement? element = edit.NodeKind switch
            {
                DmnDiagramShapeKind.Decision => new DmnDecision { Id = id, Name = Localizer["Diagram.Decision"] },
                DmnDiagramShapeKind.InputData => new DmnInputData { Id = id, Name = Localizer["Diagram.InputData"] },
                DmnDiagramShapeKind.BusinessKnowledgeModel => new DmnBusinessKnowledgeModel { Id = id, Name = Localizer["Diagram.BusinessKnowledgeModel"] },
                DmnDiagramShapeKind.KnowledgeSource => new DmnKnowledgeSource { Id = id, Name = Localizer["Diagram.KnowledgeSource"] },
                DmnDiagramShapeKind.DecisionService => new DmnDecisionService { Id = id, Name = Localizer["Diagram.DecisionService"] },
                DmnDiagramShapeKind.TextAnnotation => new DmnTextAnnotation { Id = id, Text = Localizer["Diagram.TextAnnotation"] },
                _ => null,
            };
            if (element is null) return await RejectCanvasAsync("Unknown stencil tool.");
            created = element.Handle;
            var (width, height) = DmnDiagramShapeDefaults.SizeOf(edit.NodeKind);
            var shape = new DmnShape
            {
                Id = $"shape_{Guid.NewGuid():N}",
                Bounds = new DmnBounds
                {
                    X = edit.X,
                    Y = edit.Y,
                    Width = width,
                    Height = height,
                },
            };
            createdDepiction = shape.Handle;
            commands.Add(new DmnDiagramCreateNodeCommand(element, diagram, shape));
            if (element is DmnDecisionService)
                commands.Add(new DmnDiagramSetDividerCommand(diagram, shape.Handle,
                    [new DmnPoint { X = edit.X, Y = edit.Y + height / 2 },
                    new DmnPoint { X = edit.X + width, Y = edit.Y + height / 2 }]));
            if (edit.Kind == "append")
            {
                if (!TrySemantic(edit.Source, out var selected)
                    || !Projection.Targets.TryGetValue(edit.Source!, out var selectedTarget)
                    || selectedTarget.OriginalDiagramElement is not DmnShape selectedShape
                    || !DmnServiceGeometry.HasBounds(selectedShape.Bounds))
                    return await RejectCanvasAsync("Append requires an existing node with explicit bounds.");
                var selectedElement = DiagramCommandSupport.FindSemantic(Session.Document, selected);
                DmnRelationshipKind relationship;
                bool incoming;
                if (element is DmnInputData && selectedElement is DmnDecision)
                    (relationship, incoming) = (DmnRelationshipKind.InformationRequirement, true);
                else if (element is DmnKnowledgeSource && selectedElement is DmnDecision or DmnBusinessKnowledgeModel or DmnKnowledgeSource)
                    (relationship, incoming) = (DmnRelationshipKind.AuthorityRequirement, true);
                else if (element is DmnDecision && selectedElement is DmnDecision or DmnInputData)
                    (relationship, incoming) = (DmnRelationshipKind.InformationRequirement, false);
                else if (element is DmnDecision && selectedElement is DmnBusinessKnowledgeModel or DmnDecisionService)
                    (relationship, incoming) = (DmnRelationshipKind.KnowledgeRequirement, false);
                else if (element is DmnDecision && selectedElement is DmnKnowledgeSource)
                    (relationship, incoming) = (DmnRelationshipKind.AuthorityRequirement, false);
                else return await RejectCanvasAsync("The selected node does not support this append action.");
                var existing = Projection.View.Shapes.Single(item => item.Key == edit.Source);
                var appended = new DmnDiagramShape
                {
                    Key = string.Empty,
                    Kind = edit.NodeKind,
                    Bounds = new DmnDiagramBounds(edit.X, edit.Y, width, height),
                };
                var points = AppendWaypoints(incoming ? appended : existing, incoming ? existing : appended,
                    Projection.View.UseAlternativeInputDataShape);
                commands.Add(new DmnDiagramConnectCommand(relationship, incoming ? element.Handle : selected,
                    incoming ? selected : element.Handle, new DmnRequirement { Id = $"requirement_{Guid.NewGuid():N}" },
                    diagram, new DmnEdge { Id = $"edge_{Guid.NewGuid():N}", Waypoints = points }));
            }
        }
        else if (edit.Kind == "connect")
        {
            if (!TrySemantic(edit.Source, out var source) || !TrySemantic(edit.Target, out var target))
                return await RejectCanvasAsync("Connection endpoints no longer exist.");
            DmnElement relationship = edit.RelationshipKind == DmnRelationshipKind.Association
                ? new DmnAssociation { Id = $"association_{Guid.NewGuid():N}" }
                : new DmnRequirement { Id = $"requirement_{Guid.NewGuid():N}" };
            if (edit.Points.Length < 2) return await RejectCanvasAsync("A connection requires at least two waypoints.");
            commands.Add(new DmnDiagramConnectCommand(edit.RelationshipKind, source, target, relationship, diagram, new DmnEdge
            {
                Id = $"edge_{Guid.NewGuid():N}",
                Waypoints = edit.Points.Select(point => new DmnPoint { X = point.X, Y = point.Y }).ToImmutableArray(),
            }));
        }
        else
        {
            if (edit.Keys.Length == 0) return await RejectCanvasAsync("Select a canvas element first.");
            foreach (var key in edit.Keys.Distinct())
            {
                if (!Projection.Targets.TryGetValue(key, out var target) || target.DiagramElementHandle is not { } depiction)
                    return await RejectCanvasAsync("The selected depiction no longer exists.");
                switch (edit.Kind)
                {
                    case "move" when target.OriginalDiagramElement is DmnShape { Bounds: { X: { } x, Y: { } y } }:
                        commands.Add(new DmnDiagramMoveShapeCommand(diagram, depiction, x + edit.X, y + edit.Y));
                        break;
                    case "resize" when target.OriginalDiagramElement is DmnShape:
                        if (Projection.View.Shapes.Any(shape => shape.Key == key
                            && shape.Kind == DmnDiagramShapeKind.DecisionService && shape.IsCollapsed != true))
                        {
                            var service = (DmnShape)target.OriginalDiagramElement;
                            var adjustment = new DmnDiagramAdjustServiceCommand(diagram, depiction,
                                DmnServiceGeometry.DividerY(service),
                                new DmnBounds { X = edit.X, Y = edit.Y, Width = edit.Width, Height = edit.Height });
                            var adjusted = adjustment.Apply(Session.Document);
                            if (!adjusted.IsSuccess)
                            {
                                await CompleteAsync(adjusted);
                                return false;
                            }
                            DiagramCommandSupport.TryDiagram(adjusted.Document!, diagram, out var adjustedDiagram, out _);
                            var final = adjustedDiagram.Elements.OfType<DmnShape>().Single(shape => shape.Handle == depiction).Bounds!;
                            if (edit.X != final.X || edit.Y != final.Y || edit.Width != final.Width || edit.Height != final.Height)
                                edit = edit with { X = final.X!.Value, Y = final.Y!.Value, Width = final.Width!.Value, Height = final.Height!.Value, Edges = [] };
                            commands.Add(adjustment);
                        }
                        else commands.Add(new DmnDiagramResizeShapeCommand(diagram, depiction, edit.Width, edit.Height, edit.X, edit.Y));
                        break;
                    case "divider" when target.OriginalDiagramElement is DmnShape:
                        commands.Add(new DmnDiagramAdjustServiceCommand(diagram, depiction, edit.Y));
                        break;
                    case "waypoints" when target.OriginalDiagramElement is DmnEdge edge:
                        if (edit.Points.Length < 2) return await RejectCanvasAsync("An edge requires at least two waypoints.");
                        if (!ValidOriginalIndices(edge, edit.Points)) return await RejectCanvasAsync("The waypoint source identities are invalid.");
                        commands.Add(new DmnDiagramSetWaypointsCommand(diagram, depiction, EditedWaypoints(edge, edit.Points)));
                        break;
                    case "rename" when target.OriginalDiagramElement?.Label?.Text is not null:
                        commands.Add(new DmnDiagramSetLabelTextCommand(diagram, depiction, edit.Text ?? string.Empty));
                        break;
                    case "rename" when target.SemanticHandle is { } semantic:
                        commands.Add(new DmnDiagramRenameElementCommand(semantic, edit.Text ?? string.Empty));
                        break;
                    case "label":
                        commands.Add(new DmnDiagramSetLabelBoundsCommand(diagram, depiction, edit.X, edit.Y, edit.Width, edit.Height));
                        break;
                    case "removeDepiction":
                        commands.Add(new DmnDiagramDeleteDepictionCommand(diagram, depiction));
                        break;
                    case "reconnect" when target.OriginalDiagramElement is DmnEdge reconnectEdge:
                        if (!TrySemantic(edit.Source, out var sourceHandle) || !TrySemantic(edit.Target, out var targetHandle))
                            return await RejectCanvasAsync("Connection endpoints no longer exist.");
                        commands.Add(new DmnDiagramReconnectCommand(diagram, depiction, sourceHandle, targetHandle));
                        if (edit.Points.Length < 2 || !ValidOriginalIndices(reconnectEdge, edit.Points))
                            return await RejectCanvasAsync("Reconnection requires explicit waypoints with valid source identities.");
                        commands.Add(new DmnDiagramSetWaypointsCommand(diagram, depiction, EditedWaypoints(reconnectEdge, edit.Points)));
                        break;
                    default:
                        return await RejectCanvasAsync("This canvas operation does not apply to the selected element.");
                }
            }
        }

        if (edit.Kind is "move" or "resize")
        {
            AddIncidentGeometry(commands, edit, diagram);
        }

        IDmnEditCommand command = new DmnCompoundCommand(commands);
        if (edit.Kind is "create" or "append" or "move" or "resize")
        {
            var placed = createdDepiction is { } newShape ? ImmutableArray.Create(newShape)
                : edit.Keys.Where(key => !carriedKeys.Contains(key))
                    .Select(key => Projection.Targets[key].DiagramElementHandle!.Value).ToImmutableArray();
            command = new DmnDiagramContainerPlacementCommand(command, diagram, placed,
                PreventCollisions: edit.Kind is "create" or "append" && EditingOptions.PreventCollisions,
                CollisionClearance: EditingOptions.CollisionClearance,
                GrowServices: edit.Kind is "create" or "append" or "move");
        }
        var result = Session.Execute(command, guard);
        if (result.IsSuccess && created is { } handle)
        {
            Session.ArmTool(null);
            Session.Select(new DmnEditorSelection(handle, diagram, createdDepiction));
        }

        await CompleteAsync(result);
        return result.IsSuccess;
    }

    private static ImmutableArray<DmnPoint> AppendWaypoints(DmnDiagramShape first, DmnDiagramShape last, bool alternativeInput)
    {
        var source = first.Bounds!.Value;
        var target = last.Bounds!.Value;
        var start = DmnDiagramBoundary.Point(first, new DmnDiagramPoint(target.X + target.Width / 2, target.Y + target.Height / 2), alternativeInput);
        var end = DmnDiagramBoundary.Point(last, new DmnDiagramPoint(source.X + source.Width / 2, source.Y + source.Height / 2), alternativeInput);
        return [new DmnPoint { X = start.X, Y = start.Y }, new DmnPoint { X = end.X, Y = end.Y }];
    }

    private static bool ValidOriginalIndices(DmnEdge edge, DmnCanvasPoint[] points) =>
        points.All(point => point.OriginalIndex is null || point.OriginalIndex >= 0 && point.OriginalIndex < edge.Waypoints.Length)
        && points.Where(point => point.OriginalIndex is not null).Select(point => point.OriginalIndex).Distinct().Count()
            == points.Count(point => point.OriginalIndex is not null);

    private static ImmutableArray<DmnPoint> EditedWaypoints(DmnEdge edge, DmnCanvasPoint[] points) =>
        points.Select(point => point.OriginalIndex is { } index
            ? edge.Waypoints[index] with { X = point.X, Y = point.Y }
            : new DmnPoint { X = point.X, Y = point.Y }).ToImmutableArray();

    private async Task<bool> ClipboardOrDeleteAsync(DmnCanvasEdit edit, DmnSessionGuard guard, DmnElementHandle diagram)
    {
        var handles = new List<DmnElementHandle>();
        foreach (var key in edit.Keys.Distinct())
        {
            if (!TrySemantic(key, out var handle)) return await RejectCanvasAsync("The selected semantic element cannot be resolved.");
            handles.Add(handle);
        }

        if (edit.Kind == "delete")
        {
            if (handles.Count == 0) return await RejectCanvasAsync("Select elements to delete.");
            _pendingDeletion = (handles.Distinct().ToArray(), guard);
            await InvokeAsync(StateHasChanged);
            return true;
        }

        IDmnEditCommand command;
        DmnGraphClipboard? captured = null;
        if (edit.Kind is "copy" or "cut")
        {
            var capture = DmnGraphClipboard.Capture(Session.Document, diagram, handles);
            if (capture.Clipboard is not { } clipboard)
            {
                await CompleteAsync(DmnEditResult.Reject(capture.ErrorCode!, capture.Message!));
                return false;
            }
            captured = clipboard;
            if (edit.Kind == "copy")
            {
                _clipboard = clipboard;
                await CompleteAsync(DmnEditResult.NoChange(Session.Document));
                return true;
            }
            command = new DmnDiagramDeleteElementsCommand(handles);
        }
        else if (edit.Kind == "paste")
        {
            if (_clipboard is null) return await RejectCanvasAsync("The editor clipboard is empty.");
            command = new DmnDiagramPasteCommand(_clipboard, diagram, edit.X, edit.Y);
        }
        else
        {
            command = new DmnDiagramDuplicateCommand(diagram, handles, edit.X, edit.Y);
        }

        var originalHandles = Session.Document.DiagramInterchange!.Diagrams
            .SelectMany(item => item.Elements).Select(item => item.Handle).ToHashSet();
        if (edit.Kind is "paste" or "duplicate")
            command = new DmnDiagramContainerPlacementCommand(command, diagram, [], IncludeNewShapes: true,
                PreventCollisions: edit.Kind == "paste" && EditingOptions.PreventCollisions,
                CollisionClearance: EditingOptions.CollisionClearance);
        var result = Session.Execute(command, guard);
        if (result.IsSuccess)
        {
            if (captured is not null) _clipboard = captured;
            if (edit.Kind is "paste" or "duplicate")
            {
                var projection = DmnDiagramProjector.Project(Session.Document, diagram);
                Session.SelectMany(projection.Targets.Values.Where(target =>
                    target.DiagramElementHandle is { } handle && !originalHandles.Contains(handle))
                    .Select(target => new DmnEditorSelection(target.SemanticHandle, diagram, target.DiagramElementHandle)));
            }
        }
        await CompleteAsync(result);
        return result.IsSuccess;
    }

    private async Task ConfirmCanvasDeletionAsync()
    {
        if (_pendingDeletion is not { } pending) return;
        _pendingDeletion = null;
        var result = EffectiveReadOnly
            ? DmnEditResult.Reject("DMN_READ_ONLY", "The diagram is read-only.")
            : Session.Execute(new DmnDiagramDeleteElementsCommand(pending.Elements), pending.Guard);
        await CompleteAsync(result);
        await FocusAsync();
    }

    private async Task CancelCanvasDeletionAsync()
    {
        _pendingDeletion = null;
        await FocusAsync();
    }

    private void AddIncidentGeometry(List<IDmnEditCommand> commands, DmnCanvasEdit edit, DmnElementHandle diagram)
    {
        var moved = edit.Keys.ToHashSet(StringComparer.Ordinal);
        foreach (var key in moved)
        {
            if (!Projection.Targets.TryGetValue(key, out var target) || target.DiagramElementHandle is not { } shapeHandle
                || target.OriginalDiagramElement is not DmnShape shape) continue;
            if (edit.Kind == "move" && shape.Label?.Bounds is { X: { } lx, Y: { } ly, Width: { } lw, Height: { } lh })
                commands.Add(new DmnDiagramSetLabelBoundsCommand(diagram, shapeHandle, lx + edit.X, ly + edit.Y, lw, lh));
            if (shape.DividerLine is { } divider && shape.Bounds is { X: { } x, Y: { } y, Width: > 0, Height: > 0 } bounds)
            {
                if (edit.Kind == "resize"
                    && Projection.View.Shapes.Any(item => item.Key == key
                        && item.Kind == DmnDiagramShapeKind.DecisionService && item.IsCollapsed != true)) continue;
                var points = divider.Waypoints.Select(point => edit.Kind == "move"
                    ? point with { X = point.X + edit.X, Y = point.Y + edit.Y }
                    : point with
                    {
                        X = edit.X + (point.X - x) * edit.Width / bounds.Width,
                        Y = edit.Y + (point.Y - y) * edit.Height / bounds.Height,
                    }).ToImmutableArray();
                commands.Add(new DmnDiagramSetDividerCommand(diagram, shapeHandle, points));
            }
        }
        var explicitEdges = edit.Edges.GroupBy(item => item.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last().Points, StringComparer.Ordinal);
        foreach (var edge in Projection.View.Edges)
        {
            if (edge.Waypoints.Length < 2 || !Projection.Targets.TryGetValue(edge.Key, out var target)
                || target.OriginalDiagramElement is not DmnEdge original
                || target.DiagramElementHandle is not { } edgeHandle) continue;
            var sourceMoved = edge.SourceShapeKey is { } sourceKey && moved.Contains(sourceKey);
            var targetMoved = edge.TargetShapeKey is { } targetKey && moved.Contains(targetKey);
            if (!sourceMoved && !targetMoved) continue;
            if (edit.Kind == "move" && sourceMoved && targetMoved
                && original.Label?.Bounds is { X: { } labelX, Y: { } labelY, Width: { } labelWidth, Height: { } labelHeight })
                commands.Add(new DmnDiagramSetLabelBoundsCommand(diagram, edgeHandle,
                    labelX + edit.X, labelY + edit.Y, labelWidth, labelHeight));
            if (explicitEdges.TryGetValue(edge.Key, out var explicitPoints) && explicitPoints.Length == original.Waypoints.Length
                && explicitPoints.All(point => point.OriginalIndex is not null) && ValidOriginalIndices(original, explicitPoints))
            {
                commands.Add(new DmnDiagramSetWaypointsCommand(diagram, edgeHandle, EditedWaypoints(original, explicitPoints)));
                continue;
            }
            var points = original.Waypoints.Select((point, index) =>
            {
                if (edit.Kind == "move")
                {
                    return sourceMoved && targetMoved || sourceMoved && index == 0 || targetMoved && index == original.Waypoints.Length - 1
                        ? point with { X = point.X + edit.X, Y = point.Y + edit.Y } : point;
                }

                var key = index == 0 && sourceMoved ? edge.SourceShapeKey
                    : index == original.Waypoints.Length - 1 && targetMoved ? edge.TargetShapeKey : null;
                if (key is null || !Projection.Targets.TryGetValue(key, out var shapeTarget)
                    || shapeTarget.OriginalDiagramElement is not DmnShape { Bounds: { X: { } x, Y: { } y, Width: > 0, Height: > 0 } bounds }
                    || point.X is not { } px || point.Y is not { } py) return point;
                return point with { X = edit.X + (px - x) * edit.Width / bounds.Width, Y = edit.Y + (py - y) * edit.Height / bounds.Height };
            }).ToImmutableArray();
            commands.Add(new DmnDiagramSetWaypointsCommand(diagram, edgeHandle, points));
        }
    }
    internal async Task<DmnSessionGuard?> SelectManyAsync(string[] keys, DmnSessionGuard guard)
    {
        if (keys is null || keys.Length > 1000 || !Session.IsCurrent(guard)) return null;
        var selection = new List<DmnEditorSelection>();
        foreach (var key in keys.Distinct())
        {
            if (!Projection.Targets.TryGetValue(key, out var target)) return null;
            selection.Add(new DmnEditorSelection(target.SemanticHandle, Projection.DiagramHandle, target.DiagramElementHandle));
        }

        if (!Session.SelectMany(selection)) return null;
        await InvokeAsync(StateHasChanged);
        return Session.CaptureGuard();
    }

    private bool TrySemantic(string? key, out DmnElementHandle semantic)
    {
        if (key is not null && Projection.Targets.TryGetValue(key, out var target) && target.SemanticHandle is { } handle)
        {
            semantic = handle;
            return true;
        }
        semantic = default;
        return false;
    }

    private async Task<bool> RejectCanvasAsync(string message)
    {
        await CompleteAsync(DmnEditResult.Reject("DMN_CANVAS_OPERATION", message));
        return false;
    }
}
