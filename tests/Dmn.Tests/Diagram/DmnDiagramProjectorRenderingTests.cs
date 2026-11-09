using System.Collections.Immutable;
using Bunit;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnDiagramProjectorRenderingTests : BunitContext
{
    [Fact]
    public void DetailFixtureRendersListedAndAlternativeInputsFromSemanticProjection()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var document = ReadFixture();
        var detail = document.DiagramInterchange!.Diagrams[1];
        var projection = DmnDiagramProjector.Project(document, detail.Handle);
        var input = Assert.Single(projection.View.Shapes, static shape => shape.ShapeId == "detail_request_listed");
        var decision = Assert.Single(projection.View.Shapes, static shape => shape.ShapeId == "detail_review");
        var region = Assert.Single(projection.View.Shapes, static shape => shape.ShapeId == "detail_region");
        var requirement = Assert.Single(projection.View.Edges, static edge => edge.SemanticId == "ir_request_review");
        DmnDiagramSelectionRequest? request = null;
        var rendered = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, projection.View)
            .Add(component => component.SelectionRequested, value => request = value));

        Assert.Single(rendered.FindAll($"svg [data-dmn-key='{decision.Key}'] [data-dmn-listed-input-key='{input.Key}']"));
        Assert.Equal("Request", rendered.Find($"svg [data-dmn-listed-input-key='{input.Key}']").TextContent);
        Assert.Equal("alternative", rendered.Find($"svg [data-dmn-key='{region.Key}'] [data-dmn-input-notation]").GetAttribute("data-dmn-input-notation"));
        Assert.Empty(rendered.FindAll($"svg [data-dmn-key='{input.Key}']"));
        Assert.Empty(rendered.FindAll($"svg [data-dmn-key='{requirement.Key}']"));
        rendered.Find($".dmn-diagram__listed [data-dmn-key='{input.Key}']").Click();

        Assert.Equal(input.Key, request!.Element!.Key);
        var target = projection.Targets[request.Element.Key];
        var inputData = Assert.Single(document.DrgElements.OfType<DmnInputData>(), static item => item.Id == "input_request");
        var inputShape = Assert.Single(detail.Elements.OfType<DmnShape>(), static shape => shape.Id == "detail_request_listed");
        Assert.Equal(inputData.Handle, target.SemanticHandle);
        Assert.Equal(inputShape.Handle, target.DiagramElementHandle);
    }

    [Fact]
    public void UnknownForeignDiagramShapeIsSelectableWithoutClaimingSemanticIdentity()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var document = ReadFixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var original = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_request");
        var shape = original with { DmnElementRef = new DmnQualifiedName("foreign:input_request", "urn:foreign") };
        document = ReplaceElements(document, diagram.Elements.Select(element =>
            element.Id == shape.Id ? shape : element).ToImmutableArray());
        var projection = DmnDiagramProjector.Project(document);
        var projected = Assert.Single(projection.View.Shapes, static item => item.ShapeId == "shape_request");
        DmnDiagramSelectionRequest? request = null;
        var rendered = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, projection.View)
            .Add(component => component.SelectionRequested, value => request = value));

        var item = rendered.Find($"svg [data-dmn-key='{projected.Key}']");
        Assert.Equal("button", item.GetAttribute("role"));
        Assert.Contains("Unknown element: Request", item.GetAttribute("aria-label"), StringComparison.Ordinal);
        item.Click();

        Assert.Equal(projected.Key, request!.Element!.Key);
        Assert.Null(projection.Targets[projected.Key].SemanticHandle);
        Assert.Equal(shape.Handle, projection.Targets[projected.Key].DiagramElementHandle);
        Assert.Contains(projection.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.ForeignReference
            && item.PresentationKey == projected.Key && item.Reference == "foreign:input_request");
    }

    [Fact]
    public void MalformedWaypointLeavesWholeEdgeInspectableInsteadOfDrawingPartialRoute()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var document = ReadFixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var original = Assert.Single(diagram.Elements.OfType<DmnEdge>(), static edge => edge.Id == "edge_request_review");
        var edge = original with
        {
            Waypoints = original.Waypoints.SetItem(1, original.Waypoints[1] with { X = null }),
        };
        document = ReplaceElements(document, diagram.Elements.Select(element =>
            element.Id == edge.Id ? edge : element).ToImmutableArray());
        var projection = DmnDiagramProjector.Project(document);
        var projected = Assert.Single(projection.View.Edges, static item => item.EdgeId == "edge_request_review");
        DmnDiagramSelectionRequest? request = null;
        var rendered = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, projection.View)
            .Add(component => component.SelectionRequested, value => request = value));

        Assert.Empty(rendered.FindAll($"svg [data-dmn-key='{projected.Key}']"));
        var item = rendered.Find($".dmn-diagram__unpositioned [data-dmn-key='{projected.Key}']");
        Assert.Equal("button", item.GetAttribute("role"));
        Assert.Contains("Missing or incomplete waypoints", item.GetAttribute("aria-label"), StringComparison.Ordinal);
        item.Click();
        Assert.Equal(projected.Key, request!.Element!.Key);
        Assert.Equal(edge.Handle, projection.Targets[projected.Key].DiagramElementHandle);
        Assert.Contains(projection.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidWaypoint
            && item.PresentationKey == projected.Key && item.WaypointIndex == 1);
    }

    private static DmnDocument ReadFixture() => DmnXmlReader.Read(
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "drd-multiple-diagrams.dmn")).AsMemory()).Document;

    private static DmnDocument ReplaceElements(DmnDocument document, ImmutableArray<DmnDiagramElement> elements)
    {
        var interchange = document.DiagramInterchange!;
        return document with
        {
            DiagramInterchange = interchange with
            {
                Diagrams = interchange.Diagrams.SetItem(0, interchange.Diagrams[0] with { Elements = elements }),
            },
        };
    }
}
