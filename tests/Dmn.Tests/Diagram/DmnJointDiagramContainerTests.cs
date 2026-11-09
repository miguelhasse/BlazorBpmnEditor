using Bunit;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Tests.Editing;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnJointDiagramContainerTests : BunitContext
{
    [Fact]
    public async Task LoanSampleUsesCreationSizesAndSupportsMemberMoveContainerMoveAndSplitter()
    {
        var source = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", "loan-approval.dmn"));
        using var session = new DmnEditorSession(DmnXmlReader.Read(source.AsMemory()).Document, "loan");
        var original = DmnDiagramProjector.Project(session.Document);
        foreach (var shape in original.View.Shapes.Where(shape => shape.Kind != DmnDiagramShapeKind.DecisionService))
        {
            var size = DmnDiagramShapeDefaults.SizeOf(shape.Kind);
            Assert.Equal(size.Width, shape.Bounds!.Value.Width);
            Assert.Equal(size.Height, shape.Bounds.Value.Height);
        }
        var rendered = Canvas(session);
        var bridge = new DmnJointDiagramEventBridge(rendered.Instance);
        var output = original.View.Shapes.Single(shape => shape.SemanticId == "loan_approval");
        Assert.True(await rendered.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit
        {
            Kind = "move",
            Keys = [output.Key],
            X = 10,
        }, session.CaptureGuard())));
        Refresh(rendered, session);
        var before = DmnDiagramProjector.Project(session.Document);
        var service = before.View.Shapes.Single(shape => shape.Kind == DmnDiagramShapeKind.DecisionService);
        var members = service.OutputDecisionKeys.Concat(service.InternalDecisionKeys).ToHashSet();
        Assert.Equal(3, members.Count);
        Assert.True(await rendered.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit
        {
            Kind = "move",
            Keys = [service.Key, output.Key],
            X = 20,
            Y = 10,
        }, session.CaptureGuard())));
        var moved = DmnDiagramProjector.Project(session.Document);
        foreach (var member in before.View.Shapes.Where(shape => members.Contains(shape.Key)))
        {
            var current = moved.View.Shapes.Single(shape => shape.Key == member.Key).Bounds!.Value;
            Assert.Equal(member.Bounds!.Value.X + 20, current.X);
            Assert.Equal(member.Bounds.Value.Y + 10, current.Y);
        }
        Refresh(rendered, session);
        Assert.True(await rendered.InvokeAsync(() => bridge.EditAsync(new DmnCanvasEdit
        {
            Kind = "divider",
            Keys = [service.Key],
            Y = 0,
        }, session.CaptureGuard())));
        var split = DmnDiagramProjector.Project(session.Document).View.Shapes.Single(shape => shape.Key == service.Key);
        Assert.Equal(160, split.DecisionServiceDividerWaypoints[0].Y);
        Assert.Equal(split.Bounds!.Value.X, split.DecisionServiceDividerWaypoints[0].X);
        Assert.Equal(split.Bounds.Value.X + split.Bounds.Value.Width, split.DecisionServiceDividerWaypoints[1].X);
        var exported = DmnXmlWriter.Write(session.Document);
        Assert.True(exported.Success);
        var reloaded = DmnXmlReader.Read(exported.Bytes!.AsMemory()).Document.DrgElements.OfType<DmnDecisionService>().Single();
        Assert.Single(reloaded.OutputDecisions);
        Assert.Equal(2, reloaded.EncapsulatedDecisions.Length);
    }

    [Fact]
    public async Task CollapsedServiceRetainsResizeBehaviorWithoutResizingMembers()
    {
        var (document, serviceShape, memberShape) = Fixture();
        serviceShape = serviceShape with { IsCollapsed = true };
        document = DiagramTestData.WithDiagram(document, serviceShape, memberShape);
        using var session = new DmnEditorSession(document, "container");
        var rendered = Canvas(session);
        var key = rendered.Instance.Projection.View.Shapes.Single(shape => shape.SemanticId == "service").Key;
        Assert.True(await rendered.InvokeAsync(() => new DmnJointDiagramEventBridge(rendered.Instance).EditAsync(
            new DmnCanvasEdit { Kind = "resize", Keys = [key], X = 10, Y = 20, Width = 260, Height = 150 }, session.CaptureGuard())));

        var shapes = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().ToArray();
        Assert.Equal(150, shapes[0].Bounds!.Height);
        Assert.Equal(95, shapes[0].DividerLine!.Waypoints[0].Y);
        Assert.Equal(memberShape.Bounds, shapes[1].Bounds);
        Assert.Single(session.Document.DrgElements.OfType<DmnDecisionService>().Single().OutputDecisions);
    }

    [Fact]
    public async Task MovingServiceAndExplicitlySelectedMemberMovesAllGeometryExactlyOnce()
    {
        var (document, serviceShape, memberShape) = Fixture();
        using var session = new DmnEditorSession(document, "container");
        var rendered = Canvas(session);
        var projection = DmnDiagramProjector.Project(session.Document);
        var serviceKey = projection.View.Shapes.Single(shape => shape.SemanticId == "service").Key;
        var memberKey = projection.View.Shapes.Single(shape => shape.SemanticId == "decision").Key;
        var result = await rendered.InvokeAsync(() => new DmnJointDiagramEventBridge(rendered.Instance).EditAsync(
            new DmnCanvasEdit { Kind = "move", Keys = [serviceKey, memberKey], X = 25, Y = 40 }, session.CaptureGuard()));
        Assert.True(result);
        var diagram = session.Document.DiagramInterchange!.Diagrams[0];
        var service = diagram.Elements.OfType<DmnShape>().Single(shape => shape.Handle == serviceShape.Handle);
        var member = diagram.Elements.OfType<DmnShape>().Single(shape => shape.Handle == memberShape.Handle);
        Assert.Equal(25, service.Bounds!.X);
        Assert.Equal(40, service.Bounds.Y);
        Assert.Equal(65, member.Bounds!.X);
        Assert.Equal(90, member.Bounds.Y);
        Assert.Equal(70, member.Label!.Bounds!.X);
        Assert.Equal(190, service.DividerLine!.Waypoints[0].Y);
        Assert.Single(session.Document.DrgElements.OfType<DmnDecisionService>().Single().OutputDecisions);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
    }

    [Theory]
    [InlineData(DmnDiagramShapeKind.InputData, true, DmnRequirementKind.Information)]
    [InlineData(DmnDiagramShapeKind.KnowledgeSource, true, DmnRequirementKind.Authority)]
    [InlineData(DmnDiagramShapeKind.Decision, false, DmnRequirementKind.Information)]
    public async Task AppendCreatesCorrectlyDirectedRequirementAndOneHistoryEntry(
        DmnDiagramShapeKind kind, bool incoming, DmnRequirementKind requirementKind)
    {
        var (document, _, _) = Fixture();
        using var session = new DmnEditorSession(document, "container");
        var rendered = Canvas(session);
        var selected = DmnDiagramProjector.Project(session.Document).View.Shapes.Single(shape => shape.SemanticId == "decision");
        var result = await rendered.InvokeAsync(() => new DmnJointDiagramEventBridge(rendered.Instance).EditAsync(
            new DmnCanvasEdit { Kind = "append", Source = selected.Key, NodeKind = kind, X = 700, Y = 50 }, session.CaptureGuard()));
        Assert.True(result);
        var created = session.Document.DrgElements.Single(element => element.Id is not ("decision" or "service"));
        var owner = (DmnDrgElement)(incoming
            ? session.Document.DrgElements.OfType<DmnDecision>().Single()
            : created);
        var requirement = Assert.Single(owner.Requirements);
        Assert.Equal(requirementKind, requirement.Kind);
        Assert.Equal($"#{(incoming ? created.Id : "decision")}", requirement.Source!.Href);
        Assert.Equal(2, Assert.Single(session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnEdge>()).Waypoints.Length);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
        Assert.True(session.Redo().IsChanged);
    }

    [Fact]
    public async Task InvalidAppendRollsBackCreationAndStaleOrReadOnlyRequestsRefuse()
    {
        var (document, _, _) = Fixture();
        using var session = new DmnEditorSession(document, "container");
        var rendered = Canvas(session);
        var key = DmnDiagramProjector.Project(session.Document).View.Shapes.Single(shape => shape.SemanticId == "decision").Key;
        var edit = new DmnCanvasEdit { Kind = "append", Source = key, NodeKind = DmnDiagramShapeKind.InputData, X = 40, Y = 180 };
        Assert.False(await rendered.InvokeAsync(() => new DmnJointDiagramEventBridge(rendered.Instance).EditAsync(edit, session.CaptureGuard())));
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
        var stale = session.CaptureGuard() with { Revision = -1 };
        Assert.False(await rendered.InvokeAsync(() => new DmnJointDiagramEventBridge(rendered.Instance).EditAsync(edit with { X = 700 }, stale)));
        rendered.Render(parameters => parameters.Add(component => component.ReadOnly, true));
        Assert.False(await rendered.InvokeAsync(() => new DmnJointDiagramEventBridge(rendered.Instance).EditAsync(edit with { X = 700 }, session.CaptureGuard())));
        Assert.Same(document, session.Document);
    }

    [Fact]
    public async Task CreatingServiceAuthorsHalfwayDividerAndCreatingDecisionAssignsMembership()
    {
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty());
        using var session = new DmnEditorSession(document, "container");
        var rendered = Canvas(session);
        Assert.True(await rendered.InvokeAsync(() => new DmnJointDiagramEventBridge(rendered.Instance).EditAsync(new DmnCanvasEdit
        {
            Kind = "create",
            NodeKind = DmnDiagramShapeKind.DecisionService,
            X = 0,
            Y = 0,
        }, session.CaptureGuard())));
        var service = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().Single();
        Assert.Equal(150, service.DividerLine!.Waypoints[0].Y);
        Refresh(rendered, session);
        Assert.True(await rendered.InvokeAsync(() => new DmnJointDiagramEventBridge(rendered.Instance).EditAsync(new DmnCanvasEdit
        {
            Kind = "create",
            NodeKind = DmnDiagramShapeKind.Decision,
            X = 40,
            Y = 180,
        }, session.CaptureGuard())));
        Assert.Single(session.Document.DrgElements.OfType<DmnDecisionService>().Single().EncapsulatedDecisions);
    }

    private IRenderedComponent<DmnJointDiagram> Canvas(DmnEditorSession session)
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
        return Render<DmnJointDiagram>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.Projection, DmnDiagramProjector.Project(session.Document)));
    }

    private static void Refresh(IRenderedComponent<DmnJointDiagram> rendered, DmnEditorSession session) =>
        rendered.Render(parameters => parameters.Add(component => component.Projection, DmnDiagramProjector.Project(session.Document)));

    private static (DmnDocument Document, DmnShape ServiceShape, DmnShape MemberShape) Fixture()
    {
        var service = new DmnDecisionService
        {
            Id = "service",
            Name = "Service",
            OutputDecisions = [new DmnElementReference { Href = "#decision" }],
        };
        var decision = new DmnDecision { Id = "decision", Name = "Decision" };
        var serviceShape = new DmnShape
        {
            Id = "serviceShape",
            DmnElementRef = DiagramTestData.Reference("service"),
            Bounds = new DmnBounds { X = 0, Y = 0, Width = 520, Height = 300 },
            DividerLine = new DmnDividerLine { Waypoints = [new DmnPoint { X = 0, Y = 150 }, new DmnPoint { X = 520, Y = 150 }] },
        };
        var memberShape = new DmnShape
        {
            Id = "decisionShape",
            DmnElementRef = DiagramTestData.Reference("decision"),
            Bounds = new DmnBounds { X = 40, Y = 50, Width = 160, Height = 60 },
            Label = new DmnDiagramLabel { Bounds = new DmnBounds { X = 45, Y = 60, Width = 100, Height = 20 } },
        };
        return (DiagramTestData.WithDiagram(DiagramTestData.Empty(service, decision), serviceShape, memberShape), serviceShape, memberShape);
    }
}
