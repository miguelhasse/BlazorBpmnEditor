using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnDiagramProjectorIdentityTests
{
    private const string ModelNamespace = "urn:diagram-test";

    [Fact]
    public void IdlessRelationshipRemainsUnplacedWithStableSemanticAndEndpointHandles()
    {
        var scenario = CreateScenario();
        var requirement = scenario.Requirement with { Id = null };
        var decision = scenario.Decision with { Requirements = [requirement] };
        var document = scenario.Document with
        {
            DrgElements = [scenario.Input, decision],
            DiagramInterchange = null,
        };

        var result = DmnDiagramProjector.Project(document);
        var repeated = DmnDiagramProjector.Project(document);

        var edge = Assert.Single(result.View.Edges);
        var input = Assert.Single(result.View.Shapes, static shape => shape.SemanticId == "input");
        var owner = Assert.Single(result.View.Shapes, static shape => shape.SemanticId == "decision");
        Assert.Null(edge.SemanticId);
        Assert.Null(edge.EdgeId);
        Assert.Equal($"semantic:{requirement.Handle}", edge.Key);
        Assert.Equal(edge.Key, Assert.Single(repeated.View.Edges).Key);
        Assert.Equal(requirement.Handle, result.Targets[edge.Key].SemanticHandle);
        Assert.Null(result.Targets[edge.Key].DiagramElementHandle);
        Assert.Equal(input.Key, edge.SourceShapeKey);
        Assert.Equal(owner.Key, edge.TargetShapeKey);
        Assert.Empty(edge.Waypoints);
        Assert.Equal(result.View.Shapes.Length + result.View.Edges.Length, result.Targets.Count);
    }

    [Fact]
    public void DuplicateIdAcrossDefinitionsAndDecisionLeavesDiagramShapeUnknown()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "invalid-schema-duplicate-ids.dmn"));
        var document = DmnXmlReader.Read(bytes.AsMemory()).Document;
        var decision = Assert.Single(document.DrgElements);
        var shape = new DmnShape
        {
            Id = "shape",
            DmnElementRef = new DmnQualifiedName("tns:duplicate", document.Definitions.Namespace),
            Bounds = Bounds(),
        };
        document = document with
        {
            DiagramInterchange = new DmnDiagramInterchange { Diagrams = [new DmnDiagramModel { Elements = [shape] }] },
        };

        var result = DmnDiagramProjector.Project(document);

        var unknown = Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape");
        var unplaced = Assert.Single(result.View.Shapes, static item => item.SemanticId == "duplicate");
        Assert.Equal(DmnDiagramShapeKind.Unknown, unknown.Kind);
        Assert.Null(result.Targets[unknown.Key].SemanticHandle);
        Assert.Equal(shape.Handle, result.Targets[unknown.Key].DiagramElementHandle);
        Assert.Equal(decision.Handle, result.Targets[unplaced.Key].SemanticHandle);
        Assert.Null(unplaced.Bounds);
        Assert.Contains(result.Diagnostics, static item => item.Code == DmnDiagramProjectionDiagnosticCode.DuplicateIdentifier
            && item.Reference == "duplicate");
        Assert.Contains(result.Diagnostics, static item => item.Code == DmnDiagramProjectionDiagnosticCode.AmbiguousReference);
    }

    [Fact]
    public void PreservedUnknownXmlIdentifiersParticipateInAmbiguityChecks()
    {
        var scenario = CreateScenario();
        var document = scenario.Document with
        {
            PreservedElements =
            [
                new DmnOpaqueElement
                {
                    NamespaceUri = "urn:vendor",
                    LocalName = "opaque",
                    SourceXml = "<vendor:opaque id=\"input\"><vendor:child/></vendor:opaque>",
                },
            ],
        };

        var result = DmnDiagramProjector.Project(document);

        var unknown = Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "inputShape");
        var unplaced = Assert.Single(result.View.Shapes, static shape => shape.SemanticId == "input");
        Assert.Equal(DmnDiagramShapeKind.Unknown, unknown.Kind);
        Assert.Null(result.Targets[unknown.Key].SemanticHandle);
        Assert.Null(unplaced.Bounds);
        Assert.Contains(result.Diagnostics, static item => item.Code == DmnDiagramProjectionDiagnosticCode.DuplicateIdentifier
            && item.Reference == "input");
        Assert.Contains(result.Diagnostics, static item => item.Code == DmnDiagramProjectionDiagnosticCode.AmbiguousReference);
    }

    [Fact]
    public void UnmodeledSourceExtensionIdentifiersAreNotIgnored()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
                         xmlns:v="urn:vendor" xmlns:tns="urn:diagram-test"
                         xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
                         xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/"
                         namespace="urn:diagram-test" name="test">
              <inputData id="input" name="Input"/>
              <decision id="decision">
                <extensionElements><v:opaque id="input"/></extensionElements>
              </decision>
              <dmndi:DMNDI><dmndi:DMNDiagram>
                <dmndi:DMNShape id="shape" dmnElementRef="tns:input">
                  <dc:Bounds x="1" y="2" width="3" height="4"/>
                </dmndi:DMNShape>
              </dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """;

        var result = DmnDiagramProjector.Project(DmnXmlReader.Read(xml).Document);

        Assert.Equal(DmnDiagramShapeKind.Unknown, Assert.Single(result.View.Shapes, static item => item.ShapeId == "shape").Kind);
        Assert.Contains(result.Diagnostics, static item => item.Code == DmnDiagramProjectionDiagnosticCode.DuplicateIdentifier
            && item.Reference == "input");
    }

    [Theory]
    [InlineData("foreign:input", "urn:foreign", DmnDiagramProjectionDiagnosticCode.ForeignReference)]
    [InlineData("missing:input", null, DmnDiagramProjectionDiagnosticCode.UnresolvedReference)]
    [InlineData("local:missing", ModelNamespace, DmnDiagramProjectionDiagnosticCode.UnresolvedReference)]
    [InlineData("local:input:extra", ModelNamespace, DmnDiagramProjectionDiagnosticCode.InvalidReference)]
    public void UnresolvedOrForeignDiagramReferencesRemainUnknown(
        string lexical,
        string? namespaceUri,
        DmnDiagramProjectionDiagnosticCode expected)
    {
        var scenario = CreateScenario();
        var shape = scenario.InputShape with { DmnElementRef = new DmnQualifiedName(lexical, namespaceUri) };
        var document = ReplaceElements(scenario, [shape, scenario.DecisionShape, scenario.Edge]);

        var result = DmnDiagramProjector.Project(document);

        var unknown = Assert.Single(result.View.Shapes, static item => item.ShapeId == "inputShape");
        Assert.Equal(DmnDiagramShapeKind.Unknown, unknown.Kind);
        Assert.Equal(lexical, unknown.Name);
        Assert.Null(unknown.SemanticId);
        Assert.Null(result.Targets[unknown.Key].SemanticHandle);
        Assert.Equal(shape.Handle, result.Targets[unknown.Key].DiagramElementHandle);
        Assert.NotNull(Assert.Single(result.View.Shapes, static item => item.SemanticId == "input"));
        Assert.Contains(result.Diagnostics, item => item.Code == expected && item.Reference == lexical);
    }

    [Theory]
    [InlineData("other.dmn#input", DmnDiagramProjectionDiagnosticCode.InvalidReference)]
    [InlineData("https://example.invalid/model#input", DmnDiagramProjectionDiagnosticCode.InvalidReference)]
    [InlineData("#input%20", DmnDiagramProjectionDiagnosticCode.InvalidReference)]
    [InlineData("#missing", DmnDiagramProjectionDiagnosticCode.UnresolvedReference)]
    public void OnlyUnambiguousLocalRequirementFragmentsAreResolved(string href, DmnDiagramProjectionDiagnosticCode expected)
    {
        var scenario = CreateScenario();
        var requirement = scenario.Requirement with { Source = scenario.Requirement.Source! with { Href = href } };
        var decision = scenario.Decision with { Requirements = [requirement] };
        var document = scenario.Document with { DrgElements = [scenario.Input, decision] };

        var result = DmnDiagramProjector.Project(document);

        var edge = Assert.Single(result.View.Edges, static item => item.EdgeId == "edge");
        var owner = Assert.Single(result.View.Shapes, static item => item.ShapeId == "decisionShape");
        Assert.Null(edge.SourceShapeKey);
        Assert.Equal(owner.Key, edge.TargetShapeKey);
        Assert.Contains(result.Diagnostics, item => item.Code == expected
            && item.Reference == href && item.PresentationKey == edge.Key);
    }

    [Fact]
    public void ForeignExplicitDiagramEndpointNeverFallsBackToMatchingSemanticShape()
    {
        var scenario = CreateScenario();
        var edge = scenario.Edge with { SourceElement = new DmnQualifiedName("foreign:inputShape", "urn:foreign") };

        var result = DmnDiagramProjector.Project(ReplaceElements(scenario, [scenario.InputShape, scenario.DecisionShape, edge]));

        var projected = Assert.Single(result.View.Edges, static item => item.EdgeId == "edge");
        Assert.Null(projected.SourceShapeKey);
        Assert.NotNull(projected.TargetShapeKey);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.ForeignReference
            && item.PresentationKey == projected.Key && item.Reference == "foreign:inputShape");
    }

    [Fact]
    public void DuplicateShapeIdentifiersMakeExplicitEndpointAmbiguous()
    {
        var scenario = CreateScenario();
        var second = scenario.InputShape with { Handle = DmnElementHandle.Create() };

        var result = DmnDiagramProjector.Project(
            ReplaceElements(scenario, [scenario.InputShape, second, scenario.DecisionShape, scenario.Edge]));

        var edge = Assert.Single(result.View.Edges, static item => item.EdgeId == "edge");
        Assert.Null(edge.SourceShapeKey);
        Assert.Contains(result.Diagnostics, static item => item.Code == DmnDiagramProjectionDiagnosticCode.DuplicateIdentifier
            && item.Reference == "inputShape");
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.AmbiguousReference
            && item.PresentationKey == edge.Key);
    }

    [Fact]
    public void MultipleDepictionsNeedAnExplicitEndpointInsteadOfGuessing()
    {
        var scenario = CreateScenario();
        var second = scenario.InputShape with { Handle = DmnElementHandle.Create(), Id = "inputShape2" };
        var withoutEndpoint = scenario.Edge with { SourceElement = null };
        var ambiguous = DmnDiagramProjector.Project(
            ReplaceElements(scenario, [scenario.InputShape, second, scenario.DecisionShape, withoutEndpoint]));
        var explicitEdge = scenario.Edge with { SourceElement = QName("inputShape2") };
        var explicitResult = DmnDiagramProjector.Project(
            ReplaceElements(scenario, [scenario.InputShape, second, scenario.DecisionShape, explicitEdge]));

        var ambiguousEdge = Assert.Single(ambiguous.View.Edges, static item => item.EdgeId == "edge");
        Assert.Null(ambiguousEdge.SourceShapeKey);
        Assert.Contains(ambiguous.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.AmbiguousEndpoint
            && item.PresentationKey == ambiguousEdge.Key);
        var projectedSecond = Assert.Single(explicitResult.View.Shapes, static shape => shape.ShapeId == "inputShape2");
        Assert.Equal(projectedSecond.Key, Assert.Single(explicitResult.View.Edges, static item => item.EdgeId == "edge").SourceShapeKey);
    }

    [Fact]
    public void ExplicitDiagramEndpointMustRepresentTheSemanticEndpoint()
    {
        var scenario = CreateScenario();
        var edge = scenario.Edge with { SourceElement = QName("decisionShape") };

        var result = DmnDiagramProjector.Project(ReplaceElements(scenario, [scenario.InputShape, scenario.DecisionShape, edge]));

        var projected = Assert.Single(result.View.Edges, static item => item.EdgeId == "edge");
        Assert.Null(projected.SourceShapeKey);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.EndpointMismatch
            && item.PresentationKey == projected.Key);
    }

    [Fact]
    public void AmbiguousDiagramHandleDoesNotSelectEitherDiagram()
    {
        var scenario = CreateScenario();
        var second = scenario.Diagram with { Id = "other", Elements = [] };
        var document = scenario.Document with
        {
            DiagramInterchange = new DmnDiagramInterchange { Diagrams = [scenario.Diagram, second] },
        };

        var defaultResult = DmnDiagramProjector.Project(document);
        var explicitResult = DmnDiagramProjector.Project(document, scenario.Diagram.Handle);

        Assert.Null(defaultResult.DiagramHandle);
        Assert.Null(explicitResult.DiagramHandle);
        Assert.Contains(defaultResult.Diagnostics, static item =>
            item.Code == DmnDiagramProjectionDiagnosticCode.AmbiguousDiagramHandle);
        Assert.Contains(explicitResult.Diagnostics, static item =>
            item.Code == DmnDiagramProjectionDiagnosticCode.AmbiguousDiagramHandle);
        Assert.All(explicitResult.View.Shapes, static shape => Assert.Null(shape.Bounds));
    }

    [Fact]
    public void UnsupportedDiagramElementRemainsInspectableWithoutClaimingGeometry()
    {
        var scenario = CreateScenario();
        var unsupported = new UnsupportedDiagramElement { Id = "unsupported", DmnElementRef = QName("decision") };
        var document = ReplaceElements(scenario, [scenario.InputShape, unsupported, scenario.Edge]);

        var result = DmnDiagramProjector.Project(document);

        var projected = Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "unsupported");
        var unplaced = Assert.Single(result.View.Shapes,
            static shape => shape.SemanticId == "decision" && shape.ShapeId is null);
        Assert.Equal(DmnDiagramShapeKind.Unknown, projected.Kind);
        Assert.Null(projected.Bounds);
        Assert.Equal(scenario.Decision.Handle, result.Targets[projected.Key].SemanticHandle);
        Assert.Equal(unsupported.Handle, result.Targets[projected.Key].DiagramElementHandle);
        Assert.Same(unsupported, result.Targets[projected.Key].OriginalDiagramElement);
        Assert.Null(unplaced.Bounds);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind
            && item.PresentationKey == projected.Key);
    }

    [Fact]
    public void AssociationEndpointsUseSemanticReferencesWithoutInferringAnInvalidDirection()
    {
        var scenario = CreateScenario();
        var annotation = new DmnTextAnnotation { Id = "annotation", Text = "Note" };
        var association = new DmnAssociation
        {
            Id = "association",
            Source = new DmnElementReference { Href = "#annotation" },
            Target = new DmnElementReference { Href = "#input" },
            AssociationDirection = "invalid",
        };
        var annotationShape = new DmnShape { Id = "annotationShape", DmnElementRef = QName("annotation"), Bounds = Bounds() };
        var associationEdge = new DmnEdge
        {
            Id = "associationEdge",
            DmnElementRef = QName("association"),
            Waypoints = [new DmnPoint { X = 1, Y = 2 }, new DmnPoint { X = 3, Y = 4 }],
        };
        var document = ReplaceElements(scenario,
            [scenario.InputShape, scenario.DecisionShape, annotationShape, scenario.Edge, associationEdge]) with
        {
            Artifacts = [annotation, association],
        };

        var result = DmnDiagramProjector.Project(document);

        var edge = Assert.Single(result.View.Edges, static item => item.EdgeId == "associationEdge");
        Assert.Equal(DmnDiagramAssociationDirection.None, edge.AssociationDirection);
        Assert.Equal(Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "annotationShape").Key, edge.SourceShapeKey);
        Assert.Equal(Assert.Single(result.View.Shapes, static shape => shape.ShapeId == "inputShape").Key, edge.TargetShapeKey);
        Assert.Contains(result.Diagnostics, item => item.Code == DmnDiagramProjectionDiagnosticCode.InvalidAssociationDirection
            && item.PresentationKey == edge.Key && item.Reference == "invalid");
    }

    [Fact]
    public void UnknownDiagramElementCanBeSelectedByItsOwnHandle()
    {
        var scenario = CreateScenario();
        var unknown = scenario.InputShape with { DmnElementRef = QName("missing") };
        var document = ReplaceElements(scenario, [unknown, scenario.DecisionShape, scenario.Edge]);
        var selection = new DmnEditorSelection(Diagram: scenario.Diagram.Handle, DiagramElement: unknown.Handle);

        var result = DmnDiagramProjector.Project(document, scenario.Diagram.Handle, selection);

        var shape = Assert.Single(result.View.Shapes, static item => item.ShapeId == "inputShape");
        Assert.True(shape.IsSelected);
        Assert.Null(result.Targets[shape.Key].SemanticHandle);
        Assert.Equal(unknown.Handle, result.Targets[shape.Key].DiagramElementHandle);
    }

    [Fact]
    public void UninspectablePreservedXmlPreventsUnsafeReferenceResolution()
    {
        var scenario = CreateScenario();
        var document = scenario.Document with
        {
            PreservedElements = [new DmnOpaqueElement { NamespaceUri = "urn:v", LocalName = "bad", SourceXml = "<bad" }],
        };

        var result = DmnDiagramProjector.Project(document);

        Assert.Contains(result.Diagnostics, static item => item.Code == DmnDiagramProjectionDiagnosticCode.UninspectablePreservedContent);
        Assert.Equal(DmnDiagramShapeKind.Unknown, Assert.Single(result.View.Shapes, static item => item.ShapeId == "inputShape").Kind);
        Assert.Null(result.Targets[Assert.Single(result.View.Shapes, static item => item.ShapeId == "inputShape").Key].SemanticHandle);
    }

    private static Scenario CreateScenario()
    {
        var input = new DmnInputData { Id = "input", Name = "Input" };
        var requirement = new DmnRequirement
        {
            Id = "requirement",
            Kind = DmnRequirementKind.Information,
            SourceKind = DmnRequirementSourceKind.Input,
            Source = new DmnElementReference { Href = "#input" },
        };
        var decision = new DmnDecision { Id = "decision", Name = "Decision", Requirements = [requirement] };
        var inputShape = new DmnShape { Id = "inputShape", DmnElementRef = QName("input"), Bounds = Bounds() };
        var decisionShape = new DmnShape { Id = "decisionShape", DmnElementRef = QName("decision"), Bounds = Bounds() };
        var edge = new DmnEdge
        {
            Id = "edge",
            DmnElementRef = QName("requirement"),
            SourceElement = QName("inputShape"),
            TargetElement = QName("decisionShape"),
            Waypoints = [new DmnPoint { X = 1, Y = 2 }, new DmnPoint { X = 3, Y = 4 }],
        };
        var diagram = new DmnDiagramModel { Id = "diagram", Elements = [inputShape, decisionShape, edge] };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Namespace = ModelNamespace },
            DrgElements = [input, decision],
            DiagramInterchange = new DmnDiagramInterchange { Diagrams = [diagram] },
        };
        return new Scenario(document, input, decision, requirement, diagram, inputShape, decisionShape, edge);
    }

    private static DmnDocument ReplaceElements(Scenario scenario, System.Collections.Immutable.ImmutableArray<DmnDiagramElement> elements) =>
        scenario.Document with
        {
            DiagramInterchange = scenario.Document.DiagramInterchange! with
            {
                Diagrams = [scenario.Diagram with { Elements = elements }],
            },
        };

    private static DmnQualifiedName QName(string id) => new($"local:{id}", ModelNamespace);

    private static DmnBounds Bounds() => new() { X = 1, Y = 2, Width = 30, Height = 40 };

    private sealed record Scenario(
        DmnDocument Document,
        DmnInputData Input,
        DmnDecision Decision,
        DmnRequirement Requirement,
        DmnDiagramModel Diagram,
        DmnShape InputShape,
        DmnShape DecisionShape,
        DmnEdge Edge);

    private sealed record UnsupportedDiagramElement : DmnDiagramElement;
}
