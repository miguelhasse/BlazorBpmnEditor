using System.Text;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Serialization;

public sealed class DmnXmlFidelityTests
{
    private const string Source = """
        <?xml version="1.0" encoding="UTF-8"?>
        <?work preserve?>
        <dmn:definitions xmlns:dmn="https://www.omg.org/spec/DMN/20240513/MODEL/"
                         xmlns:v="urn:vendor" id="defs" name="Example" namespace="urn:example">
          <!-- document comment -->
          <dmn:extensionElements><v:payload keep="&#x41;">A &amp; B</v:payload></dmn:extensionElements>
          <dmn:itemDefinition id="type1" name="Item"><dmn:typeRef>string</dmn:typeRef></dmn:itemDefinition>
          <dmn:decision id="d1" name="Before" v:flag="keep">
            <dmn:variable id="v1" name="value" typeRef="string"/>
            <dmn:literalExpression id="e1"><dmn:text>one &amp; two</dmn:text></dmn:literalExpression>
          </dmn:decision>
          <dmn:decision name="Opaque">
            <dmn:context id="c1"><dmn:contextEntry><dmn:literalExpression><dmn:text>42</dmn:text></dmn:literalExpression></dmn:contextEntry></dmn:context>
          </dmn:decision>
        </dmn:definitions>
        """;

    [Fact]
    public void WriteUnchangedUtf8DocumentReturnsExactOriginalBytes()
    {
        var text = Source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray();
        var imported = DmnXmlReader.Read(bytes.AsMemory());

        var result = DmnXmlWriter.Write(imported.Document);

        Assert.True(result.Success);
        Assert.Equal(bytes, result.Bytes);
        Assert.Equal(bytes, imported.Document.Source!.GetOriginalBytes());
        var opaque = Assert.IsType<DmnOpaqueExpression>(Assert.IsType<DmnDecision>(imported.Document.DrgElements[1]).Logic);
        Assert.Contains("<dmn:context id=\"c1\">", opaque.SourceXml, StringComparison.Ordinal);
        Assert.Null(imported.Document.DrgElements[1].Id);
        Assert.NotEqual(imported.Document.DrgElements[0].Handle, imported.Document.DrgElements[1].Handle);
    }

    [Fact]
    public void WriteChangedLiteralAndNamePreservesUnrelatedSourceBytes()
    {
        var document = DmnXmlReader.Read(Source).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var literal = Assert.IsType<DmnLiteralExpression>(decision.Logic);
        var edited = document with
        {
            DrgElements = document.DrgElements.SetItem(0, decision with
            {
                Name = "A & \"B\"",
                Logic = literal with { Text = "new <text>\r\n\"ok\"" },
            }),
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        var xml = Encoding.UTF8.GetString(result.Bytes!);
        Assert.Contains("name=\"A &amp; &quot;B&quot;\" v:flag=\"keep\"", xml, StringComparison.Ordinal);
        Assert.Contains("<dmn:text>new &lt;text&gt;&#xD;\n\"ok\"</dmn:text>", xml, StringComparison.Ordinal);
        Assert.Contains("<v:payload keep=\"&#x41;\">A &amp; B</v:payload>", xml, StringComparison.Ordinal);
        Assert.Contains("<dmn:context id=\"c1\"><dmn:contextEntry><dmn:literalExpression><dmn:text>42</dmn:text>", xml, StringComparison.Ordinal);
        var reparsed = DmnXmlReader.Read(result.Bytes!.AsMemory());
        var actual = Assert.IsType<DmnLiteralExpression>(Assert.IsType<DmnDecision>(reparsed.Document.DrgElements[0]).Logic);
        Assert.Equal("new <text>\r\n\"ok\"", actual.Text);
    }

    [Fact]
    public void WriteChangeOpaqueExpressionRefusesWithoutOutput()
    {
        var document = DmnXmlReader.Read(Source).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[1]);
        var edited = document with
        {
            DrgElements = document.DrgElements.SetItem(1, decision with { Logic = new DmnLiteralExpression { Text = "1" } }),
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Null(result.Bytes);
        Assert.Contains(result.Diagnostics, static diagnostic => diagnostic.Code == "DMN_EXPORT_UNSAFE");
    }

    [Fact]
    public void WriteDeleteDecisionWithVendorContentRefusesWithoutOutput()
    {
        var document = DmnXmlReader.Read(Source).Document;
        var edited = document with { DrgElements = document.DrgElements.RemoveAt(0) };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static diagnostic => diagnostic.Message.Contains("discard", StringComparison.Ordinal));
    }

    [Fact]
    public void WriteNewDocumentReusingImportedNodesRefusesLosingSource()
    {
        var imported = DmnXmlReader.Read(Source).Document;
        var detached = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [imported.DrgElements[0]],
        };

        var result = DmnXmlWriter.Write(detached);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static diagnostic => diagnostic.Code == "DMN_EXPORT_UNSAFE");
    }

    [Fact]
    public void WriteImportedNodeIntoDifferentSourceDocumentRefuses()
    {
        const string other = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d"/>
            """;
        var imported = DmnXmlReader.Read(Source).Document;
        var destination = DmnXmlReader.Read(other).Document;
        var edited = destination with { DrgElements = destination.DrgElements.Add(imported.DrgElements[0]) };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static diagnostic => diagnostic.Code == "DMN_EXPORT_UNSAFE");
    }

    [Fact]
    public void WriteCopiedImportedNodeWithNewHandleRefusesLosingVendorData()
    {
        var document = DmnXmlReader.Read(Source).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var copied = decision with { Handle = DmnElementHandle.Create() };
        var edited = document with { DrgElements = document.DrgElements.Add(copied) };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static diagnostic => diagnostic.Code == "DMN_EXPORT_UNSAFE");
    }

    [Fact]
    public void WriteReplacementNodeReusingImportedHandleRefuses()
    {
        var document = DmnXmlReader.Read(Source).Document;
        var original = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var replacement = new DmnDecision { Handle = original.Handle, Name = "replacement" };
        var edited = document with { DrgElements = document.DrgElements.SetItem(0, replacement) };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static diagnostic => diagnostic.Code == "DMN_EXPORT_UNSAFE");
    }

    [Fact]
    public void WriteImportedValuesAndTextReplacementRefusesReplacement()
    {
        var xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision name="D"><literalExpression id="lit"><importedValues name="external" namespace="urn:external" importType="urn:test"><importedElement>x</importedElement></importedValues></literalExpression></decision>
            </definitions>
            """;
        var imported = DmnXmlReader.Read(xml);
        var decision = Assert.IsType<DmnDecision>(imported.Document.DrgElements[0]);
        var literal = Assert.IsType<DmnLiteralExpression>(decision.Logic);
        var edited = imported.Document with
        {
            DrgElements = imported.Document.DrgElements.SetItem(0, decision with { Logic = literal with { Text = "new" } }),
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.Null(literal.Text);
        Assert.NotNull(literal.ImportedValues);
        Assert.Contains(imported.Diagnostics, static diagnostic => diagnostic.Code == "DMN_IMPORT_READONLY_IMPORTED_VALUES");
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static diagnostic => diagnostic.Message.Contains("Imported-values", StringComparison.Ordinal));
    }

    [Fact]
    public void WriteImportedValuesMetadataEditPreservesOriginalAlternative()
    {
        var xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision name="Before"><literalExpression><importedValues name="external" namespace="urn:external" importType="urn:test"><importedElement>x</importedElement></importedValues></literalExpression></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var edited = document with { DrgElements = document.DrgElements.SetItem(0, decision with { Name = "After" }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success);
        Assert.Contains("<importedValues name=\"external\" namespace=\"urn:external\" importType=\"urn:test\"><importedElement>x</importedElement></importedValues>", Encoding.UTF8.GetString(result.Bytes!), StringComparison.Ordinal);
    }

    [Fact]
    public void WriteIdlessDecisionEditDoesNotInventIdOrLayout()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision name="one"/><decision name="two"/>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[1]);
        var edited = document with { DrgElements = document.DrgElements.SetItem(1, decision with { Name = "changed" }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success);
        var output = Encoding.UTF8.GetString(result.Bytes!);
        Assert.Contains("<decision name=\"one\"/><decision name=\"changed\"/>", output, StringComparison.Ordinal);
        Assert.DoesNotContain(" id=", output, StringComparison.Ordinal);
        Assert.DoesNotContain("DMNDI", output, StringComparison.Ordinal);
    }

    [Fact]
    public void WriteUtf16DocumentPreservesEncodingAndByteOrderMark()
    {
        var xml = Source.Replace("encoding=\"UTF-8\"", "encoding=\"utf-16\"", StringComparison.Ordinal);
        var encoding = new UnicodeEncoding(false, true, true);
        var bytes = encoding.GetPreamble().Concat(encoding.GetBytes(xml)).ToArray();
        var document = DmnXmlReader.Read(bytes.AsMemory()).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var edited = document with { DrgElements = document.DrgElements.SetItem(0, decision with { Name = "é" }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        Assert.True(result.Bytes!.AsSpan().StartsWith(encoding.GetPreamble()));
        Assert.Contains("name=\"é\"", encoding.GetString(result.Bytes!), StringComparison.Ordinal);
        Assert.Equal(bytes, DmnXmlWriter.Write(document).Bytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUtf16WithoutDeclarationOrPreamblePreservesBytes(bool bigEndian)
    {
        const string xml = "<definitions xmlns=\"https://www.omg.org/spec/DMN/20240513/MODEL/\" name=\"D\" namespace=\"urn:d\"/>";
        var encoding = new UnicodeEncoding(bigEndian, false, true);
        var bytes = encoding.GetBytes(xml);

        var document = DmnXmlReader.Read(bytes.AsMemory()).Document;

        Assert.Equal(bytes, DmnXmlWriter.Write(document).Bytes);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WriteUtf32KeepsByteOrderAndOptionalPreamble(bool bigEndian, bool withPreamble)
    {
        const string xml = "<definitions xmlns=\"https://www.omg.org/spec/DMN/20240513/MODEL/\" name=\"D\" namespace=\"urn:d\"/>";
        var encoding = new UTF32Encoding(bigEndian, withPreamble, true);
        var bytes = encoding.GetPreamble().Concat(encoding.GetBytes(xml)).ToArray();
        var document = DmnXmlReader.Read(bytes.AsMemory()).Document;
        var edited = document with { Definitions = document.Definitions with { Name = "Changed" } };

        var result = DmnXmlWriter.Write(edited);

        Assert.Equal(bytes, DmnXmlWriter.Write(document).Bytes);
        Assert.True(result.Success);
        Assert.True(result.Bytes!.AsSpan().StartsWith(encoding.GetPreamble()));
        Assert.Contains("name=\"Changed\"", encoding.GetString(result.Bytes!.AsSpan(encoding.GetPreamble().Length)), StringComparison.Ordinal);
    }

    [Fact]
    public void WriteLegacySingleByteEncodingPreservesOriginalBytesAndEncoding()
    {
        const string xml = "<?xml version=\"1.0\" encoding=\"iso-8859-1\"?><definitions xmlns=\"https://www.omg.org/spec/DMN/20240513/MODEL/\" name=\"café\" namespace=\"urn:d\"/>";
        var encoding = Encoding.Latin1;
        var bytes = encoding.GetBytes(xml);
        var document = DmnXmlReader.Read(bytes.AsMemory()).Document;
        var edited = document with { Definitions = document.Definitions with { Name = "café!" } };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success);
        Assert.Equal(bytes, DmnXmlWriter.Write(document).Bytes);
        Assert.Contains("name=\"café!\"", encoding.GetString(result.Bytes!), StringComparison.Ordinal);
    }

    [Fact]
    public void ReadNonFiniteGeometryKeepsSourceAndReportsExactNode()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/" xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/" name="D" namespace="urn:d">
              <dmndi:DMNDI><dmndi:DMNDiagram><dmndi:DMNShape isCollapsed="maybe" dmnElementRef="missing:decision"><dc:Bounds x="NaN" y="12.345678901234567890" width="100" height="80"/></dmndi:DMNShape></dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """;
        var imported = DmnXmlReader.Read(xml);
        var interchange = imported.Document.DiagramInterchange!;
        var diagram = interchange.Diagrams[0];
        var shape = Assert.IsType<DmnShape>(diagram.Elements[0]);
        var bounds = shape.Bounds!;
        var editedShape = shape with { Bounds = bounds with { Y = 4 } };
        var edited = imported.Document with
        {
            DiagramInterchange = interchange with
            {
                Diagrams = interchange.Diagrams.SetItem(0, diagram with { Elements = diagram.Elements.SetItem(0, editedShape) }),
            },
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.Null(bounds.X);
        Assert.Contains(imported.Diagnostics, item => item.Code == "DMN_IMPORT_INVALID_GEOMETRY" && item.Handle == bounds.Handle);
        Assert.Contains(imported.Diagnostics, item => item.Code == "DMN_IMPORT_INVALID_BOOLEAN" && item.Handle == shape.Handle);
        Assert.Contains(imported.Diagnostics, item => item.Code == "DMN_IMPORT_UNRESOLVED_QNAME" && item.Handle == shape.Handle);
        Assert.Contains("y=\"12.345678901234567890\"", imported.Document.Source!.GetOriginalElementXml(bounds.Handle), StringComparison.Ordinal);
        Assert.True(result.Success);
        Assert.Contains("x=\"NaN\" y=\"4\"", Encoding.UTF8.GetString(result.Bytes!), StringComparison.Ordinal);
    }

    [Fact]
    public void ReadGroupReportsUnsupportedAndPreservesItForExport()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/" xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/" xmlns:tns="urn:d" name="D" namespace="urn:d">
              <decision id="d" name="Decision"/>
              <group id="g" name="Review"/>
              <textAnnotation id="a"><text>Note</text></textAnnotation>
              <dmndi:DMNDI><dmndi:DMNDiagram><dmndi:DMNShape id="s" dmnElementRef="tns:g"><dc:Bounds x="0" y="0" width="200" height="100"/></dmndi:DMNShape></dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """;

        var imported = DmnXmlReader.Read(xml);
        var group = Assert.Single(imported.Document.PreservedElements, static item => item.LocalName == "group");
        var edited = imported.Document with
        {
            DrgElements = [((DmnDecision)imported.Document.DrgElements[0]) with { Name = "Changed" }],
        };
        var result = DmnXmlWriter.Write(edited);
        var exported = Encoding.UTF8.GetString(result.Bytes!);

        var diagnostic = Assert.Single(imported.Diagnostics, static item => item.Code == "DMN_IMPORT_GROUP_UNSUPPORTED");
        Assert.Equal(DmnDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(group.Handle, diagnostic.Handle);
        Assert.Single(imported.Document.Artifacts);
        Assert.True(result.Success);
        Assert.Contains("<group id=\"g\" name=\"Review\"", exported, StringComparison.Ordinal);
        Assert.Contains("dmnElementRef=\"tns:g\"", exported, StringComparison.Ordinal);
        Assert.Equal(xml.Replace("name=\"Decision\"", "name=\"Changed\"", StringComparison.Ordinal), exported);
    }

    [Fact]
    public void WriteFailureDoesNotTouchDestination()
    {
        var document = DmnXmlReader.Read(Source).Document;
        var edited = document with { DrgElements = document.DrgElements.RemoveAt(0) };
        using var destination = new MemoryStream([1, 2, 3], writable: true);

        var result = DmnXmlWriter.Write(edited, destination);

        Assert.False(result.Success);
        Assert.Equal(new byte[] { 1, 2, 3 }, destination.ToArray());
    }
}
