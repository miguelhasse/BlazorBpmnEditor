using System.Text;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Serialization;

public sealed class DmnFixtureRoundTripTests
{
    private static readonly string[] ReorderedRuleIds = ["rule_first_other", "rule_first_small"];

    [Theory]
    [InlineData("empty.dmn")]
    [InlineData("missing-ids-no-di.dmn")]
    [InlineData("missing-di-geometry.dmn")]
    [InlineData("literal-and-vendor.dmn")]
    [InlineData("imported-pricing.dmn")]
    [InlineData("decision-tables.dmn")]
    [InlineData("drd-multiple-diagrams.dmn")]
    [InlineData("preserved-expressions.dmn")]
    [InlineData("invalid-semantics-table-dimensions.dmn")]
    [InlineData("invalid-semantics-aggregation.dmn")]
    [InlineData("invalid-semantics-reference.dmn")]
    [InlineData("invalid-schema-duplicate-ids.dmn")]
    [InlineData("invalid-schema-missing-output.dmn")]
    [InlineData("invalid-schema-foreign-element.dmn")]
    [InlineData("invalid-schema-enumeration.dmn")]
    public void ReadAndWriteFixtureWithoutEditsKeepsExactBytes(string fileName)
    {
        var original = Fixture(fileName);
        var document = DmnXmlReader.Read(original.AsMemory()).Document;

        var output = DmnXmlWriter.Write(document);

        Assert.True(output.Success, string.Join("; ", output.Diagnostics.Select(static item => item.Message)));
        Assert.Equal(original, output.Bytes);
    }

    [Fact]
    public void ReadRealDiagramRetainsReferencesFlagsStylesAndGeometry()
    {
        var document = DmnXmlReader.Read(Fixture("drd-multiple-diagrams.dmn").AsMemory()).Document;
        var interchange = Assert.IsType<DmnDiagramInterchange>(document.DiagramInterchange);
        var firstDiagram = interchange.Diagrams[0];
        var secondDiagram = interchange.Diagrams[1];
        var firstShape = Assert.IsType<DmnShape>(firstDiagram.Elements[0]);
        var serviceShape = firstDiagram.Elements.OfType<DmnShape>().Single(shape => shape.Id == "shape_service");
        var edge = firstDiagram.Elements.OfType<DmnEdge>().Single(item => item.Id == "edge_request_review");
        var listed = secondDiagram.Elements.OfType<DmnShape>().Single(shape => shape.Id == "detail_request_listed");

        Assert.Equal(2, interchange.Diagrams.Length);
        Assert.Single(interchange.Styles);
        Assert.False(firstDiagram.UseAlternativeInputDataShape);
        Assert.True(secondDiagram.UseAlternativeInputDataShape);
        Assert.True(listed.IsListedInputData);
        Assert.Equal("tns:input_request", firstShape.DmnElementRef!.LexicalValue);
        Assert.Equal("urn:dmn-fixtures:drd", firstShape.DmnElementRef.NamespaceUri);
        Assert.Equal(-12.125, firstShape.Bounds!.X);
        Assert.Equal(210.3456789012345, firstShape.Bounds.Y);
        Assert.Equal(120.5, firstShape.Bounds.Width);
        Assert.Equal("Request\ndata", firstShape.Label!.Text);
        Assert.Equal(2, serviceShape.DividerLine!.Waypoints.Length);
        Assert.Equal(4, edge.Waypoints.Length);
        Assert.Equal("tns:shape_request", edge.SourceElement!.LexicalValue);
        Assert.Equal(2, document.DrgElements.OfType<DmnBusinessKnowledgeModel>().Count());
        var service = Assert.Single(document.DrgElements.OfType<DmnDecisionService>());
        Assert.Equal(2, service.InputData.Length);
    }

    [Fact]
    public void ReadIncompleteDiagramDoesNotInventMissingGeometry()
    {
        var result = DmnXmlReader.Read(Fixture("missing-di-geometry.dmn").AsMemory());
        var diagram = Assert.Single(result.Document.DiagramInterchange!.Diagrams);
        var shape = Assert.Single(diagram.Elements.OfType<DmnShape>(), static item => item.DmnElementRef?.LocalName == "decision_review");
        var edge = Assert.Single(diagram.Elements.OfType<DmnEdge>());

        Assert.Null(shape.Id);
        Assert.Null(shape.Bounds);
        Assert.Empty(edge.Waypoints);
        Assert.Contains(result.Diagnostics, static item => item.Code == "DMN_IMPORT_MISSING_BOUNDS");
    }

    [Fact]
    public void WriteMoveShapeKeepsOtherGeometryAndVendorContentVerbatim()
    {
        var original = Fixture("drd-multiple-diagrams.dmn");
        var document = DmnXmlReader.Read(original.AsMemory()).Document;
        var interchange = document.DiagramInterchange!;
        var diagram = interchange.Diagrams[0];
        var shape = Assert.IsType<DmnShape>(diagram.Elements[0]);
        var editedShape = shape with { Bounds = shape.Bounds! with { X = 100.25 } };
        var edited = document with
        {
            DiagramInterchange = interchange with
            {
                Diagrams = interchange.Diagrams.SetItem(0, diagram with { Elements = diagram.Elements.SetItem(0, editedShape) }),
            },
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        var originalText = Encoding.UTF8.GetString(original);
        var outputText = Encoding.UTF8.GetString(result.Bytes!);
        Assert.Equal(originalText.Replace("x=\"-12.125\" y=\"210.3456789012345\"", "x=\"100.25\" y=\"210.3456789012345\"", StringComparison.Ordinal), outputText);
        Assert.Contains("width=\"120.50000\"", outputText, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadDecisionTablesRetainsClausesDefaultsAnnotationsAndOrientations()
    {
        var document = DmnXmlReader.Read(Fixture("decision-tables.dmn").AsMemory()).Document;
        var decisions = document.DrgElements.OfType<DmnDecision>().ToArray();
        var unique = Assert.IsType<DmnDecisionTable>(decisions.Single(item => item.Id == "decision_unique").Logic);
        var first = Assert.IsType<DmnDecisionTable>(decisions.Single(item => item.Id == "decision_first").Logic);
        var cross = Assert.IsType<DmnDecisionTable>(decisions.Single(item => item.Id == "decision_cross").Logic);

        Assert.Equal("UNIQUE", unique.HitPolicy);
        Assert.Equal("Rule-as-Row", unique.PreferredOrientation);
        Assert.Equal("Rule-as-Column", first.PreferredOrientation);
        Assert.Equal("CrossTable", cross.PreferredOrientation);
        Assert.Equal(2, unique.Inputs.Length);
        Assert.Equal("[0..1000]", unique.Inputs[0].InputValues!.Text);
        Assert.Equal("\"review\"", unique.Outputs[0].DefaultOutputEntry!.Text);
        Assert.Equal("Reason", Assert.Single(unique.Annotations).Name);
        Assert.Equal("Small northern request", Assert.Single(unique.Rules[0].AnnotationEntries).Text);
    }

    [Fact]
    public void WriteEditTableCellRetainsVendorMetadataAndRuleOrder()
    {
        var original = Fixture("decision-tables.dmn");
        var document = DmnXmlReader.Read(original.AsMemory()).Document;
        var index = Array.FindIndex(document.DrgElements.ToArray(), static element => element.Id == "decision_unique");
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[index]);
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var rule = table.Rules[0];
        var entry = rule.InputEntries[0];
        var editedRule = rule with { InputEntries = rule.InputEntries.SetItem(0, entry with { Text = "[1..99]" }) };
        var editedTable = table with { Rules = table.Rules.SetItem(0, editedRule) };
        var edited = document with { DrgElements = document.DrgElements.SetItem(index, decision with { Logic = editedTable }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        var originalText = Encoding.UTF8.GetString(original);
        Assert.Equal(originalText.Replace("<text>[0..100]</text>", "<text>[1..99]</text>", StringComparison.Ordinal), Encoding.UTF8.GetString(result.Bytes!));
    }

    [Fact]
    public void WriteReorderRulesKeepsTheirSourceContentAndOrientation()
    {
        var document = DmnXmlReader.Read(Fixture("decision-tables.dmn").AsMemory()).Document;
        var index = Array.FindIndex(document.DrgElements.ToArray(), static element => element.Id == "decision_first");
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[index]);
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var editedTable = table with { Rules = [table.Rules[1], table.Rules[0]] };
        var edited = document with { DrgElements = document.DrgElements.SetItem(index, decision with { Logic = editedTable }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        var reread = DmnXmlReader.Read(result.Bytes!.AsMemory()).Document;
        var rereadDecision = Assert.IsType<DmnDecision>(reread.DrgElements.Single(item => item.Id == "decision_first"));
        var rereadTable = Assert.IsType<DmnDecisionTable>(rereadDecision.Logic);
        Assert.Equal("Rule-as-Column", rereadTable.PreferredOrientation);
        Assert.Equal(ReorderedRuleIds, rereadTable.Rules.Select(static rule => rule.Id));
    }

    [Fact]
    public void WriteDeleteRuleWithHiddenVendorDataRefuses()
    {
        var document = DmnXmlReader.Read(Fixture("decision-tables.dmn").AsMemory()).Document;
        var index = Array.FindIndex(document.DrgElements.ToArray(), static element => element.Id == "decision_unique");
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[index]);
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var edited = document with
        {
            DrgElements = document.DrgElements.SetItem(index, decision with { Logic = table with { Rules = table.Rules.RemoveAt(0) } }),
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static diagnostic => diagnostic.Message.Contains("discard", StringComparison.Ordinal));
    }

    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}
