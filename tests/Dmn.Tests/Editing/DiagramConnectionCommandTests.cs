using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DiagramConnectionCommandTests
{
    [Fact]
    public void DuplicateIdInOpaqueContentMakesExistingDependencyAmbiguous()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <extensionElements><v:item id="first"/></extensionElements>
              <inputData id="first"/><decision id="owner"><informationRequirement><requiredInput href="#first"/></informationRequirement></decision>
              <inputData id="second"/><decision id="target"/>
            </definitions>
            """).Document;
        var source = document.DrgElements.OfType<DmnInputData>().Single(item => item.Id == "second");
        var target = document.DrgElements.OfType<DmnDecision>().Single(item => item.Id == "target");
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle, new DmnRequirement()));

        Assert.Equal("DMN_DRD_UNRESOLVED_DEPENDENCY", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void PercentEncodedRequirementReferenceDoesNotAllowDuplicateConnection()
    {
        var source = new DmnInputData { Id = "input-data" };
        var target = new DmnDecision
        {
            Id = "target",
            Requirements = [new DmnRequirement { SourceKind = DmnRequirementSourceKind.Input, Source = new DmnElementReference { Href = "#input%2Ddata" } }],
        };
        var document = DiagramTestData.Empty(source, target);
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle, new DmnRequirement()));

        Assert.Equal("DMN_DRD_DUPLICATE_RELATIONSHIP", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void ExplicitEdgeEndpointMustHaveGloballyUniqueDepictionId()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
              xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/" xmlns:tns="urn:d" xmlns:v="urn:vendor"
              name="D" namespace="urn:d">
              <extensionElements><v:item id="shape_source"/></extensionElements>
              <inputData id="source"/><decision id="target"/>
              <dmndi:DMNDI><dmndi:DMNDiagram>
                <dmndi:DMNShape id="shape_source" dmnElementRef="tns:source"/>
              </dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """).Document;
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        var source = document.DrgElements.OfType<DmnInputData>().Single();
        var target = document.DrgElements.OfType<DmnDecision>().Single();
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle,
            new DmnRequirement { Id = "requirement" }, diagram.Handle,
            new DmnEdge { SourceElement = new DmnQualifiedName("tns:shape_source", "urn:d") }));

        Assert.Equal("DMN_DRD_EDGE_ENDPOINT", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Theory]
    [InlineData(DmnRelationshipKind.InformationRequirement, "input", "decision", DmnRequirementSourceKind.Input)]
    [InlineData(DmnRelationshipKind.InformationRequirement, "decision", "decision", DmnRequirementSourceKind.Decision)]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, "bkm", "decision", DmnRequirementSourceKind.Knowledge)]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, "bkm", "bkm", DmnRequirementSourceKind.Knowledge)]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, "service", "decision", DmnRequirementSourceKind.Knowledge)]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, "service", "bkm", DmnRequirementSourceKind.Knowledge)]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, "source", "decision", DmnRequirementSourceKind.Authority)]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, "source", "bkm", DmnRequirementSourceKind.Authority)]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, "source", "source", DmnRequirementSourceKind.Authority)]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, "decision", "source", DmnRequirementSourceKind.Decision)]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, "input", "source", DmnRequirementSourceKind.Input)]
    public void ConnectEveryAllowedRequirementUsesTargetOwnershipAndUndo(
        DmnRelationshipKind kind,
        string sourceKind,
        string targetKind,
        DmnRequirementSourceKind expectedSourceKind)
    {
        var source = Node(sourceKind, "source");
        var target = Node(targetKind, "target");
        var document = DiagramTestData.Empty(source, target);
        var requirement = new DmnRequirement { Id = "requirement" };
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramConnectCommand(kind, source.Handle, target.Handle, requirement));

        Assert.True(result.IsSuccess, result.Message);
        var actualTarget = session.Document.DrgElements.Single(item => item.Handle == target.Handle);
        var actual = Assert.Single(actualTarget.Requirements);
        Assert.Equal(requirement.Handle, actual.Handle);
        Assert.Equal(expectedSourceKind, actual.SourceKind);
        Assert.Equal("#source", actual.Source!.Href);
        Assert.Empty(session.Document.DrgElements.Single(item => item.Handle == source.Handle).Requirements);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.True(session.Redo().IsChanged);
        Assert.Single(session.Document.DrgElements.Single(item => item.Handle == target.Handle).Requirements);
    }

    [Fact]
    public void ConnectAssociationBetweenArtifactAndDecisionAndDeleteIt()
    {
        var decision = new DmnDecision { Id = "decision" };
        var annotation = new DmnTextAnnotation { Id = "annotation", Text = "note" };
        var document = DiagramTestData.Empty(decision) with { Artifacts = [annotation] };
        var association = new DmnAssociation { Id = "association", AssociationDirection = "Both" };
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.Association, annotation.Handle, decision.Handle, association));

        Assert.True(result.IsSuccess, result.Message);
        var connected = session.Document.Artifacts.OfType<DmnAssociation>().Single();
        Assert.Equal("#annotation", connected.Source!.Href);
        Assert.Equal("#decision", connected.Target!.Href);
        Assert.Equal("Both", connected.AssociationDirection);
        Assert.True(session.Execute(new DmnDiagramDeleteElementCommand(association.Handle)).IsSuccess);
        Assert.Empty(session.Document.Artifacts.OfType<DmnAssociation>());
        Assert.True(session.Undo().IsChanged);
        Assert.Single(session.Document.Artifacts.OfType<DmnAssociation>());
    }

    [Fact]
    public void InvalidEndpointPairAndMissingOrAmbiguousIdsRefuse()
    {
        var source = new DmnInputData { Id = "source" };
        var target = new DmnInputData { Id = "target" };
        var noId = new DmnDecision();
        var duplicate = new DmnDecision { Id = "source" };
        var document = DiagramTestData.Empty(source, target, noId, duplicate);
        using var session = new DmnEditorSession(document, "document");

        var invalid = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle, new DmnRequirement()));
        var missing = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, noId.Handle, new DmnRequirement()));
        var ambiguous = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, duplicate.Handle, new DmnRequirement()));

        Assert.Equal("DMN-DRD-ENDPOINT", invalid.ErrorCode);
        Assert.Equal("DMN_DRD_ID_REQUIRED", missing.ErrorCode);
        Assert.Equal("DMN_DRD_AMBIGUOUS_ID", ambiguous.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void DuplicateRequirementAndPrepopulatedShellAreRefused()
    {
        var source = new DmnInputData { Id = "source" };
        var target = new DmnDecision { Id = "target" };
        var note = new DmnTextAnnotation { Id = "note" };
        using var session = new DmnEditorSession(DiagramTestData.Empty(source, target) with { Artifacts = [note] }, "document");
        Assert.True(session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle, new DmnRequirement())).IsSuccess);

        var duplicate = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle, new DmnRequirement()));
        var prepopulated = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.Association, source.Handle, note.Handle,
            new DmnAssociation { Source = new DmnElementReference { Href = "#source" } }));

        Assert.Equal("DMN_DRD_DUPLICATE_RELATIONSHIP", duplicate.ErrorCode);
        Assert.Equal("DMN_DRD_INVALID_RELATIONSHIP", prepopulated.ErrorCode);
        Assert.Single(session.Document.DrgElements.Single(item => item.Handle == target.Handle).Requirements);
    }

    [Fact]
    public void TransitiveAndSelfCyclesAreRejected()
    {
        var first = new DmnDecision { Id = "first" };
        var second = new DmnDecision
        {
            Id = "second",
            Requirements = [new DmnRequirement { Source = new DmnElementReference { Href = "#first" } }],
        };
        var third = new DmnDecision
        {
            Id = "third",
            Requirements = [new DmnRequirement { Source = new DmnElementReference { Href = "#second" } }],
        };
        var document = DiagramTestData.Empty(first, second, third);
        using var session = new DmnEditorSession(document, "document");

        var cycle = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, third.Handle, first.Handle, new DmnRequirement()));
        var self = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, first.Handle, first.Handle, new DmnRequirement()));

        Assert.Equal("DMN_DRD_CYCLE", cycle.ErrorCode);
        Assert.Equal("DMN_DRD_CYCLE", self.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void UnresolvedImportedDependencyRefusesCycleSensitiveEditButNotAssociation()
    {
        var source = new DmnInputData { Id = "source" };
        var target = new DmnDecision { Id = "target" };
        var foreign = new DmnDecision
        {
            Id = "foreignConsumer",
            Requirements = [new DmnRequirement { Source = new DmnElementReference { Href = "external.dmn#outside" } }],
        };
        var note = new DmnTextAnnotation { Id = "note" };
        using var session = new DmnEditorSession(DiagramTestData.Empty(source, target, foreign) with { Artifacts = [note] }, "document");

        var requirement = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle, new DmnRequirement()));
        var association = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.Association, source.Handle, note.Handle, new DmnAssociation()));

        Assert.Equal("DMN_DRD_UNRESOLVED_DEPENDENCY", requirement.ErrorCode);
        Assert.True(association.IsSuccess, association.Message);
    }

    [Fact]
    public void ConnectCanAddExplicitEdgeWithDistinctSemanticAndDiagramIdentities()
    {
        var source = new DmnInputData { Id = "source" };
        var target = new DmnDecision { Id = "target" };
        var sourceShape = new DmnShape { Id = "sourceShape", DmnElementRef = DiagramTestData.Reference("source") };
        var targetShape = new DmnShape { Id = "targetShape", DmnElementRef = DiagramTestData.Reference("target") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(source, target), sourceShape, targetShape);
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        var requirement = new DmnRequirement { Id = "requirement" };
        var edge = new DmnEdge
        {
            Id = "edge",
            SourceElement = DiagramTestData.Reference("sourceShape"),
            TargetElement = DiagramTestData.Reference("targetShape"),
            Waypoints = [new DmnPoint { X = 1, Y = 2 }, new DmnPoint { X = 3, Y = 4 }],
        };
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle, requirement, diagram.Handle, edge));

        Assert.True(result.IsSuccess, result.Message);
        var actual = Assert.IsType<DmnEdge>(Assert.Single(
            Assert.Single(session.Document.DiagramInterchange!.Diagrams).Elements, item => item.Handle == edge.Handle));
        Assert.Equal("requirement", actual.DmnElementRef!.LocalName);
        Assert.Equal("sourceShape", actual.SourceElement!.LocalName);
        Assert.NotEqual(requirement.Handle, actual.Handle);
        Assert.Equal(2, actual.Waypoints.Length);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void ConnectRejectsEdgeWithMismatchedDepictionOrMissingRelationshipId()
    {
        var source = new DmnInputData { Id = "source" };
        var target = new DmnDecision { Id = "target" };
        var shape = new DmnShape { Id = "wrongShape", DmnElementRef = DiagramTestData.Reference("target") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(source, target), shape);
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        using var session = new DmnEditorSession(document, "document");
        var edge = new DmnEdge { SourceElement = DiagramTestData.Reference("wrongShape") };

        var mismatch = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle,
            new DmnRequirement { Id = "requirement" }, diagram.Handle, edge));
        var missingId = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle,
            new DmnRequirement(), diagram.Handle, new DmnEdge()));

        Assert.Equal("DMN_DRD_EDGE_ENDPOINT", mismatch.ErrorCode);
        Assert.Equal("DMN_DRD_ID_REQUIRED", missingId.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Theory]
    [InlineData(DiagramServiceMembershipKind.OutputDecision)]
    [InlineData(DiagramServiceMembershipKind.EncapsulatedDecision)]
    [InlineData(DiagramServiceMembershipKind.InputDecision)]
    [InlineData(DiagramServiceMembershipKind.InputData)]
    public void ServiceMembershipAddRemoveAndUndoIsAtomic(DiagramServiceMembershipKind kind)
    {
        var member = kind == DiagramServiceMembershipKind.InputData
            ? (DmnDrgElement)new DmnInputData { Id = "member" }
            : new DmnDecision { Id = "member" };
        var service = new DmnDecisionService { Id = "service" };
        var document = DiagramTestData.Empty(member, service);
        using var session = new DmnEditorSession(document, "document");

        var added = session.Execute(new DmnDiagramSetServiceMembershipCommand(service.Handle, member.Handle, kind, true));

        Assert.True(added.IsSuccess, added.Message);
        Assert.Equal("#member", Assert.Single(Members((DmnDecisionService)session.Document.DrgElements[1], kind)).Href);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.True(session.Redo().IsChanged);
        var removed = session.Execute(new DmnDiagramSetServiceMembershipCommand(service.Handle, member.Handle, kind, false));
        Assert.True(removed.IsSuccess, removed.Message);
        Assert.Empty(Members((DmnDecisionService)session.Document.DrgElements[1], kind));
    }

    [Fact]
    public void ServiceMembershipRejectsCycleAndUnresolvedExistingMember()
    {
        var service = new DmnDecisionService { Id = "service" };
        var decision = new DmnDecision
        {
            Id = "decision",
            Requirements = [new DmnRequirement
            {
                Kind = DmnRequirementKind.Knowledge,
                SourceKind = DmnRequirementSourceKind.Knowledge,
                Source = new DmnElementReference { Href = "#service" },
            }],
        };
        using var session = new DmnEditorSession(DiagramTestData.Empty(service, decision), "document");
        var cycle = session.Execute(new DmnDiagramSetServiceMembershipCommand(
            service.Handle, decision.Handle, DiagramServiceMembershipKind.OutputDecision, true));

        var unresolvedService = service with
        {
            OutputDecisions = [new DmnElementReference { Href = "external.dmn#missing" }],
        };
        using var other = new DmnEditorSession(DiagramTestData.Empty(unresolvedService, new DmnDecision { Id = "other" }), "other");
        var member = (DmnDecision)other.Document.DrgElements[1];
        var unresolved = other.Execute(new DmnDiagramSetServiceMembershipCommand(
            unresolvedService.Handle, member.Handle, DiagramServiceMembershipKind.EncapsulatedDecision, true));

        Assert.Equal("DMN_DRD_CYCLE", cycle.ErrorCode);
        Assert.Equal("DMN_DRD_UNRESOLVED_DEPENDENCY", unresolved.ErrorCode);
    }

    [Fact]
    public void RemovingServiceReferenceWithVendorAttributesRefuses()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <decision id="decision"/><decisionService id="service"><outputDecision href="#decision" v:keep="yes"/></decisionService>
            </definitions>
            """).Document;
        var service = document.DrgElements.OfType<DmnDecisionService>().Single();
        var decision = document.DrgElements.OfType<DmnDecision>().Single();
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramSetServiceMembershipCommand(
            service.Handle, decision.Handle, DiagramServiceMembershipKind.OutputDecision, false));

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Diagnostics, static item => item.Code == "DMN_EXPORT_UNSAFE");
        Assert.Same(document, session.Document);
    }

    private static DmnDrgElement Node(string kind, string id) => kind switch
    {
        "decision" => new DmnDecision { Id = id },
        "input" => new DmnInputData { Id = id },
        "bkm" => new DmnBusinessKnowledgeModel { Id = id },
        "source" => new DmnKnowledgeSource { Id = id },
        "service" => new DmnDecisionService { Id = id },
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static ImmutableArray<DmnElementReference> Members(DmnDecisionService service, DiagramServiceMembershipKind kind) => kind switch
    {
        DiagramServiceMembershipKind.OutputDecision => service.OutputDecisions,
        DiagramServiceMembershipKind.EncapsulatedDecision => service.EncapsulatedDecisions,
        DiagramServiceMembershipKind.InputDecision => service.InputDecisions,
        DiagramServiceMembershipKind.InputData => service.InputData,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
