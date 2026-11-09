using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DiagramContainerCommandTests
{
    [Fact]
    public void ListedInputsDoNotBlockPlacementWithTheirRetainedInvisibleBounds()
    {
        var (document, _, decision, serviceShape, decisionShape) = Fixture();
        var input = new DmnInputData { Id = "listed" };
        var inputShape = new DmnShape
        {
            DmnElementRef = DiagramTestData.Reference("listed"),
            IsListedInputData = true,
            Bounds = new DmnBounds { X = 1000, Y = 50, Width = 160, Height = 50 },
        };
        document = DiagramTestData.WithDiagram(document with { DrgElements = document.DrgElements.Add(input) },
            serviceShape, decisionShape, inputShape);
        var diagram = document.DiagramInterchange!.Diagrams[0].Handle;
        var clipboard = DmnGraphClipboard.Capture(document, diagram, [decision.Handle]).Clipboard!;

        var result = new DmnDiagramContainerPlacementCommand(
            new DmnDiagramPasteCommand(clipboard, diagram, 300, 0), diagram, [], IncludeNewShapes: true,
            PreventCollisions: true).Apply(document);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Contains(result.Document!.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>(),
            shape => shape.Handle == inputShape.Handle && shape.Bounds == inputShape.Bounds);
    }

    [Fact]
    public void PasteIntoCompartmentAddsMembershipAndCollisionRefusalRollsBack()
    {
        var (document, _, decision, _, decisionShape) = Fixture();
        var diagram = document.DiagramInterchange!.Diagrams[0].Handle;
        var clipboard = DmnGraphClipboard.Capture(document, diagram, [decision.Handle]).Clipboard!;
        var pasted = new DmnDiagramContainerPlacementCommand(
            new DmnDiagramPasteCommand(clipboard, diagram, -660, 130), diagram, [], IncludeNewShapes: true,
            PreventCollisions: true).Apply(document);
        Assert.True(pasted.IsSuccess, pasted.Message);
        var service = pasted.Document!.DrgElements.OfType<DmnDecisionService>().Single();
        var member = Assert.Single(service.EncapsulatedDecisions);
        Assert.NotEqual("#decision", member.Href);
        var collision = new DmnDiagramContainerPlacementCommand(
            new DmnDiagramPasteCommand(clipboard, diagram, 0, 0), diagram, [], IncludeNewShapes: true,
            PreventCollisions: true).Apply(document);
        Assert.Equal("DMN_DRD_PLACEMENT_COLLISION", collision.ErrorCode);
        Assert.Null(collision.Document);
        Assert.Equal(700, decisionShape.Bounds!.X);
    }

    [Fact]
    public void OutputOnlyResizeDoesNotInventDividerAndUnresolvedInputsAreNeverDiscarded()
    {
        var (document, service, _, serviceShape, decisionShape) = Fixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        serviceShape = serviceShape with { DividerLine = null };
        service = service with { InputDecisions = [new DmnElementReference { Href = "external.dmn#decision" }] };
        document = document with
        {
            DrgElements = document.DrgElements.SetItem(0, service),
            DiagramInterchange = document.DiagramInterchange! with
            {
                Diagrams = [diagram with { Elements = [serviceShape, decisionShape] }],
            },
        };
        var resize = new DmnDiagramAdjustServiceCommand(diagram.Handle, serviceShape.Handle, 150,
            new DmnBounds { X = 0, Y = 0, Width = 600, Height = 350 }).Apply(document);
        Assert.True(resize.IsSuccess, resize.Message);
        Assert.Null(resize.Document!.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().First().DividerLine);
        var refused = Place(diagram.Handle, decisionShape, 40, 50).Apply(document);
        Assert.False(refused.IsSuccess);
        Assert.Equal("external.dmn#decision", Assert.Single(service.InputDecisions).Href);
        Assert.Null(refused.Document);
    }

    [Fact]
    public void MovingDecisionIntoBetweenAndOutOfCompartmentsIsAtomicAndPreservesInputs()
    {
        var (document, service, decision, serviceShape, decisionShape) = Fixture();
        service = service with { InputDecisions = [new DmnElementReference { Href = "#preserved" }] };
        document = document with
        {
            DrgElements = document.DrgElements.SetItem(0, service).Add(new DmnDecision { Id = "preserved" }),
        };
        var diagram = document.DiagramInterchange!.Diagrams[0].Handle;
        using var session = new DmnEditorSession(document, "container");

        var enter = session.Execute(Place(diagram, decisionShape, 40, 50));
        Assert.True(enter.IsSuccess, enter.Message);
        Assert.Equal("#decision", Assert.Single(Service(session).OutputDecisions).Href);
        Assert.Empty(Service(session).EncapsulatedDecisions);
        Assert.Equal("#preserved", Assert.Single(Service(session).InputDecisions).Href);
        Assert.True(session.Undo().IsChanged);
        Assert.Empty(Service(session).OutputDecisions);
        Assert.True(session.Redo().IsChanged);

        var change = session.Execute(Place(diagram, decisionShape, 40, 180));
        Assert.True(change.IsSuccess, change.Message);
        Assert.Empty(Service(session).OutputDecisions);
        Assert.Equal("#decision", Assert.Single(Service(session).EncapsulatedDecisions).Href);

        var leave = session.Execute(Place(diagram, decisionShape, 700, 180));
        Assert.True(leave.IsSuccess, leave.Message);
        Assert.Empty(Service(session).OutputDecisions);
        Assert.Empty(Service(session).EncapsulatedDecisions);
        Assert.Contains(session.Document.DrgElements.OfType<DmnDecision>(), item => item.Handle == decision.Handle);
        Assert.Equal(serviceShape.Bounds, session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().First().Bounds);
    }

    [Theory]
    [InlineData(40, 120)]
    [InlineData(0, 60)]
    [InlineData(40, 20)]
    public void InvalidCompartmentDropRollsBackGeometry(double x, double y)
    {
        var (document, _, _, _, decisionShape) = Fixture();
        var diagram = document.DiagramInterchange!.Diagrams[0].Handle;
        var result = Place(diagram, decisionShape, x, y).Apply(document);
        Assert.False(result.IsSuccess);
        Assert.Equal("DMN_DRD_CONTAINER_BOUNDS", result.ErrorCode);
        Assert.Null(result.Document);
        Assert.Equal(700, decisionShape.Bounds!.X);
    }

    [Fact]
    public void InputDataAndCollapsedAndOverlappingServiceDropsAreRejected()
    {
        var (document, service, _, serviceShape, decisionShape) = Fixture();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var input = new DmnInputData { Id = "input" };
        var inputShape = decisionShape with { DmnElementRef = DiagramTestData.Reference("input") };
        var inputDocument = document with { DrgElements = [service, input] };
        inputDocument = inputDocument with
        {
            DiagramInterchange = inputDocument.DiagramInterchange! with
            {
                Diagrams = [diagram with { Elements = [serviceShape, inputShape] }],
            },
        };
        Assert.Equal("DMN_DRD_CONTAINER_INPUT", Place(diagram.Handle, inputShape, 40, 50).Apply(inputDocument).ErrorCode);
        var collapsed = document with
        {
            DiagramInterchange = document.DiagramInterchange! with
            {
                Diagrams = [diagram with { Elements = [serviceShape with { IsCollapsed = true }, decisionShape] }],
            },
        };
        Assert.Equal("DMN_DRD_CONTAINER_COLLAPSED", Place(diagram.Handle, decisionShape, 40, 50).Apply(collapsed).ErrorCode);

        var second = new DmnDecisionService { Id = "second" };
        var secondShape = new DmnShape
        {
            DmnElementRef = DiagramTestData.Reference("second"),
            Bounds = new DmnBounds { X = 0, Y = 0, Width = 520, Height = 300 },
        };
        var overlapping = document with
        {
            DrgElements = document.DrgElements.Add(second),
            DiagramInterchange = document.DiagramInterchange! with
            {
                Diagrams = [diagram with { Elements = diagram.Elements.Add(secondShape) }],
            },
        };
        Assert.Equal("DMN_DRD_CONTAINER_AMBIGUOUS", Place(diagram.Handle, decisionShape, 40, 50).Apply(overlapping).ErrorCode);
    }

    [Fact]
    public void SplitterClampsBeforeMembersWithoutReclassifyingAndResizePreservesTheirGeometry()
    {
        var (document, service, decision, serviceShape, decisionShape) = Fixture();
        service = service with { OutputDecisions = [new DmnElementReference { Href = "#decision" }] };
        decisionShape = decisionShape with { Bounds = decisionShape.Bounds! with { X = 40, Y = 50 } };
        document = DiagramTestData.WithDiagram(document with { DrgElements = [service, decision] }, serviceShape, decisionShape);
        var diagram = document.DiagramInterchange!.Diagrams[0].Handle;
        using var session = new DmnEditorSession(document, "container");
        var split = session.Execute(new DmnDiagramAdjustServiceCommand(diagram, serviceShape.Handle, 0));
        Assert.True(split.IsSuccess, split.Message);
        var updated = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().First();
        Assert.Equal(120, updated.DividerLine!.Waypoints[0].Y);
        Assert.Equal("#decision", Assert.Single(Service(session).OutputDecisions).Href);
        Assert.Empty(Service(session).EncapsulatedDecisions);
        var resize = session.Execute(new DmnDiagramAdjustServiceCommand(diagram, serviceShape.Handle, 150,
            new DmnBounds { X = 100, Y = 100, Width = 100, Height = 100 }));
        Assert.True(resize.IsSuccess, resize.Message);
        var member = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().Last();
        Assert.Equal(decisionShape.Bounds, member.Bounds);
        updated = session.Document.DiagramInterchange.Diagrams[0].Elements.OfType<DmnShape>().First();
        Assert.True(updated.Bounds!.X <= 30);
        Assert.True(updated.Bounds.Y <= 20);
        Assert.Equal(updated.Bounds.X, updated.DividerLine!.Waypoints[0].X);
        Assert.Equal(updated.Bounds.X + updated.Bounds.Width, updated.DividerLine.Waypoints[1].X);
    }

    [Fact]
    public void SplitterRejectsUndersizedServiceWithoutInventingLargerBounds()
    {
        var (document, _, _, serviceShape, decisionShape) = Fixture();
        serviceShape = serviceShape with { Bounds = serviceShape.Bounds! with { Height = 100 } };
        document = DiagramTestData.WithDiagram(document, serviceShape, decisionShape);
        var result = new DmnDiagramAdjustServiceCommand(
            document.DiagramInterchange!.Diagrams[0].Handle, serviceShape.Handle, 150).Apply(document);

        Assert.False(result.IsSuccess);
        Assert.Equal("DMN_DRD_CONTAINER_BOUNDS", result.ErrorCode);
        Assert.Null(result.Document);
        Assert.Equal(100, serviceShape.Bounds!.Height);
    }

    [Fact]
    public void ProjectionExposesResolvedActiveMembersAndMembershipSurvivesReload()
    {
        var (document, service, _, serviceShape, decisionShape) = Fixture();
        var diagram = document.DiagramInterchange!.Diagrams[0].Handle;
        var placed = Place(diagram, decisionShape, 40, 180).Apply(document);
        Assert.True(placed.IsSuccess, placed.Message);
        var export = DmnXmlWriter.Write(placed.Document!);
        Assert.True(export.Success);
        var reloaded = DmnXmlReader.Read(export.Bytes!.AsMemory()).Document;
        var projection = DmnDiagramProjector.Project(reloaded);
        var shape = projection.View.Shapes.Single(item => item.SemanticId == service.Id);
        Assert.Empty(shape.OutputDecisionKeys);
        Assert.Equal(projection.View.Shapes.Single(item => item.SemanticId == "decision").Key, Assert.Single(shape.InternalDecisionKeys));
        Assert.Equal(serviceShape.Bounds!.Width, shape.Bounds!.Value.Width);
    }

    [Fact]
    public void SharedMembershipOutsideEditedDepictionIsPreservedAndAmbiguousDepictionsRefuseChanges()
    {
        var (document, service, decision, serviceShape, decisionShape) = Fixture();
        var other = new DmnDecisionService
        {
            Id = "other",
            OutputDecisions = [new DmnElementReference { Href = "#decision" }],
        };
        document = document with { DrgElements = [service, decision, other] };
        var diagram = document.DiagramInterchange!.Diagrams[0].Handle;
        var result = Place(diagram, decisionShape, 40, 50).Apply(document);
        Assert.True(result.IsSuccess, result.Message);
        Assert.Single(result.Document!.DrgElements.OfType<DmnDecisionService>().Single(item => item.Id == "other").OutputDecisions);

        var secondDepiction = new DmnShape
        {
            DmnElementRef = decisionShape.DmnElementRef,
            Bounds = new DmnBounds { X = 900, Y = 50, Width = 160, Height = 60 },
        };
        var ambiguous = DiagramTestData.WithDiagram(document, serviceShape, decisionShape, secondDepiction);
        Assert.Equal("DMN_DRD_CONTAINER_AMBIGUOUS", Place(ambiguous.DiagramInterchange!.Diagrams[0].Handle,
            decisionShape, 40, 50).Apply(ambiguous).ErrorCode);
    }

    [Theory]
    [InlineData(440, 60, "output")]
    [InlineData(-40, -10, "output")]
    [InlineData(440, 260, "encapsulated")]
    public void MemberCrossingOuterBorderGrowsServiceKeepsMembershipAndReanchorsEdges(double x, double y, string side)
    {
        var (document, service, decision, serviceShape, decisionShape) = Fixture();
        var output = side == "output";
        service = output
            ? service with { OutputDecisions = [new DmnElementReference { Href = "#decision" }] }
            : service with { EncapsulatedDecisions = [new DmnElementReference { Href = "#decision" }] };
        decisionShape = decisionShape with { Bounds = decisionShape.Bounds! with { X = 40, Y = output ? 50 : 180 } };
        var consumer = new DmnDecision
        {
            Id = "consumer",
            Requirements =
            [
                new DmnRequirement
                {
                    Id = "req",
                    Kind = DmnRequirementKind.Knowledge,
                    SourceKind = DmnRequirementSourceKind.Knowledge,
                    Source = new DmnElementReference { Href = "#service" },
                },
            ],
        };
        var consumerShape = new DmnShape
        {
            DmnElementRef = DiagramTestData.Reference("consumer"),
            Bounds = new DmnBounds { X = 1000, Y = 120, Width = 160, Height = 60 },
        };
        var edge = new DmnEdge
        {
            DmnElementRef = DiagramTestData.Reference("req"),
            Waypoints = [new DmnPoint { X = 520, Y = 150 }, new DmnPoint { X = 1000, Y = 150 }],
        };
        document = DiagramTestData.WithDiagram(document with { DrgElements = [service, decision, consumer] },
            serviceShape, decisionShape, consumerShape, edge);
        var diagram = document.DiagramInterchange!.Diagrams[0].Handle;

        var refused = Place(diagram, decisionShape, x, y).Apply(document);
        Assert.Equal("DMN_DRD_CONTAINER_BOUNDS", refused.ErrorCode);

        var result = new DmnDiagramContainerPlacementCommand(new DmnDiagramMoveShapeCommand(diagram, decisionShape.Handle, x, y),
            diagram, [decisionShape.Handle], GrowServices: true).Apply(document);
        Assert.True(result.IsSuccess, result.Message);
        var elements = result.Document!.DiagramInterchange!.Diagrams[0].Elements;
        var grown = elements.OfType<DmnShape>().Single(shape => shape.Handle == serviceShape.Handle);
        var moved = elements.OfType<DmnShape>().Single(shape => shape.Handle == decisionShape.Handle).Bounds!;
        Assert.True(grown.Bounds!.X <= moved.X - 10 && grown.Bounds.X + grown.Bounds.Width >= moved.X + moved.Width + 10);
        Assert.True(grown.Bounds.Y <= moved.Y - 10 && grown.Bounds.Y + grown.Bounds.Height >= moved.Y + moved.Height + 10);
        Assert.Equal(150, grown.DividerLine!.Waypoints[0].Y);
        Assert.Equal(grown.Bounds!.X, grown.DividerLine.Waypoints[0].X);
        Assert.Equal(grown.Bounds.X + grown.Bounds.Width, grown.DividerLine.Waypoints[1].X);
        var updated = result.Document.DrgElements.OfType<DmnDecisionService>().Single();
        Assert.Equal(output ? 1 : 0, updated.OutputDecisions.Length);
        Assert.Equal(output ? 0 : 1, updated.EncapsulatedDecisions.Length);
        var start = elements.OfType<DmnEdge>().Single().Waypoints[0];
        Assert.Equal((grown.Bounds.X + grown.Bounds.Width)!.Value, start.X!.Value, 3);
    }

    [Theory]
    [InlineData(440, 120, true)]
    [InlineData(440, 60, false)]
    public void GrowthNeverAdoptsDividerStraddlesOrOutsiders(double x, double y, bool member)
    {
        var (document, service, decision, serviceShape, decisionShape) = Fixture();
        if (member)
        {
            service = service with { OutputDecisions = [new DmnElementReference { Href = "#decision" }] };
            decisionShape = decisionShape with { Bounds = decisionShape.Bounds! with { X = 40, Y = 50 } };
            document = DiagramTestData.WithDiagram(document with { DrgElements = [service, decision] }, serviceShape, decisionShape);
        }
        var diagram = document.DiagramInterchange!.Diagrams[0].Handle;
        var result = new DmnDiagramContainerPlacementCommand(new DmnDiagramMoveShapeCommand(diagram, decisionShape.Handle, x, y),
            diagram, [decisionShape.Handle], GrowServices: true).Apply(document);
        Assert.Equal("DMN_DRD_CONTAINER_BOUNDS", result.ErrorCode);
        Assert.Null(result.Document);
    }

    private static DmnDecisionService Service(DmnEditorSession session) => session.Document.DrgElements.OfType<DmnDecisionService>().Single();

    private static DmnDiagramContainerPlacementCommand Place(DmnElementHandle diagram, DmnShape shape, double x, double y) =>
        new(new DmnDiagramMoveShapeCommand(diagram, shape.Handle, x, y), diagram, [shape.Handle]);

    private static (DmnDocument Document, DmnDecisionService Service, DmnDecision Decision, DmnShape ServiceShape, DmnShape DecisionShape) Fixture()
    {
        var service = new DmnDecisionService { Id = "service", Name = "Service" };
        var decision = new DmnDecision { Id = "decision", Name = "Decision" };
        var serviceShape = new DmnShape
        {
            Id = "serviceShape",
            DmnElementRef = DiagramTestData.Reference("service"),
            Bounds = new DmnBounds { X = 0, Y = 0, Width = 520, Height = 300 },
            DividerLine = new DmnDividerLine { Waypoints = [new DmnPoint { X = 0, Y = 150 }, new DmnPoint { X = 520, Y = 150 }] },
        };
        var decisionShape = new DmnShape
        {
            Id = "decisionShape",
            DmnElementRef = DiagramTestData.Reference("decision"),
            Bounds = new DmnBounds { X = 700, Y = 50, Width = 160, Height = 60 },
        };
        return (DiagramTestData.WithDiagram(DiagramTestData.Empty(service, decision), serviceShape, decisionShape),
            service, decision, serviceShape, decisionShape);
    }
}
