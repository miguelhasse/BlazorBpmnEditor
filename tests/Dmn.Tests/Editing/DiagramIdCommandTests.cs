using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DiagramIdCommandTests
{
    [Fact]
    public void AssignMissingIdsEnablesExplicitDiagramDepictionAndConnection()
    {
        var original = DiagramTestData.Fixture("missing-ids-no-di.dmn");
        var input = Assert.Single(original.DrgElements.OfType<DmnInputData>());
        var decision = original.DrgElements.OfType<DmnDecision>().First();
        var diagram = new DmnDiagramModel();
        var shape = new DmnShape();
        using var session = new DmnEditorSession(original, "fixture");

        Assert.True(session.Execute(new DmnDiagramAssignElementIdCommand(input.Handle, "input_request")).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramAssignElementIdCommand(decision.Handle, "decision_greeting")).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramCreateCommand(diagram)).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramAssignDiagramIdCommand(diagram.Handle, "diagram_main")).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramCreateDepictionCommand(diagram.Handle, input.Handle, shape)).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramAssignDepictionIdCommand(diagram.Handle, shape.Handle, "shape_request")).IsSuccess);
        var relationship = session.Execute(new DmnDiagramConnectCommand(
            DmnRelationshipKind.InformationRequirement, input.Handle, decision.Handle, new DmnRequirement()));
        Assert.True(relationship.IsSuccess, relationship.Message);

        var xml = DiagramTestData.Export(session.Document);
        Assert.Contains("v:state=\"draft\"", xml, StringComparison.Ordinal);
        Assert.Contains("<text>\"Hello \" + request</text>", xml, StringComparison.Ordinal);
        Assert.Contains("id=\"input_request\"", xml, StringComparison.Ordinal);
        Assert.Contains("id=\"decision_greeting\"", xml, StringComparison.Ordinal);
        Assert.Contains("id=\"diagram_main\"", xml, StringComparison.Ordinal);
        Assert.Contains("id=\"shape_request\"", xml, StringComparison.Ordinal);
        var actualDiagram = Assert.Single(session.Document.DiagramInterchange!.Diagrams);
        Assert.Null(Assert.Single(actualDiagram.Elements.OfType<DmnShape>()).Bounds);
        Assert.True(session.Undo().IsChanged);
        Assert.Empty(session.Document.DrgElements.OfType<DmnDecision>().First().Requirements);
    }

    [Fact]
    public void AssignMissingImportedDiagramAndDepictionIdsPreservesAllGeometry()
    {
        var original = DiagramTestData.Fixture("missing-di-geometry.dmn");
        using var session = new DmnEditorSession(original, "fixture");
        original = session.Document;
        var diagram = Assert.Single(original.DiagramInterchange!.Diagrams);
        var edge = Assert.Single(diagram.Elements.OfType<DmnEdge>());
        var shape = diagram.Elements.OfType<DmnShape>().First();
        Assert.True(session.Execute(new DmnDiagramAssignDiagramIdCommand(diagram.Handle, "diagram_id")).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramAssignDepictionIdCommand(diagram.Handle, shape.Handle, "shape_id")).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramAssignDepictionIdCommand(diagram.Handle, edge.Handle, "edge_id")).IsSuccess);
        var updated = Assert.Single(session.Document.DiagramInterchange!.Diagrams);
        Assert.Equal(diagram.Elements.OfType<DmnShape>().First().Bounds,
            updated.Elements.OfType<DmnShape>().First().Bounds);
        Assert.Empty(Assert.Single(updated.Elements.OfType<DmnEdge>()).Waypoints);
        Assert.Contains("The schema permits omitted bounds and waypoints", DiagramTestData.Export(session.Document), StringComparison.Ordinal);
        Assert.True(session.Undo().IsChanged);
        Assert.Null(Assert.Single(Assert.Single(session.Document.DiagramInterchange!.Diagrams).Elements.OfType<DmnEdge>()).Id);
    }

    [Fact]
    public void AssignRequirementIdAllowsExplicitEdgeDepiction()
    {
        var input = new DmnInputData { Id = "input" };
        var requirement = new DmnRequirement
        {
            SourceKind = DmnRequirementSourceKind.Input,
            Source = new DmnElementReference { Href = "#input" },
        };
        var decision = new DmnDecision { Id = "decision", Requirements = [requirement] };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(input, decision));
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        using var session = new DmnEditorSession(document, "document");

        Assert.True(session.Execute(new DmnDiagramAssignElementIdCommand(requirement.Handle, "requirement")).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramCreateDepictionCommand(diagram.Handle, requirement.Handle, new DmnEdge())).IsSuccess);

        var edge = Assert.Single(Assert.Single(session.Document.DiagramInterchange!.Diagrams).Elements.OfType<DmnEdge>());
        Assert.Equal("requirement", edge.DmnElementRef!.LocalName);
        Assert.Empty(edge.Waypoints);
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("123start")]
    [InlineData("prefix:name")]
    public void IdAssignmentRejectsInvalidXmlNcNames(string id)
    {
        var node = new DmnDecision();
        var document = DiagramTestData.Empty(node);
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramAssignElementIdCommand(node.Handle, id));

        Assert.Equal("DMN_DRD_INVALID_ID", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void ExistingIdCannotBeReplacedAndSameIdIsNoOp()
    {
        var node = new DmnDecision { Id = "existing" };
        var document = DiagramTestData.Empty(node);
        using var session = new DmnEditorSession(document, "document");

        var same = session.Execute(new DmnDiagramAssignElementIdCommand(node.Handle, "existing"));
        var renamed = session.Execute(new DmnDiagramAssignElementIdCommand(node.Handle, "replacement"));

        Assert.True(same.IsSuccess);
        Assert.False(same.IsChanged);
        Assert.Equal("DMN_DRD_ID_IMMUTABLE", renamed.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void AssignmentRejectsIdUsedByOpaqueVendorContent()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <extensionElements><v:item v:id="taken"/></extensionElements><decision/>
            </definitions>
            """).Document;
        var node = Assert.Single(document.DrgElements);
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramAssignElementIdCommand(node.Handle, "taken"));

        Assert.Equal("DMN_DRD_DUPLICATE_ID", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Theory]
    [InlineData("#future-id")]
    [InlineData("#future%2Did")]
    public void AssignmentDoesNotImplicitlyBindAnExistingUnresolvedReference(string reference)
    {
        var document = DmnXmlReader.Read($"""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <inputData/><decision><informationRequirement><requiredInput href="{reference}"/></informationRequirement></decision>
            </definitions>
            """).Document;
        var input = Assert.Single(document.DrgElements.OfType<DmnInputData>());
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramAssignElementIdCommand(input.Handle, "future-id"));

        Assert.Equal("DMN_DRD_EXISTING_REFERENCE", result.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.Contains(reference, DiagramTestData.Export(session.Document), StringComparison.Ordinal);
    }

    [Fact]
    public void CreatingNodeDoesNotImplicitlyBindExistingUnresolvedDepiction()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
              xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/" xmlns:tns="urn:d" name="D" namespace="urn:d">
              <dmndi:DMNDI><dmndi:DMNDiagram><dmndi:DMNShape dmnElementRef="tns:future"/></dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """).Document;
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramCreateNodeCommand(new DmnDecision { Id = "future" }));

        Assert.Equal("DMN_DRD_EXISTING_REFERENCE", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void CommandsDoNotAuthorInvalidIdsOrAcceptUninitializedServiceArrays()
    {
        var document = DiagramTestData.Empty();
        var invalidNode = new DmnDecision { Id = "not valid" };
        var invalidDiagram = new DmnDiagramModel { Id = "1" };
        var invalidService = new DmnDecisionService { OutputDecisions = default };
        using var session = new DmnEditorSession(document, "document");

        Assert.Equal("DMN_DRD_INVALID_ID", session.Execute(new DmnDiagramCreateNodeCommand(invalidNode)).ErrorCode);
        Assert.Equal("DMN_DRD_INVALID_ID", session.Execute(new DmnDiagramCreateCommand(invalidDiagram)).ErrorCode);
        Assert.Equal("DMN_DRD_NODE_NOT_EMPTY", session.Execute(new DmnDiagramCreateNodeCommand(invalidService)).ErrorCode);
        Assert.Same(document, session.Document);
    }
}
