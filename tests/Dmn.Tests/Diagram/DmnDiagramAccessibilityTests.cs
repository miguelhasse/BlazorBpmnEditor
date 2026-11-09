using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnDiagramAccessibilityTests : BunitContext
{
    [Fact]
    public void RenderDiagramAndElementsExposeNamesTitlesAndPressedState()
    {
        var view = new DmnDiagramView
        {
            Name = "Eligibility",
            Shapes = [Shape("decision", "Approve") with { IsSelected = true }],
            Edges =
            [
                new DmnDiagramEdge
                {
                    Key = "edge",
                    Kind = DmnDiagramEdgeKind.KnowledgeRequirement,
                    Name = "Policy",
                    Waypoints = [new(0, 0), new(10, 10)],
                },
            ],
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        Assert.Equal("Decision requirements diagram: Eligibility", diagram.Find("svg").GetAttribute("aria-label"));
        var shape = diagram.Find("[data-dmn-key='decision']");
        Assert.Equal("button", shape.GetAttribute("role"));
        Assert.Equal("Decision: Approve", shape.GetAttribute("aria-label"));
        Assert.Equal("Decision: Approve", shape.QuerySelector("title")!.TextContent);
        Assert.Equal("true", shape.GetAttribute("aria-pressed"));
        var edge = diagram.Find("[data-dmn-key='edge']");
        Assert.Equal("Knowledge requirement: Policy", edge.GetAttribute("aria-label"));
        Assert.Equal("false", edge.GetAttribute("aria-pressed"));
    }

    [Fact]
    public void RenderCustomLabelsUsesHostLocalizedText()
    {
        var labels = new DmnDiagramLabels { Diagram = "Diagrama", Decision = "Decisão", Unnamed = "Sem nome" };
        var view = new DmnDiagramView
        {
            Shapes = [Shape("decision", null)],
        };

        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, view)
            .Add(component => component.Labels, labels)
            .Add(component => component.AriaLabel, "Diagrama de análise"));

        Assert.Equal("Diagrama de análise", diagram.Find("svg").GetAttribute("aria-label"));
        Assert.Equal("Decisão: Sem nome", diagram.Find("[data-dmn-key='decision']").GetAttribute("aria-label"));
    }

    [Fact]
    public void RenderSelectedItemStartsAsTheOnlyTabStop()
    {
        var view = new DmnDiagramView
        {
            Shapes = [Shape("first", "First"), Shape("selected", "Selected") with { IsSelected = true }],
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        var tabStop = Assert.Single(diagram.FindAll("[role='button'][tabindex='0']"));
        Assert.Equal("selected", tabStop.GetAttribute("data-dmn-key"));
    }

    [Fact]
    public void RenderMissingGeometryUsesAccessibleNamesAndSelectableFallback()
    {
        var view = new DmnDiagramView
        {
            Edges =
            [
                new DmnDiagramEdge
                {
                    Key = "missing-edge",
                    EdgeId = "edge-di",
                    SemanticId = "requirement",
                    Kind = DmnDiagramEdgeKind.AuthorityRequirement,
                    Waypoints = [new(20, 10)],
                },
            ],
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        var item = diagram.Find("[data-dmn-key='missing-edge']");
        Assert.Equal("button", item.GetAttribute("role"));
        Assert.Equal("0", item.GetAttribute("tabindex"));
        Assert.Equal("Authority requirement: requirement", item.GetAttribute("title"));
        Assert.Contains("Missing or incomplete waypoints", item.GetAttribute("aria-label"), StringComparison.Ordinal);
    }

    [Fact]
    public void KeyDownSpaceOnMissingGeometryRequestsItsSourceIdentity()
    {
        var view = new DmnDiagramView
        {
            Shapes =
            [
                new DmnDiagramShape
                {
                    Key = "unplaced",
                    Kind = DmnDiagramShapeKind.InputData,
                    SemanticId = "input-data",
                },
            ],
        };
        DmnDiagramSelectionRequest? request = null;
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, view)
            .Add(component => component.SelectionRequested, value => request = value));

        diagram.Find("[data-dmn-key='unplaced']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = " " });

        Assert.Equal(new DmnDiagramElementReference(DmnDiagramElementKind.Shape, "unplaced", null, "input-data"), request!.Element);
    }

    [Fact]
    public void RenderEmptyViewAnnouncesEmptyState()
    {
        var diagram = Render<DmnDiagram>();

        Assert.Contains("no diagram elements", diagram.Find("[role='status']").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(diagram.FindAll("svg"));
    }

    [Fact]
    public void RenderDefaultImmutableArraysTreatsThemAsEmpty()
    {
        var view = new DmnDiagramView { Shapes = default, Edges = default };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        Assert.Contains("no diagram elements", diagram.Find("[role='status']").TextContent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RenderInvalidLabelBoundsReportsProblemWithoutInvalidSvgValues()
    {
        var shape = Shape("decision", "Review") with { LabelBounds = new DmnDiagramBounds(0, 0, -1, 5) };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, new DmnDiagramView
        {
            Shapes = [shape],
        }));

        Assert.Contains("Label has invalid bounds", diagram.Find(".dmn-diagram__issues").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("NaN", diagram.Markup, StringComparison.Ordinal);
        Assert.Empty(diagram.FindAll("svg text"));
        Assert.Equal("Decision: Review", diagram.Find("[data-dmn-key='decision']").GetAttribute("aria-label"));
    }

    [Fact]
    public void RenderZeroSizedBoundsPreservesSourceValues()
    {
        var shape = Shape("zero", "Zero") with { Bounds = new DmnDiagramBounds(-5, 8, 0, 0) };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, new DmnDiagramView
        {
            Shapes = [shape],
        }));

        var rectangle = diagram.Find(".dmn-diagram__outline");
        Assert.Equal("0", rectangle.GetAttribute("width"));
        Assert.Equal("0", rectangle.GetAttribute("height"));
        Assert.Equal("Decision: Zero", diagram.Find("[data-dmn-key='zero']").GetAttribute("aria-label"));
    }

    private static DmnDiagramShape Shape(string key, string? name) => new()
    {
        Key = key,
        Kind = DmnDiagramShapeKind.Decision,
        Name = name,
        Bounds = new DmnDiagramBounds(0, 0, 100, 50),
    };
}
