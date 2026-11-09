using System.Text.Json;
using Bunit;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editor;

public sealed class DmnCanvasEditorTests : BunitContext
{
    private const string Source = """
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
          xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
          xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/"
          xmlns:di="http://www.omg.org/spec/DMN/20180521/DI/"
          xmlns:t="urn:canvas" xmlns:v="urn:vendor" id="defs" namespace="urn:canvas">
          <inputData id="input" name="Applicant"/>
          <decision id="decision" name="Eligibility">
            <informationRequirement id="requirement"><requiredInput href="#input"/></informationRequirement>
          </decision>
          <dmndi:DMNDI><dmndi:DMNDiagram id="diagram">
            <dmndi:DMNShape id="inputShape" dmnElementRef="t:input">
              <dc:Bounds x="10" y="20" width="100" height="60" v:retain="yes"/>
            </dmndi:DMNShape>
            <dmndi:DMNShape id="decisionShape" dmnElementRef="t:decision">
              <dc:Bounds x="300" y="200" width="120" height="80"/>
            </dmndi:DMNShape>
            <dmndi:DMNEdge id="edge" dmnElementRef="t:requirement">
              <di:waypoint x="110" y="50"/><di:waypoint x="200" y="50"/><di:waypoint x="300" y="240"/>
            </dmndi:DMNEdge>
          </dmndi:DMNDiagram></dmndi:DMNDI>
        </definitions>
        """;

    public DmnCanvasEditorTests()
    {
        Services.AddDmnEditor();
        JSInterop.SetupDmnComponents();
    }

    [Theory]
    [InlineData(DmnDiagramShapeKind.Decision)]
    [InlineData(DmnDiagramShapeKind.InputData)]
    [InlineData(DmnDiagramShapeKind.BusinessKnowledgeModel)]
    [InlineData(DmnDiagramShapeKind.KnowledgeSource)]
    [InlineData(DmnDiagramShapeKind.DecisionService)]
    [InlineData(DmnDiagramShapeKind.TextAnnotation)]
    public async Task StencilPlacementCreatesExplicitGeometryAndOneUndoStep(DmnDiagramShapeKind kind)
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>();
        var original = session.Document;
        var bridge = new DmnJointDiagramEventBridge(canvas.Instance);

        var accepted = await editor.InvokeAsync(() => bridge.EditAsync(
            new DmnCanvasEdit { Kind = "create", NodeKind = kind, X = -615.25, Y = 42.5 }, session.CaptureGuard()));

        Assert.True(accepted);
        var shape = Assert.IsType<DmnShape>(session.Document.DiagramInterchange!.Diagrams[0].Elements.Last());
        Assert.Equal(-615.25, shape.Bounds?.X);
        Assert.Equal(42.5, shape.Bounds?.Y);
        var (width, height) = DmnDiagramShapeDefaults.SizeOf(kind);
        Assert.Equal(width, shape.Bounds?.Width);
        Assert.Equal(height, shape.Bounds?.Height);
        Assert.Equal(shape.Handle, session.Selection?.DiagramElement);
        Assert.True(session.Undo().IsSuccess);
        Assert.Same(original, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void HighlightDropTargetIsOnByDefaultAndForwardedToCanvas()
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        Assert.True(editor.FindComponent<DmnJointDiagram>().Instance.HighlightDropTarget);

        editor.Render(parameters => parameters.Add(item => item.HighlightDropTarget, false));

        Assert.False(editor.FindComponent<DmnJointDiagram>().Instance.HighlightDropTarget);
    }

    [Fact]
    public void EditingOptionsUpdateAndExplicitLegacyHighlightWins()
    {
        using var session = CreateSession();
        var options = DmnEditingOptions.Default with { HighlightDropTarget = false, GridSize = 25d };
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session).Add(item => item.EditingOptions, options));
        var canvas = editor.FindComponent<DmnJointDiagram>();
        Assert.Same(options, canvas.Instance.EditingOptions);
        Assert.False(canvas.Instance.HighlightDropTarget);

        var updated = options with { GridSize = 5d };
        editor.Render(parameters => parameters
            .Add(item => item.EditingOptions, updated).Add(item => item.HighlightDropTarget, true));

        Assert.Same(updated, canvas.Instance.EditingOptions);
        Assert.True(canvas.Instance.HighlightDropTarget);
    }

    [Fact]
    public void StandaloneCanvasSerializesEffectiveOptionsAndAcceptsUpdates()
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var projection = editor.FindComponent<DmnJointDiagram>().Instance.Projection;
        var options = DmnEditingOptions.Default with
        {
            GridSize = 25d,
            HighlightDropTarget = false,
            Keyboard = DmnKeyboardOptions.Default with { Bindings = [new("copy", "k", Primary: true)] },
        };
        var canvas = Render<DmnJointDiagram>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.Projection, projection)
            .Add(item => item.EditingOptions, options)
            .Add(item => item.HighlightDropTarget, true));

        var mount = JSInterop.Invocations.Last(item => item.Identifier == "mountDmnJointDiagram");
        var serialized = JsonSerializer.SerializeToElement(mount.Arguments[5], JsonSerializerOptions.Web);
        Assert.True(serialized.GetProperty("highlightDropTarget").GetBoolean());
        var editing = serialized.GetProperty("editing");
        Assert.True(editing.GetProperty("highlightDropTarget").GetBoolean());
        Assert.Equal(25d, editing.GetProperty("gridSize").GetDouble());
        Assert.Equal("copy", editing.GetProperty("keyboard").GetProperty("bindings")[0].GetProperty("command").GetString());

        canvas.Render(parameters => parameters.Add(item => item.EditingOptions, options with { GridSize = 5d }));

        var update = JSInterop.Invocations.Last(item => item.Identifier is "updateDmnJointDiagram" or "patchDmnJointDiagram");
        serialized = JsonSerializer.SerializeToElement(update.Arguments[4], JsonSerializerOptions.Web);
        Assert.Equal(5d, serialized.GetProperty("editing").GetProperty("gridSize").GetDouble());
        Assert.True(serialized.GetProperty("highlightDropTarget").GetBoolean());
    }

    [Fact]
    public async Task GroupMoveCommitsIncidentGeometryAtomicallyAndPreservesVendorContent()
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>();
        var bridge = new DmnJointDiagramEventBridge(canvas.Instance);
        var keys = canvas.Instance.Projection.View.Shapes.Select(item => item.Key).ToArray();
        var before = session.Document;
        var selectionGuard = await editor.InvokeAsync(() => bridge.SelectManyAsync(keys, session.CaptureGuard()));
        Assert.NotNull(selectionGuard);
        Assert.Equal(2, session.CanvasSelection.Length);
        Assert.Equal(session.CanvasSelection.Last(), session.Selection);

        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(
            new DmnCanvasEdit { Kind = "move", Keys = keys, X = 30, Y = -10 }, selectionGuard)));

        var diagram = session.Document.DiagramInterchange!.Diagrams[0];
        var first = Assert.IsType<DmnShape>(diagram.Elements[0]);
        Assert.Equal(40, first.Bounds?.X);
        Assert.Equal(10, first.Bounds?.Y);
        var edge = Assert.IsType<DmnEdge>(diagram.Elements[2]);
        var originalEdge = Assert.IsType<DmnEdge>(before.DiagramInterchange!.Diagrams[0].Elements[2]);
        Assert.Equal(originalEdge.Waypoints.Select(point => point.X + 30), edge.Waypoints.Select(point => point.X));
        Assert.Equal(originalEdge.Waypoints.Select(point => point.Y - 10), edge.Waypoints.Select(point => point.Y));
        var xml = DmnXmlWriter.Write(session.Document);
        Assert.True(xml.Success);
        Assert.Contains("v:retain=\"yes\"", System.Text.Encoding.UTF8.GetString(xml.Bytes!), StringComparison.Ordinal);
        Assert.True(session.Undo().IsSuccess);
        Assert.Same(before, session.Document);
    }

    [Fact]
    public async Task StaleAndReadOnlyGesturesNeverChangeDocument()
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>();
        var bridge = new DmnJointDiagramEventBridge(canvas.Instance);
        var guard = session.CaptureGuard();
        var original = session.Document;
        await editor.InvokeAsync(() => session.SetReadOnly(true));
        var edit = new DmnCanvasEdit { Kind = "create", NodeKind = DmnDiagramShapeKind.Decision, X = 1, Y = 2 };

        Assert.False(await editor.InvokeAsync(() => bridge.EditAsync(edit, guard)));
        Assert.False(await editor.InvokeAsync(() => bridge.EditAsync(edit, session.CaptureGuard())));
        Assert.Same(original, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public async Task InvalidGeometryAndUnknownToolsAreRejectedWithoutHistory()
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var bridge = new DmnJointDiagramEventBridge(editor.FindComponent<DmnJointDiagram>().Instance);
        Assert.False(await editor.InvokeAsync(() => bridge.EditAsync(
            new DmnCanvasEdit { Kind = "create", NodeKind = DmnDiagramShapeKind.Unknown }, session.CaptureGuard())));
        Assert.False(await editor.InvokeAsync(() => bridge.EditAsync(
            new DmnCanvasEdit { Kind = "create", NodeKind = DmnDiagramShapeKind.Decision, X = double.NaN }, session.CaptureGuard())));
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void StencilArmsSharedToolWithoutOwningJavaScript()
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var stencil = editor.FindComponent<DmnStencilPanel>();
        var invocations = JSInterop.Invocations.Count;
        stencil.Find("[data-dmn-stencil='1']").Click();
        Assert.Equal(DmnDiagramShapeKind.Decision, session.ArmedTool);
        stencil.Find("[data-dmn-stencil='1']").Click();
        Assert.Null(session.ArmedTool);
        Assert.DoesNotContain(JSInterop.Invocations.Skip(invocations), invocation => invocation.Identifier.Contains("stencil", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task WaypointInsertionRetainsUnchangedSourceIdentitiesAndVendorMetadata()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(
            Source.Replace("x=\"200\" y=\"50\"", "x=\"200\" y=\"50\" v:retain=\"bend\"", StringComparison.Ordinal)).Document, "points");
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var before = session.Document;
        var original = Assert.IsType<DmnEdge>(before.DiagramInterchange!.Diagrams[0].Elements[2]);
        var key = Assert.Single(canvas.Projection.View.Edges).Key;

        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit
        {
            Kind = "waypoints",
            Keys = [key],
            Points = [new(110, 50, 0), new(150, 70), new(200, 50, 1), new(300, 240, 2)],
        }, session.CaptureGuard())));

        var edge = Assert.IsType<DmnEdge>(session.Document.DiagramInterchange!.Diagrams[0].Elements[2]);
        Assert.Equal(original.Waypoints[1].Handle, edge.Waypoints[2].Handle);
        Assert.NotEqual(original.Waypoints[1].Handle, edge.Waypoints[1].Handle);
        var xml = System.Text.Encoding.UTF8.GetString(DmnXmlWriter.Write(session.Document).Bytes!);
        Assert.Contains("x=\"200\" y=\"50\" v:retain=\"bend\"", xml, StringComparison.Ordinal);
        Assert.True(session.Undo().IsSuccess);
        Assert.Same(before, session.Document);
    }

    [Fact]
    public async Task RenameEditsVisibleLabelOverrideWithoutChangingSemanticName()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Source.Replace(
            "<dc:Bounds x=\"300\" y=\"200\" width=\"120\" height=\"80\"/>",
            "<dc:Bounds x=\"300\" y=\"200\" width=\"120\" height=\"80\"/><dmndi:DMNLabel><dmndi:Text>Override</dmndi:Text></dmndi:DMNLabel>",
            StringComparison.Ordinal)).Document, "labels");
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var key = canvas.Projection.View.Shapes.Single(item => item.SemanticId == "decision").Key;
        Assert.True(await editor.InvokeAsync(() => new DmnJointDiagramEventBridge(canvas).EditAsync(
            new DmnCanvasEdit { Kind = "rename", Keys = [key], Text = "New override" }, session.CaptureGuard())));
        Assert.Equal("Eligibility", session.Document.DrgElements.Single(item => item.Id == "decision").Name);
        var projection = DmnDiagramProjector.Project(session.Document);
        Assert.Equal("New override", projection.View.Shapes.Single(item => item.Key == key).Label);
        Assert.Contains("New override", System.Text.Encoding.UTF8.GetString(DmnXmlWriter.Write(session.Document).Bytes!), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedClipboardPastesClosedGraphInOneHistoryStep()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Source.Replace(" v:retain=\"yes\"", "", StringComparison.Ordinal)).Document, "clipboard");
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var keys = canvas.Projection.View.Shapes.Select(item => item.Key).ToArray();
        var before = session.Document;
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit { Kind = "copy", Keys = keys }, session.CaptureGuard())));
        Assert.False(session.CanUndo);
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit { Kind = "paste", X = 600, Y = 40 }, session.CaptureGuard())));
        Assert.Equal(4, session.Document.DrgElements.Length);
        Assert.Equal(6, session.Document.DiagramInterchange!.Diagrams[0].Elements.Length);
        Assert.Equal(3, session.CanvasSelection.Length);
        Assert.True(session.Undo().IsSuccess);
        Assert.Same(before, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public async Task DeletionRequiresConfirmationAndRechecksCapturedGuard()
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var key = canvas.Projection.View.Shapes.Single(item => item.SemanticId == "decision").Key;
        var before = session.Document;
        var request = new DmnCanvasEdit { Kind = "delete", Keys = [key] };
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(request, session.CaptureGuard())));
        Assert.Same(before, session.Document);
        editor.Find("[data-dmn-cancel]").Click();
        Assert.Empty(editor.FindAll("[role='alertdialog']"));
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(request, session.CaptureGuard())));
        var decision = session.Document.DrgElements.Single(item => item.Id == "decision");
        await editor.InvokeAsync(() => session.Execute(new DmnDiagramRenameElementCommand(decision.Handle, "Newer")));
        var newer = session.Document;
        editor.Find("[role='alertdialog'] button:not([data-dmn-cancel])").Click();
        Assert.Same(newer, session.Document);
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(request, session.CaptureGuard())));
        editor.Find("[role='alertdialog'] button:not([data-dmn-cancel])").Click();
        Assert.DoesNotContain(session.Document.DrgElements, item => item.Id == "decision");
        Assert.True(session.Undo().IsSuccess);
        Assert.Same(newer, session.Document);
    }

    [Fact]
    public async Task CancelDisarmsStencilWithoutAnExistingDiagram()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" namespace="urn:empty" id="defs"/>
            """).Document, "empty");
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        await editor.InvokeAsync(() => session.ArmTool(DmnDiagramShapeKind.Decision));
        var bridge = new DmnJointDiagramEventBridge(editor.FindComponent<DmnJointDiagram>().Instance);
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit { Kind = "cancel" }, session.CaptureGuard())));
        Assert.Null(session.ArmedTool);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public async Task ReconnectCommitsSemanticSourceAndEndpointGeometryAsOneUndoStep()
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit
        {
            Kind = "create",
            NodeKind = DmnDiagramShapeKind.InputData,
            X = 600,
            Y = 80,
        }, session.CaptureGuard())));
        var before = session.Document;
        var added = before.DrgElements.Last();
        var view = DmnDiagramProjector.Project(before).View;
        var source = view.Shapes.Single(item => item.SemanticId == added.Id).Key;
        var target = view.Shapes.Single(item => item.SemanticId == "decision").Key;
        var edge = Assert.Single(view.Edges);
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit
        {
            Kind = "reconnect",
            Keys = [edge.Key],
            Source = source,
            Target = target,
            Points = [new(680, 160, 0), new(200, 50, 1), new(300, 240, 2)],
        }, session.CaptureGuard())));
        var requirement = Assert.Single(session.Document.DrgElements.Single(item => item.Id == "decision").Requirements);
        Assert.Equal($"#{added.Id}", requirement.Source?.Href);
        var updated = Assert.IsType<DmnEdge>(session.Document.DiagramInterchange!.Diagrams[0].Elements[2]);
        var original = Assert.IsType<DmnEdge>(before.DiagramInterchange!.Diagrams[0].Elements[2]);
        Assert.Equal(original.Handle, updated.Handle);
        Assert.Equal(680, updated.Waypoints[0].X);
        Assert.Equal(original.Waypoints[0].Handle, updated.Waypoints[0].Handle);
        Assert.True(session.Undo().IsSuccess);
        Assert.Same(before, session.Document);
    }

    [Fact]
    public async Task ServiceTransformsKeepDividerAndLabelGeometryTogetherWithoutChangingMembership()
    {
        using var session = CreateSession();
        var diagram = session.Document.DiagramInterchange!.Diagrams[0].Handle;
        var service = new DmnDecisionService { Id = "service", Name = "Service" };
        var shape = new DmnShape { Id = "serviceShape", Bounds = new DmnBounds { X = 500, Y = 300, Width = 200, Height = 100 } };
        Assert.True(session.Execute(new DmnDiagramCreateNodeCommand(service, diagram, shape)).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramSetLabelBoundsCommand(diagram, shape.Handle, 510, 310, 160, 20)).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramSetDividerCommand(diagram, shape.Handle,
            [new DmnPoint { X = 500, Y = 350 }, new DmnPoint { X = 700, Y = 350 }])).IsSuccess);
        var before = session.Document;
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var key = canvas.Projection.View.Shapes.Single(item => item.SemanticId == "service").Key;
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(
            new DmnCanvasEdit { Kind = "move", Keys = [key], X = 20, Y = 30 }, session.CaptureGuard())));
        var moved = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().Single(item => item.Handle == shape.Handle);
        Assert.Equal(530, moved.Label?.Bounds?.X);
        Assert.Equal(340, moved.Label?.Bounds?.Y);
        Assert.Equal(520, moved.DividerLine?.Waypoints[0].X);
        Assert.Equal(380, moved.DividerLine?.Waypoints[0].Y);
        Assert.True(await editor.InvokeAsync(() => session.Undo().IsSuccess));
        Assert.Same(before, session.Document);
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(
            new DmnCanvasEdit { Kind = "resize", Keys = [key], X = 500, Y = 300, Width = 400, Height = 200 }, session.CaptureGuard())));
        var resized = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().Single(item => item.Handle == shape.Handle);
        Assert.Equal(510, resized.Label?.Bounds?.X);
        Assert.Equal(900, resized.DividerLine?.Waypoints[1].X);
        Assert.Equal(410, resized.DividerLine?.Waypoints[1].Y);
        Assert.Same(service, session.Document.DrgElements.Single(item => item.Handle == service.Handle));
        Assert.True(session.Undo().IsSuccess);
        Assert.Same(before, session.Document);
    }

    [Fact]
    public async Task FixedSizeNodesRefuseCanvasResizeAndServicesResizeFromAnyEdge()
    {
        using var session = CreateSession();
        var diagram = session.Document.DiagramInterchange!.Diagrams[0].Handle;
        var service = new DmnDecisionService { Id = "service", Name = "Service" };
        var serviceShape = new DmnShape { Id = "serviceShape", Bounds = new DmnBounds { X = 500, Y = 300, Width = 200, Height = 100 } };
        Assert.True(session.Execute(new DmnDiagramCreateNodeCommand(service, diagram, serviceShape)).IsSuccess);
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var before = session.Document;
        var decision = canvas.Projection.View.Shapes.Single(item => item.SemanticId == "decision").Key;

        Assert.False(await editor.InvokeAsync(() => bridge.EditAsync(
            new DmnCanvasEdit { Kind = "resize", Keys = [decision], X = 300, Y = 200, Width = 240, Height = 160 }, session.CaptureGuard())));
        Assert.Same(before, session.Document);

        var serviceKey = canvas.Projection.View.Shapes.Single(item => item.SemanticId == "service").Key;
        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(
            new DmnCanvasEdit { Kind = "resize", Keys = [serviceKey], X = 450, Y = 280, Width = 250, Height = 120 }, session.CaptureGuard())));
        var resized = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().Single(item => item.Handle == serviceShape.Handle);
        Assert.Equal((450d, 280d, 250d, 190d), (resized.Bounds!.X!.Value, resized.Bounds.Y!.Value, resized.Bounds.Width!.Value, resized.Bounds.Height!.Value));
    }

    [Fact]
    public async Task MoveCommitsExplicitIncidentEdgeWaypointsInTheSameUndoStep()
    {
        using var session = CreateSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var before = session.Document;
        var view = canvas.Projection.View;
        var decision = view.Shapes.Single(item => item.SemanticId == "decision").Key;
        var edge = Assert.Single(view.Edges).Key;

        Assert.True(await editor.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit
        {
            Kind = "move",
            Keys = [decision],
            X = 40,
            Y = -20,
            Edges = [new DmnCanvasEdgeEdit(edge, [new(110, 50, 0), new(200, 50, 1), new(330.5, 180, 2)])],
        }, session.CaptureGuard())));

        var updated = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnEdge>().Single();
        Assert.Equal([110d, 200d, 330.5d], updated.Waypoints.Select(point => point.X!.Value));
        Assert.Equal(180, updated.Waypoints[2].Y);
        Assert.True(session.Undo().IsSuccess);
        Assert.Same(before, session.Document);
    }

    private static DmnEditorSession CreateSession() => new(DmnXmlReader.Read(Source).Document, "canvas");
}
