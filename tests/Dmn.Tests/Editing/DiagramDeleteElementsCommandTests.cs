using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DiagramDeleteElementsCommandTests
{
    [Fact]
    public void ApplyExplicitNodesRelationshipsAndDepictionsDeletesAsOneUndo()
    {
        var input = new DmnInputData { Id = "input" };
        var requirement = new DmnRequirement { Id = "r", SourceKind = DmnRequirementSourceKind.Input, Source = new DmnElementReference { Href = "#input" } };
        var decision = new DmnDecision { Id = "decision", Requirements = [requirement] };
        var note = new DmnTextAnnotation { Id = "note" };
        var association = new DmnAssociation { Id = "a", Source = new DmnElementReference { Href = "#input" }, Target = new DmnElementReference { Href = "#note" } };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(input, decision) with { Artifacts = [note, association] },
            new DmnShape { Id = "input_shape", DmnElementRef = DiagramTestData.Reference("input") },
            new DmnEdge { DmnElementRef = DiagramTestData.Reference("r"), SourceElement = DiagramTestData.Reference("input_shape") },
            new DmnEdge { DmnElementRef = DiagramTestData.Reference("a"), SourceElement = DiagramTestData.Reference("input_shape") },
            new DmnShape { DmnElementRef = DiagramTestData.Reference("decision") });
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramDeleteElementsCommand([input.Handle, note.Handle, requirement.Handle, association.Handle]));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(decision.Handle, Assert.Single(session.Document.DrgElements).Handle);
        Assert.Empty(session.Document.DrgElements[0].Requirements);
        Assert.Empty(session.Document.Artifacts);
        Assert.IsType<DmnShape>(Assert.Single(session.Document.DiagramInterchange!.Diagrams[0].Elements));
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void ApplyUnselectedIncomingRequirementIsRemovedWithItsDepictionAsOneUndo()
    {
        var input = new DmnInputData { Id = "input" };
        var other = new DmnInputData { Id = "other" };
        var requirement = new DmnRequirement { Id = "r", SourceKind = DmnRequirementSourceKind.Input, Source = new DmnElementReference { Href = "#input" } };
        var kept = new DmnRequirement { Id = "k", SourceKind = DmnRequirementSourceKind.Input, Source = new DmnElementReference { Href = "#kept" } };
        var keptInput = new DmnInputData { Id = "kept" };
        var decision = new DmnDecision { Id = "decision", Requirements = [requirement, kept] };
        var keptEdge = new DmnEdge { DmnElementRef = DiagramTestData.Reference("k") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(input, other, keptInput, decision),
            new DmnShape { DmnElementRef = DiagramTestData.Reference("input") },
            new DmnEdge { DmnElementRef = DiagramTestData.Reference("r") },
            keptEdge);
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramDeleteElementsCommand([input.Handle, other.Handle]));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Same(kept, Assert.Single(session.Document.DrgElements.Single(item => item.Id == "decision").Requirements));
        Assert.Same(keptEdge, Assert.Single(session.Document.DiagramInterchange!.Diagrams[0].Elements));
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void ApplyUnselectedExternalAssociationIsRemovedWithEitherEndpoint()
    {
        var decision = new DmnDecision { Id = "decision" };
        var note = new DmnTextAnnotation { Id = "note" };
        var association = new DmnAssociation { Id = "a", Source = new DmnElementReference { Href = "#decision" }, Target = new DmnElementReference { Href = "#note" } };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(decision) with { Artifacts = [note, association] },
            new DmnShape { DmnElementRef = DiagramTestData.Reference("decision") },
            new DmnEdge { DmnElementRef = DiagramTestData.Reference("a") });

        var withoutDecision = new DmnDiagramDeleteElementsCommand([decision.Handle]).Apply(document);
        var withoutNote = new DmnDiagramDeleteElementCommand(note.Handle).Apply(document);

        Assert.True(withoutDecision.IsSuccess, withoutDecision.Message);
        Assert.Same(note, Assert.Single(withoutDecision.Document!.Artifacts));
        Assert.Empty(withoutDecision.Document.DiagramInterchange!.Diagrams[0].Elements);
        Assert.True(withoutNote.IsSuccess, withoutNote.Message);
        Assert.Empty(withoutNote.Document!.Artifacts);
        Assert.IsType<DmnShape>(Assert.Single(withoutNote.Document.DiagramInterchange!.Diagrams[0].Elements));
    }

    [Fact]
    public void ApplySelectedOwnerDeletesOwnedRequirementsAndTheirDepictions()
    {
        var input = new DmnInputData { Id = "input" };
        var requirement = new DmnRequirement { Id = "r", SourceKind = DmnRequirementSourceKind.Input, Source = new DmnElementReference { Href = "#input" } };
        var decision = new DmnDecision { Id = "decision", Requirements = [requirement] };
        var inputShape = new DmnShape { DmnElementRef = DiagramTestData.Reference("input") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(input, decision), inputShape,
            new DmnShape { DmnElementRef = DiagramTestData.Reference("decision") },
            new DmnEdge { DmnElementRef = DiagramTestData.Reference("r") });
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramDeleteElementsCommand([decision.Handle]));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(input.Handle, Assert.Single(session.Document.DrgElements).Handle);
        Assert.Same(inputShape, Assert.Single(session.Document.DiagramInterchange!.Diagrams[0].Elements));
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void ApplyPreservedIncomingReferenceRefusesEntireGroup()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:v" name="D" namespace="urn:d">
              <extensionElements><v:reference value="#first"/></extensionElements>
              <inputData id="first"/><inputData id="second"/>
            </definitions>
            """).Document;
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramDeleteElementsCommand(document.DrgElements.Select(static item => item.Handle)));

        Assert.Equal("DMN_DRD_REFERENCED", result.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void ApplyServiceMemberRemovesMembershipReferences()
    {
        var member = new DmnDecision { Id = "member" };
        var input = new DmnInputData { Id = "input" };
        var service = new DmnDecisionService
        {
            Id = "service",
            OutputDecisions = [new DmnElementReference { Href = "#member" }],
            InputData = [new DmnElementReference { Href = "#input" }],
        };
        var document = DiagramTestData.Empty(member, input, service);

        var result = new DmnDiagramDeleteElementCommand(member.Handle).Apply(document);

        Assert.True(result.IsSuccess, result.Message);
        var updated = Assert.IsType<DmnDecisionService>(result.Document!.DrgElements.Single(item => item.Id == "service"));
        Assert.Empty(updated.OutputDecisions);
        Assert.Equal("#input", Assert.Single(updated.InputData).Href);
    }

    [Fact]
    public void ApplyExplicitServiceAndMemberGroupCanDeleteTogether()
    {
        var member = new DmnDecision { Id = "member" };
        var service = new DmnDecisionService { Id = "service", OutputDecisions = [new DmnElementReference { Href = "#member" }] };
        var document = DiagramTestData.Empty(member, service);

        var result = new DmnDiagramDeleteElementsCommand([member.Handle, service.Handle]).Apply(document);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Empty(result.Document!.DrgElements);
    }

    [Fact]
    public void ApplyUnknownHandleInGroupRefusesWithoutDeletingKnownNode()
    {
        var input = new DmnInputData { Id = "input" };
        var document = DiagramTestData.Empty(input);
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramDeleteElementsCommand([input.Handle, DmnElementHandle.Create()]));

        Assert.Equal("DMN_DRD_NOT_FOUND", result.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }
}
