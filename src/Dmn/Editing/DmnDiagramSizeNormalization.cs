using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DmnDiagramSizeNormalization
{
    internal static (DmnDocument Document, ImmutableArray<DmnInterchangeDiagnostic> Diagnostics) Apply(DmnDocument document)
    {
        if (document.DiagramInterchange is not { Diagrams.IsDefaultOrEmpty: false } interchange) return (document, []);
        var diagnostics = ImmutableArray.CreateBuilder<DmnInterchangeDiagnostic>();
        var changes = ImmutableArray.CreateBuilder<DmnInterchangeDiagnostic>();
        var diagrams = interchange.Diagrams;
        for (var diagramIndex = 0; diagramIndex < diagrams.Length; diagramIndex++)
        {
            var diagram = diagrams[diagramIndex];
            if (diagram is null)
            {
                diagnostics.Add(new("DMN_DRD_LOAD_InvalidDiagram", DmnDiagnosticSeverity.Warning,
                    "A null diagram was retained without inventing geometry."));
                continue;
            }
            var projection = DmnDiagramProjector.Project(document, diagram.Handle);
            foreach (var diagnostic in projection.Diagnostics.Where(static item =>
                item.Severity != DmnDiagramProjectionDiagnosticSeverity.Information))
            {
                diagnostics.Add(new($"DMN_DRD_LOAD_{diagnostic.Code}",
                    diagnostic.Severity == DmnDiagramProjectionDiagnosticSeverity.Error
                        ? DmnDiagnosticSeverity.Error : DmnDiagnosticSeverity.Warning,
                    diagnostic.Message, diagnostic.SubjectHandle));
            }

            if (projection.DiagramHandle != diagram.Handle) continue;
            var normalized = new Dictionary<string, DmnDiagramShape>(StringComparer.Ordinal);
            var elements = diagram.Elements;
            foreach (var shape in projection.View.Shapes)
            {
                if (shape.Kind is not (DmnDiagramShapeKind.Decision or DmnDiagramShapeKind.InputData
                    or DmnDiagramShapeKind.BusinessKnowledgeModel or DmnDiagramShapeKind.KnowledgeSource)
                    || !DmnDiagramGeometry.HasBounds(shape.Bounds)
                    || projection.Targets[shape.Key].DiagramElementHandle is not { } handle
                    || !DiagramCommandSupport.TryDiagramElement<DmnShape>(diagram, handle, out var original, out var index))
                {
                    continue;
                }

                var bounds = shape.Bounds!.Value;
                var size = DmnDiagramShapeDefaults.SizeOf(shape.Kind);
                if (bounds.Width == size.Width && bounds.Height == size.Height) continue;
                var next = bounds with { Width = size.Width, Height = size.Height };
                if (!DmnDiagramGeometry.HasBounds(next))
                {
                    diagnostics.Add(new("DMN_DRD_NORMALIZATION_INVALID_BOUNDS", DmnDiagnosticSeverity.Warning,
                        "Canonical dimensions would exceed the coordinate range; the original bounds were retained.", handle));
                    continue;
                }

                elements = elements.SetItem(index, original with
                {
                    Bounds = original.Bounds! with { Width = size.Width, Height = size.Height },
                });
                normalized.Add(shape.Key, shape with { Bounds = next });
                changes.Add(new("DMN_DRD_SIZE_NORMALIZED", DmnDiagnosticSeverity.Info,
                    FormattableString.Invariant(
                        $"{shape.Kind} bounds normalized from {bounds.Width}x{bounds.Height} to {size.Width}x{size.Height}; position retained."),
                    handle));
            }

            foreach (var edge in projection.View.Edges)
            {
                var source = edge.SourceShapeKey is { } sourceKey ? normalized.GetValueOrDefault(sourceKey) : null;
                var target = edge.TargetShapeKey is { } targetKey ? normalized.GetValueOrDefault(targetKey) : null;
                if (source is null && target is null) continue;
                if (!DmnDiagramGeometry.HasWaypoints(edge.Waypoints)
                    || projection.Targets[edge.Key].DiagramElementHandle is not { } handle
                    || !DiagramCommandSupport.TryDiagramElement<DmnEdge>(diagram, handle, out var original, out var index)) continue;
                var points = original.Waypoints;
                // Use the original adjacent waypoint, never a previously rewritten endpoint.
                if (source is not null)
                {
                    var point = DmnDiagramBoundary.Point(source, edge.Waypoints[1], projection.View.UseAlternativeInputDataShape);
                    points = points.SetItem(0, points[0] with { X = point.X, Y = point.Y });
                }

                if (target is not null)
                {
                    var point = DmnDiagramBoundary.Point(target, edge.Waypoints[^2], projection.View.UseAlternativeInputDataShape);
                    points = points.SetItem(points.Length - 1, points[^1] with { X = point.X, Y = point.Y });
                }

                elements = elements.SetItem(index, original with { Waypoints = points });
            }

            if (normalized.Count > 0) diagrams = diagrams.SetItem(diagramIndex, diagram with { Elements = elements });
        }

        if (changes.Count == 0) return (document, diagnostics.Distinct().ToImmutableArray());
        var candidate = document with { DiagramInterchange = interchange with { Diagrams = diagrams } };
        var export = DmnExportCache.Write(candidate);
        if (!export.Success)
        {
            diagnostics.AddRange(export.Diagnostics);
            diagnostics.Add(new("DMN_DRD_NORMALIZATION_UNSAFE", DmnDiagnosticSeverity.Warning,
                "Canonical sizing could not be exported losslessly; the original document was retained."));
            return (document, diagnostics.Distinct().ToImmutableArray());
        }

        diagnostics.AddRange(changes);
        return (candidate, diagnostics.Distinct().ToImmutableArray());
    }
}
