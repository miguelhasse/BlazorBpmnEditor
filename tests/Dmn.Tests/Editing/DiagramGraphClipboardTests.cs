using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DiagramGraphClipboardTests
{
    [Fact]
    public void CaptureAndPasteImportedTableRemapsNestedIdsReferencesAndGeometryInOneUndo()
    {
        var imported = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:diagram-tests">
              <inputData id="input" name="Age"><variable id="input_variable" name="Age" typeRef="number"/></inputData>
              <decision id="decision" name="Eligibility">
                <informationRequirement id="requirement"><requiredInput href="#input"/></informationRequirement>
                <decisionTable id="table" hitPolicy="FIRST">
                  <input id="column"><inputExpression id="expression" typeRef="number"><text>Age</text></inputExpression></input>
                  <output id="output" name="Eligible" typeRef="boolean"/>
                  <annotation name="Reason"/>
                  <rule id="rule"><inputEntry id="test"><text>&gt;= 18</text></inputEntry>
                    <outputEntry id="value"><text>true</text></outputEntry><annotationEntry><text>Adult</text></annotationEntry></rule>
                </decisionTable>
              </decision>
            </definitions>
            """).Document;
        var inputShape = new DmnShape { Id = "input_shape", DmnElementRef = DiagramTestData.Reference("input"), Bounds = new DmnBounds { X = 1.5, Y = -2, Width = 100, Height = 50 } };
        var decisionShape = new DmnShape
        {
            Id = "decision_shape",
            DmnElementRef = DiagramTestData.Reference("decision"),
            Label = new DmnDiagramLabel { Id = "label", Text = "Eligibility", Bounds = new DmnBounds { X = 10, Width = 80 } },
        };
        var edge = new DmnEdge
        {
            Id = "edge",
            DmnElementRef = DiagramTestData.Reference("requirement"),
            SourceElement = DiagramTestData.Reference("input_shape"),
            TargetElement = DiagramTestData.Reference("decision_shape"),
            Waypoints = [new DmnPoint { X = 2.5, Y = -4 }, new DmnPoint { X = 40, Y = 6 }],
        };
        var document = DiagramTestData.WithDiagram(imported, inputShape, decisionShape, edge);
        using var session = new DmnEditorSession(document, "source");
        document = session.Document;
        inputShape = document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().First();
        edge = document.DiagramInterchange.Diagrams[0].Elements.OfType<DmnEdge>().Single();
        var originalXml = DiagramTestData.Export(document);
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var capture = DmnGraphClipboard.Capture(document, diagram.Handle, document.DrgElements.Select(static item => item.Handle));
        Assert.True(capture.IsSuccess, capture.Message);
        var result = session.Execute(new DmnDiagramPasteCommand(capture.Clipboard!, diagram.Handle, 15, -20));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(4, session.Document.DrgElements.Length);
        var pastedInput = Assert.IsType<DmnInputData>(session.Document.DrgElements[2]);
        var pastedDecision = Assert.IsType<DmnDecision>(session.Document.DrgElements[3]);
        Assert.NotEqual(imported.DrgElements[0].Handle, pastedInput.Handle);
        Assert.NotEqual("input", pastedInput.Id);
        Assert.NotEqual("input_variable", pastedInput.Variable!.Id);
        Assert.Equal($"#{pastedInput.Id}", Assert.Single(pastedDecision.Requirements).Source!.Href);
        var table = Assert.IsType<DmnDecisionTable>(pastedDecision.Logic);
        Assert.NotEqual("table", table.Id);
        Assert.NotEqual("rule", Assert.Single(table.Rules).Id);
        Assert.NotEqual("test", table.Rules[0].InputEntries[0].Id);
        Assert.Equal(">= 18", table.Rules[0].InputEntries[0].Text);
        Assert.Equal("true", table.Rules[0].OutputEntries[0].Text);
        Assert.Equal("Adult", table.Rules[0].AnnotationEntries[0].Text);
        Assert.Equal("FIRST", table.HitPolicy);
        var depictions = session.Document.DiagramInterchange!.Diagrams[0].Elements;
        var pastedInputShape = Assert.IsType<DmnShape>(depictions[3]);
        var pastedDecisionShape = Assert.IsType<DmnShape>(depictions[4]);
        var pastedEdge = Assert.IsType<DmnEdge>(depictions[5]);
        Assert.Equal(pastedInput.Id, pastedInputShape.DmnElementRef!.LocalName);
        Assert.Equal(pastedInputShape.Id, pastedEdge.SourceElement!.LocalName);
        Assert.Equal(pastedDecisionShape.Id, pastedEdge.TargetElement!.LocalName);
        Assert.Equal(pastedDecision.Requirements[0].Id, pastedEdge.DmnElementRef!.LocalName);
        Assert.Equal(16.5, pastedInputShape.Bounds!.X);
        Assert.Equal(-22, pastedInputShape.Bounds.Y);
        Assert.Equal(160, pastedInputShape.Bounds.Width);
        Assert.Equal(edge.Waypoints[0].X + 15, pastedEdge.Waypoints[0].X);
        Assert.Equal(edge.Waypoints[0].Y - 20, pastedEdge.Waypoints[0].Y);
        Assert.Equal(25, pastedDecisionShape.Label!.Bounds!.X);
        Assert.Null(pastedDecisionShape.Label.Bounds.Y);
        Assert.Same(inputShape, depictions[0]);
        Assert.Same(edge, depictions[2]);
        Assert.Equal(originalXml, DiagramTestData.Export(document));
        var ids = XDocument.Parse(DiagramTestData.Export(session.Document)).Descendants().Attributes("id").Select(static item => item.Value).ToArray();
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
        Assert.True(session.Redo().IsChanged);
        Assert.Equal(pastedDecision.Handle, session.Document.DrgElements[3].Handle);
    }

    [Theory]
    [InlineData("<decision id=\"d\" xmlns:v=\"urn:v\" v:tag=\"keep\"/>")]
    [InlineData("<decision id=\"d\"><extensionElements xmlns:v=\"urn:v\"><v:data/></extensionElements></decision>")]
    [InlineData("<decision id=\"d\"><!-- keep --><literalExpression><text>1</text></literalExpression></decision>")]
    [InlineData("<decision id=\"d\"><context id=\"logic\"/></decision>")]
    [InlineData("<businessKnowledgeModel id=\"d\"><encapsulatedLogic/></businessKnowledgeModel>")]
    [InlineData("<decision id=\"d\"><literalExpression><importedValues/></literalExpression></decision>")]
    [InlineData("<inputData id=\"d\"><variable name=\"V\" typeRef=\"CustomType\"/></inputData>")]
    public void CaptureUnsupportedContentExplicitlyRefusesWithoutPartialSnapshot(string node)
    {
        var imported = DmnXmlReader.Read($"""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:diagram-tests">{node}</definitions>
            """).Document;
        var document = DiagramTestData.WithDiagram(imported);

        var capture = DmnGraphClipboard.Capture(document, document.DiagramInterchange!.Diagrams[0].Handle, [document.DrgElements[0].Handle]);

        Assert.False(capture.IsSuccess);
        Assert.Null(capture.Clipboard);
        Assert.Equal("DMN_DRD_CLIPBOARD_UNSUPPORTED", capture.ErrorCode);
        Assert.NotNull(capture.Message);
    }

    [Fact]
    public void CaptureOpenRequirementSelectionRefusesInsteadOfDroppingRelationship()
    {
        var document = ClosedGraph();
        var decision = document.DrgElements.OfType<DmnDecision>().Single();

        var capture = DmnGraphClipboard.Capture(document, document.DiagramInterchange!.Diagrams[0].Handle, [decision.Handle]);

        Assert.Equal("DMN_DRD_CLIPBOARD_EXTERNAL_REFERENCE", capture.ErrorCode);
        Assert.Null(capture.Clipboard);
        Assert.Single(decision.Requirements);
    }

    [Fact]
    public void CaptureSelectionWithDuplicateIdInVendorXmlRefuses()
    {
        var imported = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:v" name="D" namespace="urn:diagram-tests">
              <extensionElements><v:item id="input"/></extensionElements><inputData id="input"/>
            </definitions>
            """).Document;
        var document = DiagramTestData.WithDiagram(imported);

        var capture = DmnGraphClipboard.Capture(document, document.DiagramInterchange!.Diagrams[0].Handle, [document.DrgElements[0].Handle]);

        Assert.Equal("DMN_DRD_AMBIGUOUS_ID", capture.ErrorCode);
    }

    [Fact]
    public void CaptureUnknownDiagramContentRefuses()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:tns="urn:diagram-tests"
              xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/" xmlns:v="urn:v" name="D" namespace="urn:diagram-tests">
              <inputData id="input"/>
              <dmndi:DMNDI><dmndi:DMNDiagram><dmndi:DMNShape id="shape" dmnElementRef="tns:input"><v:data/></dmndi:DMNShape></dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """).Document;

        var capture = DmnGraphClipboard.Capture(document, document.DiagramInterchange!.Diagrams[0].Handle, [document.DrgElements[0].Handle]);

        Assert.Equal("DMN_DRD_CLIPBOARD_UNSUPPORTED", capture.ErrorCode);
    }

    [Fact]
    public void PasteRepeatedSnapshotToAnotherDiagramUsesFreshIdsAndLeavesOriginalDiagramAlone()
    {
        var document = ClosedGraph();
        var sourceDiagram = document.DiagramInterchange!.Diagrams[0];
        var targetDiagram = new Model.Di.DmnDiagram();
        document = document with { DiagramInterchange = document.DiagramInterchange with { Diagrams = [sourceDiagram, targetDiagram] } };
        var capture = DmnGraphClipboard.Capture(document, sourceDiagram.Handle, document.DrgElements.Select(static item => item.Handle));
        Assert.True(capture.IsSuccess, capture.Message);
        using var session = new DmnEditorSession(document, "source");

        var first = session.Execute(new DmnDiagramPasteCommand(capture.Clipboard!, targetDiagram.Handle));
        var firstId = session.Document.DrgElements[2].Id;
        var second = session.Execute(new DmnDiagramPasteCommand(capture.Clipboard!, targetDiagram.Handle));

        Assert.True(first.IsSuccess, first.Message);
        Assert.True(second.IsSuccess, second.Message);
        Assert.Same(sourceDiagram, session.Document.DiagramInterchange!.Diagrams[0]);
        Assert.Equal(6, session.Document.DiagramInterchange.Diagrams[1].Elements.Length);
        Assert.NotEqual(firstId, session.Document.DrgElements[4].Id);
        Assert.Equal(6, session.Document.DrgElements.Length);
        Assert.Equal(2, document.DrgElements.Length);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.MaxValue)]
    public void PasteInvalidOrOverflowingOffsetsRefusesWithoutHistory(double offset)
    {
        var document = ClosedGraph();
        var originalDiagram = document.DiagramInterchange!.Diagrams[0];
        var shape = Assert.IsType<DmnShape>(originalDiagram.Elements[0]);
        var diagram = originalDiagram with { Elements = originalDiagram.Elements.SetItem(0, shape with { Bounds = new DmnBounds { X = double.MaxValue, Y = 0 } }) };
        document = document with { DiagramInterchange = document.DiagramInterchange with { Diagrams = [diagram] } };
        var capture = DmnGraphClipboard.Capture(document, diagram.Handle, document.DrgElements.Select(static item => item.Handle));
        Assert.True(capture.IsSuccess, capture.Message);
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramPasteCommand(capture.Clipboard!, diagram.Handle, offset, 0));

        Assert.Equal("DMN_DRD_INVALID_GEOMETRY", result.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void DuplicateClosedSelectionWithAssociationCopiesInternalAssociationAndUndoesAsOneEdit()
    {
        var document = ClosedGraph();
        var note = new DmnTextAnnotation { Id = "note", Text = "Note" };
        var association = new DmnAssociation
        {
            Id = "association",
            AssociationDirection = "Both",
            Source = new DmnElementReference { Href = "#input" },
            Target = new DmnElementReference { Href = "#note" },
        };
        document = document with { Artifacts = [note, association] };
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramDuplicateCommand(
            document.DiagramInterchange!.Diagrams[0].Handle, [.. document.DrgElements.Select(static item => item.Handle), note.Handle], 0, 0));

        Assert.True(result.IsSuccess, result.Message);
        var copy = session.Document.Artifacts.OfType<DmnAssociation>().Last();
        var noteCopy = session.Document.Artifacts.OfType<DmnTextAnnotation>().Last();
        Assert.NotEqual(association.Handle, copy.Handle);
        Assert.NotEqual(note.Handle, noteCopy.Handle);
        Assert.Equal("Both", copy.AssociationDirection);
        Assert.Equal($"#{session.Document.DrgElements[2].Id}", copy.Source!.Href);
        Assert.Equal($"#{noteCopy.Id}", copy.Target!.Href);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void DuplicatePartialServiceMembershipRefusesRatherThanInferringOrDroppingMembers()
    {
        var decision = new DmnDecision { Id = "decision" };
        var service = new DmnDecisionService { Id = "service", OutputDecisions = [new DmnElementReference { Href = "#decision" }] };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(decision, service));
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDiagramDuplicateCommand(document.DiagramInterchange!.Diagrams[0].Handle, [service.Handle]));

        Assert.Equal("DMN_DRD_CLIPBOARD_EXTERNAL_REFERENCE", result.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void DuplicateExplicitServiceMembershipRemapsMembersAndDividerWithoutAddingMembership()
    {
        var member = new DmnDecision { Id = "member" };
        var other = new DmnDecision { Id = "other" };
        var service = new DmnDecisionService { Id = "service", OutputDecisions = [new DmnElementReference { Href = "#member" }] };
        var shape = new DmnShape
        {
            Id = "shape",
            DmnElementRef = DiagramTestData.Reference("service"),
            IsCollapsed = false,
            DividerLine = new DmnDividerLine { Id = "divider", Waypoints = [new DmnPoint { X = 1, Y = 2 }] },
        };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(member, other, service), shape);

        var result = new DmnDiagramDuplicateCommand(document.DiagramInterchange!.Diagrams[0].Handle, [member.Handle, other.Handle, service.Handle], 10, 5).Apply(document);

        Assert.True(result.IsSuccess, result.Message);
        var copiedService = Assert.IsType<DmnDecisionService>(result.Document!.DrgElements[5]);
        Assert.Equal($"#{result.Document.DrgElements[3].Id}", Assert.Single(copiedService.OutputDecisions).Href);
        Assert.Empty(copiedService.EncapsulatedDecisions);
        Assert.Empty(copiedService.InputDecisions);
        Assert.Empty(copiedService.InputData);
        var copiedShape = Assert.IsType<DmnShape>(result.Document.DiagramInterchange!.Diagrams[0].Elements[1]);
        Assert.NotEqual(shape.DividerLine.Id, copiedShape.DividerLine!.Id);
        Assert.Equal(11, copiedShape.DividerLine.Waypoints[0].X);
        Assert.Equal(7, copiedShape.DividerLine.Waypoints[0].Y);
    }

    [Fact]
    public void PasteIncompatibleLanguageDefaultsRefusesWithoutHistory()
    {
        var source = ClosedGraph();
        var capture = DmnGraphClipboard.Capture(source, source.DiagramInterchange!.Diagrams[0].Handle, source.DrgElements.Select(static item => item.Handle));
        var target = source with { Definitions = source.Definitions with { ExpressionLanguage = "urn:other-language" } };
        using var session = new DmnEditorSession(target, "source");

        var result = session.Execute(new DmnDiagramPasteCommand(capture.Clipboard!, target.DiagramInterchange!.Diagrams[0].Handle));

        Assert.Equal("DMN_DRD_CLIPBOARD_CONTEXT", result.ErrorCode);
        Assert.Same(target, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void CaptureExplicitRequirementTogetherWithNodesCapturesRelationshipOnlyOnce()
    {
        var document = ClosedGraph();
        var requirement = document.DrgElements.OfType<DmnDecision>().Single().Requirements[0];
        var handles = document.DrgElements.Select(static item => item.Handle).Append(requirement.Handle);

        var result = new DmnDiagramDuplicateCommand(document.DiagramInterchange!.Diagrams[0].Handle, handles).Apply(document);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Single(result.Document!.DrgElements[3].Requirements);
        Assert.Equal(6, result.Document.DiagramInterchange!.Diagrams[0].Elements.Length);
    }

    [Fact]
    public void CaptureSourceNodeRemovedAfterCaptureSnapshotRetainsOriginalLogic()
    {
        var document = ClosedGraph();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var capture = DmnGraphClipboard.Capture(document, diagram.Handle, document.DrgElements.Select(static item => item.Handle));
        Assert.True(capture.IsSuccess, capture.Message);
        var empty = document with { DrgElements = [], DiagramInterchange = document.DiagramInterchange with { Diagrams = [diagram with { Elements = [] }] } };

        var result = new DmnDiagramPasteCommand(capture.Clipboard!, diagram.Handle).Apply(empty);

        Assert.True(result.IsSuccess, result.Message);
        var decision = Assert.IsType<DmnDecision>(result.Document!.DrgElements[1]);
        Assert.Equal("Input + 1", Assert.IsType<DmnLiteralExpression>(decision.Logic).Text);
        Assert.Single(decision.Requirements);
    }

    [Fact]
    public void CaptureRequirementWithWrongReferenceKindRefusesInsteadOfCloningInvalidSemantics()
    {
        var input = new DmnInputData { Id = "input" };
        var decision = new DmnDecision
        {
            Id = "decision",
            Requirements = [new DmnRequirement { SourceKind = DmnRequirementSourceKind.Decision, Source = new DmnElementReference { Href = "#input" } }],
        };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(input, decision));

        var capture = DmnGraphClipboard.Capture(document, document.DiagramInterchange!.Diagrams[0].Handle, [input.Handle, decision.Handle]);

        Assert.Equal("DMN_DRD_INVALID_RELATIONSHIP", capture.ErrorCode);
        Assert.Null(capture.Clipboard);
    }

    [Fact]
    public void CaptureEdgeEndpointMismatchedWithRelationshipRefuses()
    {
        var document = ClosedGraph();
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var edge = Assert.IsType<DmnEdge>(diagram.Elements[2]) with { SourceElement = DiagramTestData.Reference("decision_shape") };
        document = document with { DiagramInterchange = document.DiagramInterchange with { Diagrams = [diagram with { Elements = diagram.Elements.SetItem(2, edge) }] } };

        var capture = DmnGraphClipboard.Capture(document, diagram.Handle, document.DrgElements.Select(static item => item.Handle));

        Assert.Equal("DMN_DRD_EDGE_ENDPOINT", capture.ErrorCode);
        Assert.Null(capture.Clipboard);
    }

    private static DmnDocument ClosedGraph()
    {
        var input = new DmnInputData { Id = "input", Name = "Input" };
        var decision = new DmnDecision
        {
            Id = "decision",
            Name = "Decision",
            Requirements = [new DmnRequirement { Id = "requirement", SourceKind = DmnRequirementSourceKind.Input, Source = new DmnElementReference { Href = "#input" } }],
            Logic = new DmnLiteralExpression { Id = "logic", Text = "Input + 1" },
        };
        return DiagramTestData.WithDiagram(DiagramTestData.Empty(input, decision),
            new DmnShape { Id = "input_shape", DmnElementRef = DiagramTestData.Reference("input") },
            new DmnShape { Id = "decision_shape", DmnElementRef = DiagramTestData.Reference("decision") },
            new DmnEdge { Id = "edge", DmnElementRef = DiagramTestData.Reference("requirement"), SourceElement = DiagramTestData.Reference("input_shape") });
    }
}
