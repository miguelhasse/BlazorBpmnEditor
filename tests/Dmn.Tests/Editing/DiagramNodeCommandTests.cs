using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DiagramNodeCommandTests
{
    [Fact]
    public void CreateDiagramIsExplicitAndUndoableWithoutInventingIdsOrGeometry()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:diagram-tests"/>
            """).Document;
        using var session = new DmnEditorSession(document, "document");
        var diagram = new DmnDiagramModel { Name = "First" };

        var created = session.Execute(new DmnDiagramCreateCommand(diagram));

        Assert.True(created.IsSuccess, created.Message);
        var actual = Assert.Single(session.Document.DiagramInterchange!.Diagrams);
        Assert.Equal(diagram.Handle, actual.Handle);
        Assert.Null(actual.Id);
        Assert.Empty(actual.Elements);
        Assert.DoesNotContain("DMNShape", DiagramTestData.Export(session.Document), StringComparison.Ordinal);
        Assert.True(session.Undo().IsChanged);
        Assert.Null(session.Document.DiagramInterchange);
        Assert.True(session.Redo().IsChanged);
        Assert.Equal(diagram.Handle, Assert.Single(session.Document.DiagramInterchange!.Diagrams).Handle);
    }

    [Theory]
    [InlineData("decision")]
    [InlineData("input")]
    [InlineData("bkm")]
    [InlineData("source")]
    [InlineData("service")]
    [InlineData("annotation")]
    public void CreateEachStandardNodeAndOptionalShapeIsOneUndoStep(string kind)
    {
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty());
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        var element = CreateElement(kind);
        var shape = new DmnShape();
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramCreateNodeCommand(element, diagram.Handle, shape));

        Assert.True(result.IsSuccess, result.Message);
        var updated = Assert.Single(session.Document.DiagramInterchange!.Diagrams);
        var depiction = Assert.IsType<DmnShape>(Assert.Single(updated.Elements));
        Assert.Equal(shape.Handle, depiction.Handle);
        Assert.NotEqual(element.Handle, depiction.Handle);
        Assert.Equal(element.Id, depiction.DmnElementRef!.LocalName);
        Assert.Equal(DiagramTestData.ModelNamespace, depiction.DmnElementRef.NamespaceUri);
        Assert.Null(depiction.Id);
        Assert.Null(depiction.Bounds);
        Assert.True(session.Undo().IsChanged);
        Assert.Empty(session.Document.DrgElements);
        Assert.Empty(session.Document.Artifacts);
        Assert.Empty(Assert.Single(session.Document.DiagramInterchange!.Diagrams).Elements);
        Assert.True(session.Redo().IsChanged);
        Assert.Equal(shape.Handle, Assert.Single(Assert.Single(session.Document.DiagramInterchange!.Diagrams).Elements).Handle);
    }

    [Fact]
    public void CreateNodeWithoutXmlIdDoesNotInventOneAndCannotDepictUntilIdentified()
    {
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty());
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        var node = new DmnDecision { Name = "Unplaced" };
        using var session = new DmnEditorSession(document, "document");

        Assert.True(session.Execute(new DmnDiagramCreateNodeCommand(node)).IsSuccess);
        var result = session.Execute(new DmnDiagramCreateDepictionCommand(diagram.Handle, node.Handle, new DmnShape()));

        Assert.Equal("DMN_DRD_ID_REQUIRED", result.ErrorCode);
        Assert.Null(Assert.Single(session.Document.DrgElements).Id);
        Assert.Empty(Assert.Single(session.Document.DiagramInterchange!.Diagrams).Elements);
    }

    [Fact]
    public void CreateShapeWithoutSemanticIdOrWithDuplicateIdRefuses()
    {
        var existing = new DmnDecision { Id = "taken" };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(existing));
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        using var session = new DmnEditorSession(document, "document");

        var withoutId = session.Execute(new DmnDiagramCreateNodeCommand(new DmnInputData(), diagram.Handle, new DmnShape()));
        var duplicate = session.Execute(new DmnDiagramCreateNodeCommand(new DmnInputData { Id = "taken" }));

        Assert.Equal("DMN_DRD_ID_REQUIRED", withoutId.ErrorCode);
        Assert.Equal("DMN_DRD_DUPLICATE_ID", duplicate.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Theory]
    [InlineData("decision")]
    [InlineData("input")]
    [InlineData("bkm")]
    [InlineData("source")]
    [InlineData("service")]
    [InlineData("annotation")]
    public void RenameEveryNodeKindPreservesIdentityAndUndo(string kind)
    {
        var element = CreateElement(kind);
        var document = element is DmnDrgElement drg
            ? DiagramTestData.Empty(drg)
            : DiagramTestData.Empty() with { Artifacts = [(DmnArtifact)element] };
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramRenameElementCommand(element.Handle, "changed"));

        Assert.True(result.IsSuccess, result.Message);
        var changed = session.Document.DrgElements.Cast<DmnElement>().Concat(session.Document.Artifacts).Single();
        Assert.Equal(element.Handle, changed.Handle);
        Assert.Equal("changed", changed switch
        {
            DmnNamedElement named => named.Name,
            DmnTextAnnotation annotation => annotation.Text,
            _ => null,
        });
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void ChangeBusinessKnowledgeMetadataPreservesOpaqueFunction()
    {
        var document = DiagramTestData.Fixture("drd-multiple-diagrams.dmn");
        using var session = new DmnEditorSession(document, "document");
        document = session.Document;
        var knowledge = document.DrgElements.OfType<DmnBusinessKnowledgeModel>().Single(item => item.Id == "bkm_policy");
        var function = knowledge.EncapsulatedLogic!.SourceXml;
        var result = session.Execute(new DmnDiagramSetElementPropertyCommand(
            knowledge.Handle, DiagramElementProperty.VariableName, "updatedPolicy"));

        Assert.True(result.IsSuccess, result.Message);
        var updated = session.Document.DrgElements.OfType<DmnBusinessKnowledgeModel>().Single(item => item.Handle == knowledge.Handle);
        Assert.Equal("updatedPolicy", updated.Variable!.Name);
        Assert.Equal(function, updated.EncapsulatedLogic!.SourceXml);
        Assert.Contains(function, DiagramTestData.Export(session.Document), StringComparison.Ordinal);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void MetadataCreatesVariableOnlyWhenExplicitlySetAndRejectsUnsupportedKinds()
    {
        var service = new DmnDecisionService { Id = "service" };
        var annotation = new DmnTextAnnotation { Id = "annotation" };
        var document = DiagramTestData.Empty(service) with { Artifacts = [annotation] };
        using var session = new DmnEditorSession(document, "document");

        Assert.False(session.Execute(new DmnDiagramSetElementPropertyCommand(
            service.Handle, DiagramElementProperty.VariableName, null)).IsChanged);
        Assert.True(session.Execute(new DmnDiagramSetElementPropertyCommand(
            service.Handle, DiagramElementProperty.VariableType, "string")).IsSuccess);
        var updated = Assert.IsType<DmnDecisionService>(Assert.Single(session.Document.DrgElements));
        Assert.Null(updated.Variable!.Id);
        Assert.Equal("string", updated.Variable.TypeRef);
        var invalid = session.Execute(new DmnDiagramSetElementPropertyCommand(
            annotation.Handle, DiagramElementProperty.VariableName, "not-applicable"));
        Assert.Equal("DMN_DRD_PROPERTY_KIND", invalid.ErrorCode);
    }

    [Fact]
    public void DeleteUnreferencedNodeRemovesItsDepictionsAcrossDiagramsAndUndoRestoresAll()
    {
        var node = new DmnDecision { Id = "decision" };
        var firstShape = new DmnShape { Id = "shapeOne", DmnElementRef = DiagramTestData.Reference("decision") };
        var secondShape = new DmnShape { Id = "shapeTwo", DmnElementRef = DiagramTestData.Reference("decision") };
        var document = DiagramTestData.Empty(node) with
        {
            DiagramInterchange = new DmnDiagramInterchange
            {
                Diagrams = [new DmnDiagramModel { Elements = [firstShape] }, new DmnDiagramModel { Elements = [secondShape] }],
            },
        };
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramDeleteElementCommand(node.Handle));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Empty(session.Document.DrgElements);
        Assert.All(session.Document.DiagramInterchange!.Diagrams, diagram => Assert.Empty(diagram.Elements));
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.True(session.Redo().IsChanged);
        Assert.Empty(session.Document.DrgElements);
    }

    [Fact]
    public void DeleteReferencedNodeRemovesDependentRequirementAsOneUndo()
    {
        var source = new DmnDecision { Id = "source" };
        var target = new DmnDecision
        {
            Id = "target",
            Requirements = [new DmnRequirement { Source = new DmnElementReference { Href = "#source" } }],
        };
        var document = DiagramTestData.Empty(source, target);
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramDeleteElementCommand(source.Handle));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Empty(Assert.Single(session.Document.DrgElements).Requirements);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void DeleteNodeReferencedByVendorContentRefusesIncludingEncodedHref()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <extensionElements><v:reference target="#%64"/></extensionElements>
              <decision id="d" name="D"/>
            </definitions>
            """).Document;
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramDeleteElementCommand(Assert.Single(document.DrgElements).Handle));

        Assert.Equal("DMN_DRD_REFERENCED", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void DeleteNodeWithNestedVendorDataOrUnsupportedLogicRefuses()
    {
        var vendor = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <decision id="d" v:important="keep"/>
            </definitions>
            """).Document;
        var opaque = DiagramTestData.Fixture("drd-multiple-diagrams.dmn");
        using var vendorSession = new DmnEditorSession(vendor, "vendor");
        using var opaqueSession = new DmnEditorSession(opaque, "opaque");
        opaque = opaqueSession.Document;
        var knowledge = opaque.DrgElements.OfType<DmnBusinessKnowledgeModel>().Single(item => item.Id == "bkm_base");

        var vendorResult = vendorSession.Execute(new DmnDiagramDeleteElementCommand(Assert.Single(vendor.DrgElements).Handle));
        var opaqueResult = opaqueSession.Execute(new DmnDiagramDeleteElementCommand(knowledge.Handle));

        Assert.False(vendorResult.IsSuccess);
        Assert.Contains(vendorResult.Diagnostics, static item => item.Code == "DMN_EXPORT_UNSAFE");
        Assert.False(opaqueResult.IsSuccess);
        Assert.Same(vendor, vendorSession.Document);
        Assert.Same(opaque, opaqueSession.Document);
    }

    [Fact]
    public void ReadOnlyAndStaleGuardsRefuseWithoutChangingHistory()
    {
        var document = DiagramTestData.Empty();
        using var session = new DmnEditorSession(document, "document");
        var guard = session.CaptureGuard();
        session.SetReadOnly(true);

        var stale = session.Execute(new DmnDiagramCreateNodeCommand(new DmnDecision { Id = "d" }), guard);
        var readOnly = session.Execute(new DmnDiagramCreateNodeCommand(new DmnDecision { Id = "d" }));

        Assert.Equal("DMN_STALE_STATE", stale.ErrorCode);
        Assert.Equal("DMN_READ_ONLY", readOnly.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    private static DmnElement CreateElement(string kind) => kind switch
    {
        "decision" => new DmnDecision { Id = "decision", Name = "before" },
        "input" => new DmnInputData { Id = "input", Name = "before" },
        "bkm" => new DmnBusinessKnowledgeModel { Id = "bkm", Name = "before" },
        "source" => new DmnKnowledgeSource { Id = "source", Name = "before" },
        "service" => new DmnDecisionService { Id = "service", Name = "before" },
        "annotation" => new DmnTextAnnotation { Id = "annotation", Text = "before" },
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
