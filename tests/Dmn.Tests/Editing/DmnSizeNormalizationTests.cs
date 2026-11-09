using System.Text;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DmnSizeNormalizationTests
{
    [Fact]
    public void OpeningNormalizesEveryDiagramAndPreservesSourceAndResizableGeometry()
    {
        var document = DmnXmlReader.Read(Xml).Document;
        using var session = new DmnEditorSession(document, "source", isReadOnly: true);
        var originalShapes = document.DiagramInterchange!.Diagrams.SelectMany(item => item.Elements).OfType<DmnShape>().ToArray();
        var shapes = session.Document.DiagramInterchange!.Diagrams.SelectMany(item => item.Elements).OfType<DmnShape>().ToArray();

        Assert.Equal(6, session.LoadDiagnostics.Count(item => item.Code == "DMN_DRD_SIZE_NORMALIZED"));
        Assert.Same(document.Source, session.Document.Source);
        Assert.Equal(Xml, Encoding.UTF8.GetString(DmnXmlWriter.Write(document).Bytes!));
        foreach (var shape in shapes)
        {
            var original = originalShapes.Single(item => item.Handle == shape.Handle);
            Assert.Equal(original.Bounds!.X, shape.Bounds!.X);
            Assert.Equal(original.Bounds.Y, shape.Bounds.Y);
            Assert.Same(original.Label, shape.Label);
            if (shape.Id is "annotation" or "service")
            {
                Assert.Same(original, shape);
                continue;
            }

            Assert.Equal(160, shape.Bounds.Width);
            Assert.Equal(shape.DmnElementRef!.LocalName == "input" ? 50 : 60, shape.Bounds.Height);
        }

        var exported = DmnXmlWriter.Write(session.Document);
        Assert.True(exported.Success);
        var text = Encoding.UTF8.GetString(exported.Bytes!);
        Assert.Contains("v:keep=\"bounds\"", text, StringComparison.Ordinal);
        Assert.Contains("<v:extra value=\"preserved\"/>", text, StringComparison.Ordinal);
        Assert.Contains("x=\"510.000\" y=\"510\" width=\"91\" height=\"71\"", text, StringComparison.Ordinal);
        Assert.False(session.CanUndo);
        Assert.Equal(0, session.Revision);

        using var repeated = new DmnEditorSession(session.Document, "source");
        Assert.Same(session.Document, repeated.Document);
        Assert.DoesNotContain(repeated.LoadDiagnostics, item => item.Code == "DMN_DRD_SIZE_NORMALIZED");
        using var reloaded = new DmnEditorSession(DmnXmlReader.Read(exported.Bytes!).Document, "source");
        Assert.DoesNotContain(reloaded.LoadDiagnostics, item => item.Code == "DMN_DRD_SIZE_NORMALIZED");
    }

    [Fact]
    public void ExplicitDepictionEndpointsReanchorWithoutChangingIntermediatePointsOrLabels()
    {
        var document = DmnXmlReader.Read(Xml).Document;
        var original = document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnEdge>().Single();
        using var session = new DmnEditorSession(document, "source");
        var edge = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnEdge>().Single();

        Assert.Equal(160, edge.Waypoints[0].X);
        Assert.Equal(125, edge.Waypoints[0].Y);
        Assert.Equal(300, edge.Waypoints[^1].X);
        Assert.Equal(125, edge.Waypoints[^1].Y);
        Assert.Equal(original.Waypoints[0].Handle, edge.Waypoints[0].Handle);
        Assert.Same(original.Waypoints[1], edge.Waypoints[1]);
        Assert.Same(original.Label, edge.Label);
        Assert.Equal(original.SourceElement, edge.SourceElement);
    }

    [Fact]
    public void AmbiguousEndpointIsRetainedAndReportedInsteadOfChoosingFirstDepiction()
    {
        var document = DmnXmlReader.Read(Xml.Replace(" sourceElement=\"m:input_two\"", "", StringComparison.Ordinal)).Document;
        var original = document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnEdge>().Single();
        using var session = new DmnEditorSession(document, "source");
        var edge = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnEdge>().Single();

        Assert.Same(original.Waypoints[0], edge.Waypoints[0]);
        Assert.Contains(session.LoadDiagnostics, item => item.Code == "DMN_DRD_LOAD_AmbiguousEndpoint");
        Assert.Equal(300, edge.Waypoints[^1].X);
    }

    [Fact]
    public void InvalidMissingAndUnresolvedBoundsRemainUntouchedWithDiagnostics()
    {
        var xml = Xml.Replace("x=\"0\" y=\"0\" width=\"100\" height=\"40\"", "x=\"0\" y=\"0\" width=\"-1\" height=\"40\"", StringComparison.Ordinal)
            .Replace("dmnElementRef=\"m:authority\"", "dmnElementRef=\"m:missing\"", StringComparison.Ordinal)
            .Replace("<dc:Bounds x=\"400\" y=\"0\" width=\"100\" height=\"40\"/>", "", StringComparison.Ordinal);
        var document = DmnXmlReader.Read(xml).Document;
        using var session = new DmnEditorSession(document, "source");
        foreach (var id in new[] { "input_one", "knowledge", "bkm" })
        {
            var original = document.DiagramInterchange!.Diagrams.SelectMany(item => item.Elements).Single(item => item.Id == id);
            var actual = session.Document.DiagramInterchange!.Diagrams.SelectMany(item => item.Elements).Single(item => item.Handle == original.Handle);
            Assert.Same(original, actual);
        }

        Assert.Contains(session.LoadDiagnostics, item => item.Code == "DMN_DRD_LOAD_InvalidShapeBounds");
        Assert.Contains(session.LoadDiagnostics, item => item.Code == "DMN_DRD_LOAD_MissingShapeBounds");
        Assert.Contains(session.LoadDiagnostics, item => item.Code == "DMN_DRD_LOAD_UnresolvedReference");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResetNormalizesReadOnlySessionsAndSetsHistoryBaseline(bool guarded)
    {
        var document = DmnXmlReader.Read(Xml).Document;
        using var session = new DmnEditorSession(new DmnDocument
        {
            Definitions = new DmnDefinitions { Namespace = "urn:empty" },
        }, "empty", isReadOnly: true);
        if (guarded)
        {
            Assert.True(session.TryReset(session.CaptureGuard(), document, "replacement"));
        }
        else
        {
            session.Reset(document, "replacement");
        }

        Assert.Equal(6, session.LoadDiagnostics.Count(item => item.Code == "DMN_DRD_SIZE_NORMALIZED"));
        var baseline = session.Document;
        session.SetReadOnly(false);
        var decision = session.Document.DrgElements.OfType<DmnDecision>().Single();
        Assert.True(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Renamed")).IsChanged);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(baseline, session.Document);
        Assert.Equal(6, session.LoadDiagnostics.Count(item => item.Code == "DMN_DRD_SIZE_NORMALIZED"));
        session.Reset(baseline, "normalized");
        Assert.Empty(session.LoadDiagnostics.Where(item => item.Code == "DMN_DRD_SIZE_NORMALIZED"));
        Assert.False(session.CanUndo);
    }

    [Theory]
    [InlineData("businessKnowledgeModel", -80, -30, 10.91, 4.09, false)]
    [InlineData("knowledgeSource", 80, 200, 80, 52.8, false)]
    [InlineData("inputData", 200, 25, 160, 25, false)]
    [InlineData("inputData", 240, -25, 152.38, 2.38, true)]
    public void EndpointUsesNotationOutline(string kind, double towardX, double towardY,
        double expectedX, double expectedY, bool alternativeInput)
    {
        var xml = $$"""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:m="urn:outline"
                xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
                xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/" xmlns:di="http://www.omg.org/spec/DMN/20180521/DI/"
                namespace="urn:outline">
              <{{kind}} id="source"/><textAnnotation id="target"><text>Note</text></textAnnotation>
              <association id="link"><sourceRef href="#source"/><targetRef href="#target"/></association>
              <dmndi:DMNDI><dmndi:DMNDiagram useAlternativeInputDataShape="{{alternativeInput.ToString().ToLowerInvariant()}}">
                <dmndi:DMNShape id="s" dmnElementRef="m:source"><dc:Bounds x="0" y="0" width="100" height="40"/></dmndi:DMNShape>
                <dmndi:DMNShape id="t" dmnElementRef="m:target"><dc:Bounds x="300" y="300" width="100" height="40"/></dmndi:DMNShape>
                <dmndi:DMNEdge dmnElementRef="m:link"><di:waypoint x="0" y="0"/><di:waypoint x="{{towardX}}" y="{{towardY}}"/></dmndi:DMNEdge>
              </dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """;
        using var session = new DmnEditorSession(DmnXmlReader.Read(xml).Document, "outline");
        var point = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnEdge>().Single().Waypoints[0];
        Assert.Equal(expectedX, point.X);
        Assert.Equal(expectedY, point.Y);
    }

    private const string Xml = """
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:m="urn:sizing" xmlns:v="urn:vendor"
            xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
            xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/" xmlns:di="http://www.omg.org/spec/DMN/20180521/DI/"
            namespace="urn:sizing">
          <inputData id="input"/><businessKnowledgeModel id="business"/><knowledgeSource id="authority"/>
          <decision id="decision"><informationRequirement id="requirement"><requiredInput href="#input"/></informationRequirement></decision>
          <textAnnotation id="note"><text>Note</text></textAnnotation><decisionService id="container"/>
          <extensionElements><v:extra value="preserved"/></extensionElements>
          <dmndi:DMNDI>
            <dmndi:DMNDiagram id="first">
              <dmndi:DMNShape id="input_one" dmnElementRef="m:input"><dc:Bounds x="0" y="0" width="100" height="40" v:keep="bounds"/></dmndi:DMNShape>
              <dmndi:DMNShape id="input_two" dmnElementRef="m:input"><dc:Bounds x="0" y="100" width="100" height="40"/></dmndi:DMNShape>
              <dmndi:DMNShape id="decision_shape" dmnElementRef="m:decision"><dc:Bounds x="300" y="95" width="250" height="80"/><dmndi:DMNLabel><dc:Bounds x="301" y="96" width="90" height="20"/></dmndi:DMNLabel></dmndi:DMNShape>
              <dmndi:DMNEdge id="edge" dmnElementRef="m:requirement" sourceElement="m:input_two" targetElement="m:decision_shape"><di:waypoint x="100" y="125"/><di:waypoint x="250" y="125"/><di:waypoint x="300" y="125"/><dmndi:DMNLabel><dc:Bounds x="200" y="100" width="60" height="20"/></dmndi:DMNLabel></dmndi:DMNEdge>
            </dmndi:DMNDiagram>
            <dmndi:DMNDiagram id="second">
              <dmndi:DMNShape id="second_input" dmnElementRef="m:input"><dc:Bounds x="10" y="20" width="120" height="70"/></dmndi:DMNShape>
              <dmndi:DMNShape id="bkm" dmnElementRef="m:business"><dc:Bounds x="400" y="0" width="100" height="40"/></dmndi:DMNShape>
              <dmndi:DMNShape id="knowledge" dmnElementRef="m:authority"><dc:Bounds x="600" y="0" width="100" height="40"/></dmndi:DMNShape>
              <dmndi:DMNShape id="annotation" dmnElementRef="m:note"><dc:Bounds x="510.000" y="510" width="91" height="71"/></dmndi:DMNShape>
              <dmndi:DMNShape id="service" dmnElementRef="m:container"><dc:Bounds x="700" y="700" width="801" height="401"/></dmndi:DMNShape>
            </dmndi:DMNDiagram>
          </dmndi:DMNDI>
        </definitions>
        """;
}
