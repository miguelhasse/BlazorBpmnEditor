using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DiagramReconnectCommandTests
{
    [Fact]
    public void ApplyImportedRequirementPreservesSourceContentHandlesGeometryAndUndo()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor"
              name="DRD" namespace="urn:diagram-tests">
              <inputData id="first"/><inputData id="second"/>
              <decision id="owner"><informationRequirement id="requirement" v:tag="keep">
                <!-- retained --><requiredInput href="#first" v:ref="keep"/>
              </informationRequirement></decision>
            </definitions>
            """;
        var imported = DmnXmlReader.Read(xml).Document;
        var owner = imported.DrgElements.OfType<DmnDecision>().Single();
        var requirement = Assert.Single(owner.Requirements);
        var edge = new DmnEdge { Id = "edge", DmnElementRef = DiagramTestData.Reference("requirement"), Waypoints = [new DmnPoint { X = 1.25, Y = -3 }] };
        var document = DiagramTestData.WithDiagram(imported, edge);
        var diagram = document.DiagramInterchange!.Diagrams[0];
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramReconnectCommand(
            diagram.Handle, edge.Handle, imported.DrgElements[1].Handle, owner.Handle));

        Assert.True(result.IsSuccess, result.Message);
        var actual = Assert.Single(session.Document.DrgElements.OfType<DmnDecision>().Single().Requirements);
        Assert.Equal(requirement.Handle, actual.Handle);
        Assert.Equal(requirement.Id, actual.Id);
        Assert.Equal(requirement.Source!.Handle, actual.Source!.Handle);
        Assert.Equal("#second", actual.Source.Href);
        var actualEdge = Assert.IsType<DmnEdge>(Assert.Single(session.Document.DiagramInterchange!.Diagrams[0].Elements));
        Assert.Equal(edge.Handle, actualEdge.Handle);
        Assert.Equal(edge.Waypoints, actualEdge.Waypoints);
        Assert.Contains("v:tag=\"keep\"", DiagramTestData.Export(session.Document));
        Assert.Contains("<!-- retained --><requiredInput href=\"#second\" v:ref=\"keep\"/>", DiagramTestData.Export(session.Document));
        Assert.Equal(xml, imported.Source!.OriginalXml);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
        Assert.True(session.Redo().IsChanged);
        Assert.Equal("#second", session.Document.DrgElements.OfType<DmnDecision>().Single().Requirements[0].Source!.Href);
    }

    [Fact]
    public void ApplyNewRequirementCanMoveOwnershipWithoutReplacingReference()
    {
        var input = new DmnInputData { Id = "input" };
        var requirement = new DmnRequirement { Id = "requirement", SourceKind = DmnRequirementSourceKind.Input, Source = new DmnElementReference { Href = "#input" } };
        var first = new DmnDecision { Id = "first", Requirements = [requirement] };
        var second = new DmnDecision { Id = "second" };
        var edge = new DmnEdge { DmnElementRef = DiagramTestData.Reference("requirement") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(input, first, second), edge);
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramReconnectCommand(
            document.DiagramInterchange!.Diagrams[0].Handle, edge.Handle, input.Handle, second.Handle));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Empty(session.Document.DrgElements[1].Requirements);
        var moved = Assert.Single(session.Document.DrgElements[2].Requirements);
        Assert.Equal(requirement.Handle, moved.Handle);
        Assert.Equal(requirement.Source!.Handle, moved.Source!.Handle);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyImportedRequirementWithChangedParentOrReferenceKindRefusesAtomically(bool changeParent)
    {
        var imported = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:diagram-tests">
              <inputData id="input"/><decision id="first"><informationRequirement id="r"><requiredInput href="#input"/></informationRequirement></decision>
              <decision id="second"/>
            </definitions>
            """).Document;
        var edge = new DmnEdge { DmnElementRef = DiagramTestData.Reference("r") };
        var document = DiagramTestData.WithDiagram(imported, edge);
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramReconnectCommand(
            document.DiagramInterchange!.Diagrams[0].Handle, edge.Handle,
            changeParent ? imported.DrgElements[0].Handle : imported.DrgElements[2].Handle,
            changeParent ? imported.DrgElements[2].Handle : imported.DrgElements[1].Handle));

        Assert.Equal("DMN_DRD_UNSAFE_REPARENT", result.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void ApplyCycleRefusesWithoutHistory()
    {
        var first = new DmnDecision { Id = "first" };
        var second = new DmnDecision { Id = "second" };
        var third = new DmnDecision { Id = "third" };
        first = first with { Requirements = [Requirement("one", "third")] };
        second = second with { Requirements = [Requirement("two", "first")] };
        third = third with { Requirements = [Requirement("three", "second")] };
        var edge = new DmnEdge { DmnElementRef = DiagramTestData.Reference("three") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(first, second, third), edge);
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramReconnectCommand(
            document.DiagramInterchange!.Diagrams[0].Handle, edge.Handle, first.Handle, third.Handle));

        Assert.Equal("DMN_DRD_CYCLE", result.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void ApplyDuplicateRequirementRefuses()
    {
        var first = new DmnInputData { Id = "first" };
        var second = new DmnInputData { Id = "second" };
        var owner = new DmnDecision
        {
            Id = "owner",
            Requirements = [
                new DmnRequirement { Id = "one", SourceKind = DmnRequirementSourceKind.Input, Source = new DmnElementReference { Href = "#first" } },
                new DmnRequirement { Id = "two", SourceKind = DmnRequirementSourceKind.Input, Source = new DmnElementReference { Href = "#second" } }],
        };
        var edge = new DmnEdge { DmnElementRef = DiagramTestData.Reference("one") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(first, second, owner), edge);

        var result = new DmnDiagramReconnectCommand(document.DiagramInterchange!.Diagrams[0].Handle, edge.Handle, second.Handle, owner.Handle).Apply(document);

        Assert.Equal("DMN_DRD_DUPLICATE_RELATIONSHIP", result.ErrorCode);
        Assert.Null(result.Document);
    }

    [Fact]
    public void ApplyAssociationUpdatesExplicitEndpointsAcrossDiagramsAndKeepsDirection()
    {
        var first = new DmnDecision { Id = "first" };
        var second = new DmnDecision { Id = "second" };
        var note = new DmnTextAnnotation { Id = "note", Text = "note" };
        var association = new DmnAssociation
        {
            Id = "association",
            AssociationDirection = "Both",
            Source = new DmnElementReference { Href = "#first" },
            Target = new DmnElementReference { Href = "#no%74e" },
        };
        var edge = new DmnEdge { Id = "edge", DmnElementRef = DiagramTestData.Reference("association"), SourceElement = DiagramTestData.Reference("first_shape") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(first, second) with { Artifacts = [note, association] },
            new DmnShape { Id = "first_shape", DmnElementRef = DiagramTestData.Reference("first") },
            new DmnShape { Id = "second_shape", DmnElementRef = DiagramTestData.Reference("second") }, edge);
        var otherDiagram = new Model.Di.DmnDiagram
        {
            Elements = [
                new DmnShape { Id = "other_second", DmnElementRef = DiagramTestData.Reference("second") },
                new DmnEdge { DmnElementRef = DiagramTestData.Reference("association"), SourceElement = DiagramTestData.Reference("first_shape") }],
        };
        document = document with { DiagramInterchange = document.DiagramInterchange! with { Diagrams = document.DiagramInterchange.Diagrams.Add(otherDiagram) } };

        var result = new DmnDiagramReconnectCommand(document.DiagramInterchange.Diagrams[0].Handle, edge.Handle, second.Handle, note.Handle).Apply(document);

        Assert.True(result.IsSuccess, result.Message);
        var updated = result.Document!.Artifacts.OfType<DmnAssociation>().Single();
        Assert.Equal("Both", updated.AssociationDirection);
        Assert.Equal(association.Source!.Handle, updated.Source!.Handle);
        Assert.Equal(association.Target!.Handle, updated.Target!.Handle);
        Assert.Equal("#second", updated.Source.Href);
        Assert.Same(association.Target, updated.Target);
        Assert.Equal("#no%74e", updated.Target.Href);
        Assert.Equal("second_shape", result.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnEdge>().Single().SourceElement!.LocalName);
        Assert.Equal("other_second", result.Document.DiagramInterchange.Diagrams[1].Elements.OfType<DmnEdge>().Single().SourceElement!.LocalName);
    }

    [Fact]
    public void ApplyMissingReplacementDepictionInAnotherDiagramRefusesAtomically()
    {
        var first = new DmnDecision { Id = "first" };
        var second = new DmnTextAnnotation { Id = "second" };
        var note = new DmnTextAnnotation { Id = "note" };
        var relationship = new DmnAssociation { Id = "r", Source = new DmnElementReference { Href = "#first" }, Target = new DmnElementReference { Href = "#note" } };
        var edge = new DmnEdge { DmnElementRef = DiagramTestData.Reference("r"), SourceElement = DiagramTestData.Reference("first_shape") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(first) with { Artifacts = [second, note, relationship] },
            new DmnShape { Id = "first_shape", DmnElementRef = DiagramTestData.Reference("first") }, edge);
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramReconnectCommand(document.DiagramInterchange!.Diagrams[0].Handle, edge.Handle, second.Handle, first.Handle));

        Assert.Equal("DMN_DRD_EDGE_ENDPOINT", result.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void ApplyEndpointIdDuplicatedInVendorXmlRefuses()
    {
        var imported = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:v" name="D" namespace="urn:diagram-tests">
              <extensionElements><v:item id="second"/></extensionElements>
              <inputData id="first"/><inputData id="second"/>
              <decision id="owner"><informationRequirement id="r"><requiredInput href="#first"/></informationRequirement></decision>
            </definitions>
            """).Document;
        var edge = new DmnEdge { DmnElementRef = DiagramTestData.Reference("r") };
        var document = DiagramTestData.WithDiagram(imported, edge);

        var result = new DmnDiagramReconnectCommand(document.DiagramInterchange!.Diagrams[0].Handle, edge.Handle, imported.DrgElements[1].Handle, imported.DrgElements[2].Handle).Apply(document);

        Assert.Equal("DMN_DRD_AMBIGUOUS_ID", result.ErrorCode);
    }

    [Fact]
    public void ApplyEndpointPairNotAllowedBySharedRulesRefuses()
    {
        var first = new DmnDecision { Id = "first" };
        var second = new DmnDecision { Id = "second", Requirements = [Requirement("r", "first")] };
        var input = new DmnInputData { Id = "input" };
        var edge = new DmnEdge { DmnElementRef = DiagramTestData.Reference("r") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(first, second, input), edge);

        var result = new DmnDiagramReconnectCommand(document.DiagramInterchange!.Diagrams[0].Handle, edge.Handle, first.Handle, input.Handle).Apply(document);

        Assert.Equal("DMN-DRD-ENDPOINT", result.ErrorCode);
        Assert.Null(result.Document);
    }

    [Fact]
    public void ApplyIdenticalEndpointsReturnsNoChangeWithoutHistory()
    {
        var first = new DmnDecision { Id = "first" };
        var second = new DmnDecision { Id = "second", Requirements = [Requirement("r", "first")] };
        var edge = new DmnEdge { DmnElementRef = DiagramTestData.Reference("r") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(first, second), edge);
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramReconnectCommand(document.DiagramInterchange!.Diagrams[0].Handle, edge.Handle, first.Handle, second.Handle));

        Assert.True(result.IsSuccess, result.Message);
        Assert.False(result.IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    private static DmnRequirement Requirement(string id, string source) => new()
    {
        Id = id,
        SourceKind = DmnRequirementSourceKind.Decision,
        Source = new DmnElementReference { Href = $"#{source}" },
    };
}
