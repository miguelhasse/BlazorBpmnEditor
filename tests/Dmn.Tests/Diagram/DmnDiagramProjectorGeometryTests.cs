using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnDiagramProjectorGeometryTests
{
    [Fact]
    public void MissingCoordinatesRetainWaypointPositionsAndOriginalNullableGeometry()
    {
        var document = ReadFixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var originalShape = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_request");
        var originalEdge = Assert.Single(diagram.Elements.OfType<DmnEdge>(), static edge => edge.Id == "edge_request_review");
        var originalService = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_service");
        var shape = originalShape with
        {
            Bounds = originalShape.Bounds! with { X = null },
            Label = originalShape.Label! with { Bounds = originalShape.Label.Bounds! with { Height = null } },
        };
        var edge = originalEdge with
        {
            Waypoints = originalEdge.Waypoints.SetItem(1, originalEdge.Waypoints[1] with { X = null }),
        };
        var service = originalService with
        {
            DividerLine = originalService.DividerLine! with
            {
                Waypoints = originalService.DividerLine.Waypoints.SetItem(
                    1, originalService.DividerLine.Waypoints[1] with { Y = null }),
            },
        };
        document = ReplaceElements(document, diagram.Elements.Select(element => element.Id switch
        {
            "shape_request" => shape,
            "edge_request_review" => edge,
            "shape_service" => service,
            _ => element,
        }).ToImmutableArray());

        var result = DmnDiagramProjector.Project(document);

        var projectedShape = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape_request");
        var projectedEdge = Assert.Single(result.View.Edges, static item => item.EdgeId == "edge_request_review");
        var projectedService = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape_service");
        Assert.True(double.IsNaN(projectedShape.Bounds!.Value.X));
        Assert.Equal(210.3456789012345, projectedShape.Bounds.Value.Y);
        Assert.True(double.IsNaN(projectedShape.LabelBounds!.Value.Height));
        Assert.Equal("Request\ndata", projectedShape.Label);
        Assert.Equal(4, projectedEdge.Waypoints.Length);
        Assert.Equal(new DmnDiagramPoint(108.375, 230.4081789012345), projectedEdge.Waypoints[0]);
        Assert.True(double.IsNaN(projectedEdge.Waypoints[1].X));
        Assert.Equal(230.4081789012345, projectedEdge.Waypoints[1].Y);
        Assert.Equal(new DmnDiagramPoint(330, 240.75), projectedEdge.Waypoints[3]);
        Assert.Equal(2, projectedService.DecisionServiceDividerWaypoints.Length);
        Assert.True(double.IsNaN(projectedService.DecisionServiceDividerWaypoints[1].Y));
        Assert.Same(shape, result.Targets[projectedShape.Key].OriginalDiagramElement);
        Assert.Same(edge, result.Targets[projectedEdge.Key].OriginalDiagramElement);
        Assert.Same(service, result.Targets[projectedService.Key].OriginalDiagramElement);
        Assert.Null(((DmnShape)result.Targets[projectedShape.Key].OriginalDiagramElement!).Bounds!.X);
        Assert.Null(((DmnEdge)result.Targets[projectedEdge.Key].OriginalDiagramElement!).Waypoints[1].X);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidShapeBounds
            && item.PresentationKey == projectedShape.Key && item.SubjectHandle == shape.Bounds.Handle);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidLabelBounds
            && item.PresentationKey == projectedShape.Key);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidWaypoint
            && item.PresentationKey == projectedEdge.Key && item.WaypointIndex == 1
            && item.SubjectHandle == edge.Waypoints[1].Handle);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidWaypoint
            && item.PresentationKey == projectedService.Key && item.WaypointIndex == 1
            && item.SubjectHandle == service.DividerLine.Waypoints[1].Handle);
    }

    [Fact]
    public void NullWaypointObjectsRetainTheirPositionsAndAreDiagnosed()
    {
        var document = ReadFixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var originalEdge = Assert.Single(diagram.Elements.OfType<DmnEdge>(), static edge => edge.Id == "edge_request_review");
        var originalService = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_service");
        var edge = originalEdge with { Waypoints = originalEdge.Waypoints.SetItem(1, null!) };
        var service = originalService with
        {
            DividerLine = originalService.DividerLine! with
            {
                Waypoints = originalService.DividerLine.Waypoints.SetItem(1, null!),
            },
        };
        document = ReplaceElements(document, diagram.Elements.Select(element => element.Id switch
        {
            "edge_request_review" => edge,
            "shape_service" => service,
            _ => element,
        }).ToImmutableArray());

        var result = DmnDiagramProjector.Project(document);

        var projectedEdge = Assert.Single(result.View.Edges, static item => item.EdgeId == "edge_request_review");
        var projectedService = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape_service");
        Assert.Equal(originalEdge.Waypoints.Length, projectedEdge.Waypoints.Length);
        Assert.True(double.IsNaN(projectedEdge.Waypoints[1].X));
        Assert.True(double.IsNaN(projectedEdge.Waypoints[1].Y));
        Assert.True(double.IsNaN(projectedService.DecisionServiceDividerWaypoints[1].X));
        Assert.True(double.IsNaN(projectedService.DecisionServiceDividerWaypoints[1].Y));
        Assert.Same(edge, result.Targets[projectedEdge.Key].OriginalDiagramElement);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidWaypoint
            && item.PresentationKey == projectedEdge.Key && item.SubjectHandle == edge.Handle && item.WaypointIndex == 1);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidWaypoint
            && item.PresentationKey == projectedService.Key && item.SubjectHandle == service.DividerLine!.Handle && item.WaypointIndex == 1);
    }

    [Fact]
    public void NullDiagramElementIsReportedWithoutLosingOtherDepictions()
    {
        var document = ReadFixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        document = ReplaceElements(document, diagram.Elements.Insert(0, null!));

        var result = DmnDiagramProjector.Project(document);

        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidDiagramElement
            && item.SubjectHandle == diagram.Handle);
        Assert.Contains(result.View.Shapes, static item => item.ShapeId == "shape_request");
        Assert.Contains(result.View.Edges, static item => item.EdgeId == "edge_request_review");
    }

    [Fact]
    public void NullFirstDiagramIsDiagnosedWithoutSelectingAnotherDiagram()
    {
        var document = ReadFixture();
        var interchange = document.DiagramInterchange!;
        var original = interchange.Diagrams[0];
        document = document with { DiagramInterchange = interchange with { Diagrams = interchange.Diagrams.Insert(0, null!) } };

        var defaultResult = DmnDiagramProjector.Project(document);
        var explicitResult = DmnDiagramProjector.Project(document, original.Handle);

        Assert.Null(defaultResult.DiagramHandle);
        Assert.Contains(defaultResult.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidDiagram
            && item.SubjectHandle == interchange.Handle);
        Assert.Equal(original.Handle, explicitResult.DiagramHandle);
        Assert.Contains(explicitResult.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidDiagram);
    }

    [Fact]
    public void NegativeAndNonFiniteBoundsAreReportedWithoutChangingSuppliedValues()
    {
        var document = ReadFixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var original = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_request");
        var shape = original with
        {
            Bounds = original.Bounds! with { X = double.PositiveInfinity, Width = -12.5 },
        };
        document = ReplaceElements(document, diagram.Elements.Select(element =>
            element.Id == shape.Id ? shape : element).ToImmutableArray());

        var result = DmnDiagramProjector.Project(document);

        var projected = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape_request");
        Assert.Equal(double.PositiveInfinity, projected.Bounds!.Value.X);
        Assert.Equal(-12.5, projected.Bounds.Value.Width);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidShapeBounds
            && item.PresentationKey == projected.Key);
        Assert.Same(shape, result.Targets[projected.Key].OriginalDiagramElement);
    }

    [Fact]
    public void SuppliedLabelWithoutBoundsRetainsTextAndReportsMissingBounds()
    {
        var document = ReadFixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var original = Assert.Single(diagram.Elements.OfType<DmnEdge>(), static edge => edge.Id == "edge_request_review");
        var edge = original with { Label = original.Label! with { Bounds = null } };
        document = ReplaceElements(document, diagram.Elements.Select(element =>
            element.Id == edge.Id ? edge : element).ToImmutableArray());

        var result = DmnDiagramProjector.Project(document);

        var projected = Assert.Single(result.View.Edges, static item => item.EdgeId == "edge_request_review");
        Assert.Equal("requires", projected.Label);
        Assert.Null(projected.LabelBounds);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.MissingLabelBounds
            && item.PresentationKey == projected.Key && item.SubjectHandle == edge.Label.Handle);
    }

    [Fact]
    public void ExpandedServicePreservesDividerAndDerivesRequirementFromMembership()
    {
        var result = DmnDiagramProjector.Project(ReadFixture());

        var service = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape_service");
        Assert.False(service.IsCollapsed);
        Assert.True(service.RequiresDecisionServiceDivider);
        Assert.Equal([new DmnDiagramPoint(300, 185), new DmnDiagramPoint(760, 185)], service.DecisionServiceDividerWaypoints);
        Assert.DoesNotContain(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.MissingRequiredDivider
            && item.PresentationKey == service.Key);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void MissingRequiredDividerIsReportedOnlyForExpandedService(bool collapsed, bool expectedMissing)
    {
        var document = ReadFixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var original = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_service");
        var shape = original with { DividerLine = null, IsCollapsed = collapsed };
        document = ReplaceElements(document, diagram.Elements.Select(element =>
            element.Id == shape.Id ? shape : element).ToImmutableArray());

        var result = DmnDiagramProjector.Project(document);

        var service = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape_service");
        Assert.Equal(collapsed, service.IsCollapsed);
        Assert.True(service.RequiresDecisionServiceDivider);
        Assert.Empty(service.DecisionServiceDividerWaypoints);
        Assert.Equal(expectedMissing, result.Diagnostics.Any(item =>
            item.Code == DmnDiagramProjectionDiagnosticCode.MissingRequiredDivider && item.PresentationKey == service.Key));
    }

    [Fact]
    public void OutputOnlyServiceDoesNotRequireInventedDivider()
    {
        var document = ReadFixture();
        var originalService = Assert.Single(document.DrgElements.OfType<DmnDecisionService>());
        var service = originalService with { EncapsulatedDecisions = [] };
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var originalShape = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_service");
        var shape = originalShape with { DividerLine = null };
        document = ReplaceElements(document, diagram.Elements.Select(element =>
            element.Id == shape.Id ? shape : element).ToImmutableArray()) with
        {
            DrgElements = document.DrgElements.Select(element => element.Handle == service.Handle ? service : element).ToImmutableArray(),
        };

        var result = DmnDiagramProjector.Project(document);

        var projected = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape_service");
        Assert.False(projected.RequiresDecisionServiceDivider);
        Assert.Empty(projected.DecisionServiceDividerWaypoints);
        Assert.DoesNotContain(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.MissingRequiredDivider
            && item.PresentationKey == projected.Key);
    }

    [Fact]
    public void UnresolvedServiceMembershipLeavesDividerRequirementUnknown()
    {
        var document = ReadFixture();
        var original = Assert.Single(document.DrgElements.OfType<DmnDecisionService>());
        var service = original with
        {
            EncapsulatedDecisions = [original.EncapsulatedDecisions[0] with { Href = "#missing" }],
        };
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var originalShape = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_service");
        var shape = originalShape with { DividerLine = null };
        document = ReplaceElements(document, diagram.Elements.Select(element =>
            element.Id == shape.Id ? shape : element).ToImmutableArray()) with
        {
            DrgElements = document.DrgElements.Select(element => element.Handle == service.Handle ? service : element).ToImmutableArray(),
        };

        var result = DmnDiagramProjector.Project(document);

        var projected = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape_service");
        Assert.Null(projected.RequiresDecisionServiceDivider);
        Assert.Empty(projected.DecisionServiceDividerWaypoints);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.UnresolvedReference
            && item.PresentationKey == projected.Key && item.Reference == "#missing");
        Assert.DoesNotContain(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.MissingRequiredDivider
            && item.PresentationKey == projected.Key);
    }

    [Fact]
    public void IncompleteSuppliedDividerIsPreservedAndDiagnosed()
    {
        var document = ReadFixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var original = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_service");
        var shape = original with
        {
            DividerLine = original.DividerLine! with { Waypoints = [original.DividerLine.Waypoints[0]] },
        };
        document = ReplaceElements(document, diagram.Elements.Select(element =>
            element.Id == shape.Id ? shape : element).ToImmutableArray());

        var result = DmnDiagramProjector.Project(document);

        var projected = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape_service");
        Assert.Single(projected.DecisionServiceDividerWaypoints);
        Assert.Equal(new DmnDiagramPoint(300, 185), projected.DecisionServiceDividerWaypoints[0]);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidDivider
            && item.PresentationKey == projected.Key);
        Assert.Same(shape, result.Targets[projected.Key].OriginalDiagramElement);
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
