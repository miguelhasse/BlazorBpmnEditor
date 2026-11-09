using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnDiagramProjectorFixtureTests
{
    [Fact]
    public void DocumentWithoutDiagramProjectsIdlessSemanticElementsAsStableUnplacedShapes()
    {
        var document = ReadFixture("missing-ids-no-di.dmn");
        var selected = document.DrgElements[1];

        var first = DmnDiagramProjector.Project(document, selection: new DmnEditorSelection(Element: selected.Handle));
        var second = DmnDiagramProjector.Project(document);
        var renamed = document with
        {
            DrgElements = document.DrgElements.SetItem(0, document.DrgElements[0] with { Name = "Renamed" }),
        };
        var revised = DmnDiagramProjector.Project(renamed);

        Assert.Null(first.DiagramHandle);
        Assert.Null(first.View.DiagramId);
        Assert.Equal(document.DrgElements.Length, first.View.Shapes.Length);
        Assert.Equal(first.View.Shapes.Select(static shape => shape.Key), second.View.Shapes.Select(static shape => shape.Key));
        Assert.Equal(first.View.Shapes.Select(static shape => shape.Key), revised.View.Shapes.Select(static shape => shape.Key));
        Assert.All(first.View.Shapes, static shape =>
        {
            Assert.Null(shape.Bounds);
            Assert.Null(shape.ShapeId);
            Assert.Null(shape.SemanticId);
        });
        foreach (var shape in first.View.Shapes)
        {
            var target = first.Targets[shape.Key];
            Assert.NotNull(target.SemanticHandle);
            Assert.Null(target.DiagramElementHandle);
            Assert.Null(target.OriginalDiagramElement);
        }

        Assert.True(Assert.Single(first.View.Shapes, static shape => shape.IsSelected).Key
            == $"semantic:{selected.Handle}");
        Assert.Contains(first.Diagnostics, static item => item.Code == DmnDiagramProjectionDiagnosticCode.NoDiagram);
        Assert.Contains(first.Diagnostics, static item => item.Code == DmnDiagramProjectionDiagnosticCode.UnplacedElement);
    }

    [Fact]
    public void OverviewFixturePreservesGeometryLabelsRelationshipsAndSourceIdentities()
    {
        var original = Fixture("drd-multiple-diagrams.dmn");
        var document = DmnXmlReader.Read(original.AsMemory()).Document;
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var input = Assert.Single(document.DrgElements.OfType<DmnInputData>(), static item => item.Id == "input_request");
        var decision = Assert.Single(document.DrgElements.OfType<DmnDecision>(), static item => item.Id == "decision_review");
        var requirement = Assert.Single(decision.Requirements, static item => item.Id == "ir_request_review");

        var result = DmnDiagramProjector.Project(document);

        Assert.Equal(diagram.Handle, result.DiagramHandle);
        Assert.Equal("diagram_overview", result.View.DiagramId);
        Assert.False(result.View.UseAlternativeInputDataShape);
        Assert.Null(result.View.Viewport);
        var inputShape = Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "shape_request");
        var decisionShape = Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "shape_review");
        var edge = Assert.Single(result.View.Edges, static edge => edge.EdgeId == "edge_request_review");
        Assert.Equal(DmnDiagramShapeKind.InputData, inputShape.Kind);
        Assert.Equal(new DmnDiagramBounds(-12.125, 210.3456789012345, 120.5, 40.125), inputShape.Bounds);
        Assert.Equal(new DmnDiagramBounds(-2.5, 220.25, 100.125, 20.5), inputShape.LabelBounds);
        Assert.Equal("Request\ndata", inputShape.Label);
        Assert.False(inputShape.IsListedInputData);
        Assert.Equal(input.Handle, result.Targets[inputShape.Key].SemanticHandle);
        Assert.Equal(decision.Handle, result.Targets[decisionShape.Key].SemanticHandle);
        Assert.Equal(requirement.Handle, result.Targets[edge.Key].SemanticHandle);
        Assert.Equal("requires", edge.Label);
        Assert.Equal(new DmnDiagramBounds(145.5, 215.25, 70.5, 18.25), edge.LabelBounds);
        Assert.Equal(
            [
                new DmnDiagramPoint(108.375, 230.4081789012345),
                new DmnDiagramPoint(140.000001, 230.4081789012345),
                new DmnDiagramPoint(140.000001, 240.75),
                new DmnDiagramPoint(330, 240.75),
            ],
            edge.Waypoints);
        Assert.Equal(inputShape.Key, edge.SourceShapeKey);
        Assert.Equal(decisionShape.Key, edge.TargetShapeKey);

        var originalShape = Assert.Single(diagram.Elements.OfType<DmnShape>(), static shape => shape.Id == "shape_request");
        var originalEdge = Assert.Single(diagram.Elements.OfType<DmnEdge>(), static edge => edge.Id == "edge_request_review");
        Assert.Equal(originalShape.Handle, result.Targets[inputShape.Key].DiagramElementHandle);
        Assert.Equal(originalEdge.Handle, result.Targets[edge.Key].DiagramElementHandle);
        Assert.Same(originalShape, result.Targets[inputShape.Key].OriginalDiagramElement);
        Assert.Same(originalEdge, result.Targets[edge.Key].OriginalDiagramElement);
        Assert.Equal(original, DmnXmlWriter.Write(document).Bytes);
    }

    [Fact]
    public void OverviewMapsAllStandardKindsAndAssociationDirections()
    {
        var result = DmnDiagramProjector.Project(ReadFixture("drd-multiple-diagrams.dmn"));
        var kinds = result.View.Shapes.Select(static shape => shape.Kind).ToHashSet();

        Assert.Contains(DmnDiagramShapeKind.Decision, kinds);
        Assert.Contains(DmnDiagramShapeKind.InputData, kinds);
        Assert.Contains(DmnDiagramShapeKind.BusinessKnowledgeModel, kinds);
        Assert.Contains(DmnDiagramShapeKind.KnowledgeSource, kinds);
        Assert.Contains(DmnDiagramShapeKind.DecisionService, kinds);
        Assert.Contains(DmnDiagramShapeKind.TextAnnotation, kinds);
        Assert.Contains(result.View.Edges, static edge => edge.Kind == DmnDiagramEdgeKind.InformationRequirement);
        Assert.Contains(result.View.Edges, static edge => edge.Kind == DmnDiagramEdgeKind.KnowledgeRequirement);
        Assert.Contains(result.View.Edges, static edge => edge.Kind == DmnDiagramEdgeKind.AuthorityRequirement);

        var annotation = Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "shape_annotation");
        var review = Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "shape_review");
        var association = Assert.Single(result.View.Edges, static edge => edge.EdgeId == "edge_association_review");
        Assert.Equal(DmnDiagramAssociationDirection.None, association.AssociationDirection);
        Assert.Equal(annotation.Key, association.SourceShapeKey);
        Assert.Equal(review.Key, association.TargetShapeKey);
        Assert.Equal(DmnDiagramAssociationDirection.One,
            Assert.Single(result.View.Edges, static edge => edge.EdgeId == "edge_association_prior").AssociationDirection);
        Assert.Equal(DmnDiagramAssociationDirection.Both,
            Assert.Single(result.View.Edges, static edge => edge.EdgeId == "edge_association_policy").AssociationDirection);
    }

    [Fact]
    public void DetailDiagramProjectsListedInputAndUnplacedRequirementWithoutInventingWaypoints()
    {
        var document = ReadFixture("drd-multiple-diagrams.dmn");
        var detail = document.DiagramInterchange!.Diagrams[1];

        var result = DmnDiagramProjector.Project(document, detail.Handle);

        Assert.Equal(detail.Handle, result.DiagramHandle);
        Assert.True(result.View.UseAlternativeInputDataShape);
        var input = Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "detail_request_listed");
        var decision = Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "detail_review");
        var requirement = Assert.Single(result.View.Edges, static edge => edge.SemanticId == "ir_request_review");
        Assert.True(input.IsListedInputData);
        Assert.False(Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "detail_region").IsListedInputData);
        Assert.Equal(input.Key, requirement.SourceShapeKey);
        Assert.Equal(decision.Key, requirement.TargetShapeKey);
        Assert.Empty(requirement.Waypoints);
        Assert.Null(requirement.EdgeId);
        Assert.Null(result.Targets[requirement.Key].DiagramElementHandle);
        Assert.Equal(new DmnDiagramBounds(90.25, 175.5, 160.75, 25.125), input.Bounds);
    }

    [Fact]
    public void MissingGeometryFixtureKeepsIdlessDepictionsAndDiagnosesUnusableGeometry()
    {
        var document = ReadFixture("missing-di-geometry.dmn");
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        var decisionDi = Assert.Single(diagram.Elements.OfType<DmnShape>(),
            static shape => shape.DmnElementRef?.LocalName == "decision_review");
        var edgeDi = Assert.Single(diagram.Elements.OfType<DmnEdge>());

        var first = DmnDiagramProjector.Project(document, selection: new DmnEditorSelection(
            Diagram: diagram.Handle, DiagramElement: decisionDi.Handle));
        var second = DmnDiagramProjector.Project(document);

        var decision = Assert.Single(first.View.Shapes, static shape => shape.SemanticId == "decision_review");
        var edge = Assert.Single(first.View.Edges, static edge => edge.SemanticId == "requirement_request");
        Assert.Null(decision.ShapeId);
        Assert.Null(decision.Bounds);
        Assert.True(decision.IsSelected);
        Assert.Null(edge.EdgeId);
        Assert.Empty(edge.Waypoints);
        Assert.Equal(decisionDi.Handle, first.Targets[decision.Key].DiagramElementHandle);
        Assert.Equal(edgeDi.Handle, first.Targets[edge.Key].DiagramElementHandle);
        Assert.Equal(decision.Key, Assert.Single(second.View.Shapes, static shape => shape.SemanticId == "decision_review").Key);
        Assert.Contains(first.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.MissingShapeBounds
            && item.PresentationKey == decision.Key);
        Assert.Contains(first.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.MissingEdgeWaypoints
            && item.PresentationKey == edge.Key);
    }

    [Fact]
    public void ExplicitUnknownDiagramDoesNotFallBackToAnotherDiagram()
    {
        var document = ReadFixture("drd-multiple-diagrams.dmn");
        var absent = DmnElementHandle.Create();

        var result = DmnDiagramProjector.Project(document, absent);

        Assert.Null(result.DiagramHandle);
        Assert.All(result.View.Shapes, static shape => Assert.Null(shape.Bounds));
        Assert.All(result.View.Edges, static edge => Assert.Empty(edge.Waypoints));
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.DiagramNotFound
            && item.SubjectHandle == absent
            && item.Severity == DmnDiagramProjectionDiagnosticSeverity.Error);
    }

    [Fact]
    public void DiagramElementSelectionIsScopedAndTakesPrecedenceOverSemanticSelection()
    {
        var document = ReadFixture("drd-multiple-diagrams.dmn");
        var overview = document.DiagramInterchange!.Diagrams[0];
        var detail = document.DiagramInterchange.Diagrams[1];
        var input = Assert.Single(document.DrgElements.OfType<DmnInputData>(), static item => item.Id == "input_request");
        var overviewShape = Assert.Single(overview.Elements.OfType<DmnShape>(), static item => item.Id == "shape_request");
        var selection = new DmnEditorSelection(input.Handle, overview.Handle, overviewShape.Handle);

        var overviewResult = DmnDiagramProjector.Project(document, overview.Handle, selection);
        var detailResult = DmnDiagramProjector.Project(document, detail.Handle, selection);
        var semanticResult = DmnDiagramProjector.Project(document, detail.Handle, new DmnEditorSelection(input.Handle));

        Assert.True(Assert.Single(overviewResult.View.Shapes, static item => item.ShapeId == "shape_request").IsSelected);
        Assert.DoesNotContain(detailResult.View.Shapes, static item => item.IsSelected);
        Assert.True(Assert.Single(semanticResult.View.Shapes, static item => item.ShapeId == "detail_request_listed").IsSelected);
    }

    private static DmnDocument ReadFixture(string name) => DmnXmlReader.Read(Fixture(name).AsMemory()).Document;

    private static byte[] Fixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}
