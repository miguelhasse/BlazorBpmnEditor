using System.Globalization;
using Bunit;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnDiagramRenderingTests : BunitContext
{
    [Theory]
    [InlineData(DmnDiagramShapeKind.Decision, "decision", "rect")]
    [InlineData(DmnDiagramShapeKind.InputData, "input-data", "rect")]
    [InlineData(DmnDiagramShapeKind.BusinessKnowledgeModel, "business-knowledge-model", "path")]
    [InlineData(DmnDiagramShapeKind.KnowledgeSource, "knowledge-source", "path")]
    [InlineData(DmnDiagramShapeKind.DecisionService, "decision-service", "rect")]
    [InlineData(DmnDiagramShapeKind.TextAnnotation, "text-annotation", "path")]
    [InlineData(DmnDiagramShapeKind.Unknown, "unknown", "rect")]
    public void RenderStandardShapeKindsUsesTheirNotation(
        DmnDiagramShapeKind kind,
        string token,
        string elementName)
    {
        var view = View(Shape("node", kind));

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        var shape = diagram.Find($"g[data-dmn-kind='{token}']");
        Assert.Equal(elementName, shape.QuerySelector(".dmn-diagram__outline")!.LocalName);
        Assert.Equal("10.5", shape.GetAttribute("data-dmn-x"));
        Assert.Equal("-20.25", shape.GetAttribute("data-dmn-y"));
        Assert.Equal("100.75", shape.GetAttribute("data-dmn-width"));
        Assert.Equal("60.125", shape.GetAttribute("data-dmn-height"));
    }

    [Theory]
    [InlineData(DmnDiagramEdgeKind.InformationRequirement, "information-requirement", true)]
    [InlineData(DmnDiagramEdgeKind.KnowledgeRequirement, "knowledge-requirement", true)]
    [InlineData(DmnDiagramEdgeKind.AuthorityRequirement, "authority-requirement", true)]
    [InlineData(DmnDiagramEdgeKind.Association, "association", false)]
    [InlineData(DmnDiagramEdgeKind.Unknown, "unknown", false)]
    public void RenderStandardEdgeKindsPreservesWaypointOrder(
        DmnDiagramEdgeKind kind,
        string token,
        bool hasEndMarker)
    {
        var edge = new DmnDiagramEdge
        {
            Key = "edge",
            Kind = kind,
            Waypoints = [new(-4.5, 6.25), new(30, 2.125), new(-8.75, 4)],
        };
        var view = new DmnDiagramView { Edges = [edge] };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        var line = diagram.Find($"g[data-dmn-kind='{token}'] .dmn-diagram__edge-line");
        Assert.Equal("-4.5,6.25 30,2.125 -8.75,4", line.GetAttribute("points"));
        Assert.Equal(hasEndMarker, line.HasAttribute("marker-end"));
        Assert.Equal(new DmnDiagramPoint(-4.5, 6.25), edge.Waypoints[0]);
    }

    [Theory]
    [InlineData(DmnDiagramAssociationDirection.None, false, false)]
    [InlineData(DmnDiagramAssociationDirection.One, false, true)]
    [InlineData(DmnDiagramAssociationDirection.Both, true, true)]
    public void RenderAssociationDirectionUsesRequestedArrowheads(
        DmnDiagramAssociationDirection direction,
        bool hasStartMarker,
        bool hasEndMarker)
    {
        var edge = new DmnDiagramEdge
        {
            Key = "association",
            Kind = DmnDiagramEdgeKind.Association,
            AssociationDirection = direction,
            Waypoints = [new(1, 2), new(3, 4)],
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, new DmnDiagramView
        {
            Edges = [edge],
        }));

        var line = diagram.Find(".dmn-diagram__edge-line");
        Assert.Equal(hasStartMarker, line.HasAttribute("marker-start"));
        Assert.Equal(hasEndMarker, line.HasAttribute("marker-end"));
    }

    [Fact]
    public void RenderExplicitBoundsAndViewportUsesExactInvariantCoordinates()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var view = View(Shape("node", DmnDiagramShapeKind.Decision)) with
            {
                Viewport = new DmnDiagramBounds(-100.5, -50.25, 300.75, 200.125),
            };

            var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

            Assert.Equal("-100.5 -50.25 300.75 200.125", diagram.Find("svg").GetAttribute("viewBox"));
            var rectangle = diagram.Find("g[data-dmn-key='node'] rect");
            Assert.Equal("10.5", rectangle.GetAttribute("x"));
            Assert.Equal("-20.25", rectangle.GetAttribute("y"));
            Assert.Equal("100.75", rectangle.GetAttribute("width"));
            Assert.Equal("60.125", rectangle.GetAttribute("height"));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void RenderMissingOrInvalidGeometryOffersInspectableElementsWithoutInventingLayout()
    {
        var view = new DmnDiagramView
        {
            Shapes =
            [
                new DmnDiagramShape { Key = "missing", Kind = DmnDiagramShapeKind.Decision, Name = "Review" },
                new DmnDiagramShape
                {
                    Key = "invalid",
                    Kind = DmnDiagramShapeKind.InputData,
                    Bounds = new(double.NaN, 0, 100, 50),
                },
            ],
            Edges = [new DmnDiagramEdge { Key = "edge", Kind = DmnDiagramEdgeKind.InformationRequirement }],
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        Assert.Empty(diagram.FindAll("svg"));
        Assert.Contains("No diagram geometry", diagram.Find("[role='status']").TextContent, StringComparison.Ordinal);
        Assert.Equal(3, diagram.FindAll(".dmn-diagram__unpositioned [role='button']").Count);
        Assert.Equal("Decision: Review", diagram.Find("[data-dmn-key='missing']").GetAttribute("title"));
        Assert.Null(view.Shapes[0].Bounds);
        Assert.True(view.Edges[0].Waypoints.IsEmpty);
    }

    [Fact]
    public void RenderPartialDividerReportsItWithoutInventingOrDrawingCoordinates()
    {
        var service = Shape("service", DmnDiagramShapeKind.DecisionService) with
        {
            DecisionServiceDividerWaypoints = [new(14, 23)],
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, View(service)));

        Assert.Empty(diagram.FindAll(".dmn-diagram__decision-service-divider"));
        Assert.Contains("invalid or incomplete waypoints", diagram.Find(".dmn-diagram__issues").TextContent, StringComparison.Ordinal);
        Assert.Single(service.DecisionServiceDividerWaypoints);
    }

    [Fact]
    public void RenderSuppliedDividerPreservesAllWaypointsWithoutAddingDefault()
    {
        var service = Shape("service", DmnDiagramShapeKind.DecisionService) with
        {
            DecisionServiceDividerWaypoints = [new(-10.25, 7.5), new(3.75, 8), new(14.5, -2)],
        };
        var noDivider = Shape("other", DmnDiagramShapeKind.DecisionService);

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, new DmnDiagramView
        {
            Shapes = [service, noDivider],
        }));

        var divider = Assert.Single(diagram.FindAll(".dmn-diagram__decision-service-divider"));
        Assert.Equal("-10.25,7.5 3.75,8 14.5,-2", divider.GetAttribute("points"));
        Assert.Empty(diagram.FindAll("[data-dmn-key='other'] .dmn-diagram__decision-service-divider"));
    }

    [Fact]
    public void RenderCollapsedDecisionServiceRetainsButDoesNotDisplayItsDivider()
    {
        var service = Shape("service", DmnDiagramShapeKind.DecisionService) with
        {
            Label = "Service display",
            IsCollapsed = true,
            DecisionServiceDividerWaypoints = [new(10, 20), new(30, 20)],
        };
        var decision = Shape("decision", DmnDiagramShapeKind.Decision);
        var view = new DmnDiagramView { Shapes = [service, decision] };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        var renderedService = diagram.Find("svg [data-dmn-key='service']");
        Assert.Equal("true", renderedService.GetAttribute("data-dmn-collapsed"));
        Assert.Equal("Decision service: Service display. Collapsed", renderedService.GetAttribute("aria-label"));
        Assert.Single(renderedService.QuerySelectorAll(".dmn-diagram__collapsed-mark rect"));
        Assert.Empty(renderedService.QuerySelectorAll(".dmn-diagram__decision-service-divider"));
        Assert.Single(diagram.FindAll("svg [data-dmn-key='decision']"));
        Assert.Equal(2, service.DecisionServiceDividerWaypoints.Length);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(null, false, false)]
    [InlineData(true, true, false)]
    public void RenderMissingServiceDividerReportsOnlyKnownRequiredCases(
        bool? requiresDivider,
        bool collapsed,
        bool hasIssue)
    {
        var service = Shape("service", DmnDiagramShapeKind.DecisionService) with
        {
            RequiresDecisionServiceDivider = requiresDivider,
            IsCollapsed = collapsed,
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, View(service)));

        Assert.Equal(hasIssue, diagram.FindAll(".dmn-diagram__issues").Count > 0);
        Assert.Empty(diagram.FindAll(".dmn-diagram__decision-service-divider"));
        Assert.True(service.DecisionServiceDividerWaypoints.IsEmpty);
    }

    [Fact]
    public void RenderAlternativeInputNotationDrawsPaperAndInputArrow()
    {
        var view = View(Shape("input", DmnDiagramShapeKind.InputData)) with
        {
            UseAlternativeInputDataShape = true,
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        Assert.Equal("path", diagram.Find("[data-dmn-input-notation='alternative']").LocalName);
        Assert.Single(diagram.FindAll(".dmn-diagram__input-arrow"));
        Assert.Empty(diagram.FindAll("[data-dmn-input-notation='standard']"));
    }

    [Fact]
    public void RenderListedInputShowsItsNameInsideEachExplicitlyRequiringDecision()
    {
        var input = new DmnDiagramShape
        {
            Key = "input",
            Kind = DmnDiagramShapeKind.InputData,
            Name = "Applicant",
            IsListedInputData = true,
            Bounds = new(0, 0, 70, 30),
        };
        var first = Shape("decision-1", DmnDiagramShapeKind.Decision);
        var second = Shape("decision-2", DmnDiagramShapeKind.Decision);
        var edge1 = ListedRequirement("edge-1", first.Key);
        var edge2 = ListedRequirement("edge-2", second.Key);
        var view = new DmnDiagramView { Shapes = [input, first, second], Edges = [edge1, edge2] };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        Assert.Equal(2, diagram.FindAll("svg [data-dmn-listed-input-key='input']").Count);
        Assert.Equal(2, diagram.FindAll("svg .dmn-diagram__listed-divider").Count);
        Assert.Empty(diagram.FindAll("svg [data-dmn-key='input']"));
        Assert.Empty(diagram.FindAll("svg [data-dmn-key='edge-1']"));
        Assert.Equal(3, diagram.FindAll(".dmn-diagram__listed [role='button']").Count);
        Assert.Equal(new DmnDiagramBounds(0, 0, 70, 30), input.Bounds);
        Assert.Equal(new DmnDiagramPoint(0, 0), edge1.Waypoints[0]);
    }

    [Fact]
    public void RenderListedInputWithoutEndpointMappingReportsMissingDecision()
    {
        var input = Shape("input", DmnDiagramShapeKind.InputData) with { IsListedInputData = true };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, View(input)));

        Assert.Contains("No requiring decision was supplied", diagram.Find(".dmn-diagram__listed").TextContent, StringComparison.Ordinal);
        Assert.Contains(
            "No requiring decision was supplied",
            diagram.Find("[data-dmn-key='input']").GetAttribute("aria-label"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void RenderListedInputWithoutEndpointMappingDoesNotHideAnUnrelatedEdge()
    {
        var input = Shape("input", DmnDiagramShapeKind.InputData) with { IsListedInputData = true };
        var edge = new DmnDiagramEdge
        {
            Key = "edge",
            Kind = DmnDiagramEdgeKind.InformationRequirement,
            Waypoints = [new(0, 0), new(15, 25)],
        };
        var view = new DmnDiagramView { Shapes = [input], Edges = [edge] };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        Assert.Single(diagram.FindAll("svg [data-dmn-key='edge']"));
        Assert.Equal("0,0 15,25", diagram.Find(".dmn-diagram__edge-line").GetAttribute("points"));
    }

    [Fact]
    public void RenderInvalidViewportFailsClearly()
    {
        var view = View(Shape("node", DmnDiagramShapeKind.Decision)) with
        {
            Viewport = new DmnDiagramBounds(0, 0, 0, 50),
        };

        var error = Assert.Throws<InvalidOperationException>(() =>
            Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view)));

        Assert.Contains("viewport", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderUntrustedNamesAndLabelsEncodesText()
    {
        const string text = "<script>alert('unsafe')</script> & text";
        var shape = Shape("node", DmnDiagramShapeKind.Decision) with { Name = text };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, View(shape)));

        Assert.Empty(diagram.FindAll("script"));
        Assert.Equal(text, diagram.Find("svg text").TextContent);
        Assert.Contains(text, diagram.Find("g[data-dmn-key='node'] title").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderSuppliedLabelBoundsUsesTheirCenterWithoutMovingTheShape()
    {
        var shape = Shape("node", DmnDiagramShapeKind.Decision) with
        {
            Label = "Label",
            LabelBounds = new DmnDiagramBounds(-100, 12, 30, 8),
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, View(shape)));

        var label = diagram.Find("svg text");
        Assert.Equal("-85", label.GetAttribute("x"));
        Assert.Equal("16", label.GetAttribute("y"));
        Assert.Equal("10.5", diagram.Find(".dmn-diagram__outline").GetAttribute("x"));
    }

    [Fact]
    public void RenderEdgeLabelUsesOnlySuppliedLabelBounds()
    {
        var labeled = new DmnDiagramEdge
        {
            Key = "labeled",
            Name = "Requirement",
            LabelBounds = new DmnDiagramBounds(-12, 8, 6, 4),
            Waypoints = [new(0, 0), new(10, 10)],
        };
        var withoutBounds = labeled with { Key = "unplaced-label", LabelBounds = null };
        var view = new DmnDiagramView { Edges = [labeled, withoutBounds] };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        var label = diagram.Find("[data-dmn-key='labeled'] text");
        Assert.Equal("-9", label.GetAttribute("x"));
        Assert.Equal("10", label.GetAttribute("y"));
        Assert.Equal("Requirement", label.TextContent);
        Assert.Empty(diagram.FindAll("[data-dmn-key='unplaced-label'] text"));
        Assert.Contains("Requirement", diagram.Find("[data-dmn-key='unplaced-label']").GetAttribute("aria-label"), StringComparison.Ordinal);
    }

    [Fact]
    public void RenderTwoViewsUsesDistinctSvgMarkerIds()
    {
        var view = View(Shape("node", DmnDiagramShapeKind.Decision));
        var first = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));
        var second = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        Assert.NotEqual(first.Find("marker").Id, second.Find("marker").Id);
    }

    private static DmnDiagramShape Shape(string key, DmnDiagramShapeKind kind) => new()
    {
        Key = key,
        Kind = kind,
        Name = key,
        Bounds = new DmnDiagramBounds(10.5, -20.25, 100.75, 60.125),
    };

    private static DmnDiagramView View(DmnDiagramShape shape) => new() { Shapes = [shape] };

    private static DmnDiagramEdge ListedRequirement(string key, string decisionKey) => new()
    {
        Key = key,
        Kind = DmnDiagramEdgeKind.InformationRequirement,
        SourceShapeKey = "input",
        TargetShapeKey = decisionKey,
        Waypoints = [new(0, 0), new(10, 10)],
    };
}
