using System.Collections.Immutable;
using System.Text;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Serialization;

public sealed class DmnXmlAuthoringTests
{
    [Fact]
    public void WriteNewDocumentCreatesFormalDmnWithExplicitSemanticAndDiagramData()
    {
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions
            {
                Name = "New model",
                Namespace = "urn:new",
                NamespaceDeclarations = ImmutableDictionary<string, string>.Empty.Add("tns", "urn:new"),
            },
            DrgElements =
            [
                new DmnInputData { Id = "input", Name = "Input", Variable = new DmnInformationItem { Name = "amount", TypeRef = "number" } },
                new DmnDecision
                {
                    Id = "decision",
                    Name = "Decision",
                    Requirements =
                    [
                        new DmnRequirement
                        {
                            Kind = DmnRequirementKind.Information,
                            SourceKind = DmnRequirementSourceKind.Input,
                            Source = new DmnElementReference { Href = "#input" },
                        },
                    ],
                    Logic = new DmnDecisionTable
                    {
                        PreferredOrientation = "CrossTable",
                        Inputs = [new DmnInputClause { InputExpression = new DmnLiteralExpression { Text = "amount" } }],
                        Outputs = [new DmnOutputClause { Name = "result", DefaultOutputEntry = new DmnLiteralExpression { Text = "\"none\"" } }],
                        Annotations = [new DmnAnnotationClause { Name = "Reason" }],
                        Rules =
                        [
                            new DmnDecisionRule
                            {
                                InputEntries = [new DmnUnaryTests { Text = ">= 1" }],
                                OutputEntries = [new DmnLiteralExpression { Text = "\"yes\"" }],
                                AnnotationEntries = [new DmnRuleAnnotation { Text = "accepted" }],
                            },
                        ],
                    },
                },
            ],
            DiagramInterchange = new DmnDiagramInterchange
            {
                Diagrams =
                [
                    new DmnDiagramModel
                    {
                        Name = "Overview",
                        Elements =
                        [
                            new DmnShape
                            {
                                DmnElementRef = new DmnQualifiedName("tns:decision", "urn:new"),
                                Bounds = new DmnBounds { X = 1.25, Y = -3, Width = 120, Height = 60 },
                            },
                        ],
                    },
                ],
            },
        };

        var result = DmnXmlWriter.Write(document);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        var imported = DmnXmlReader.Read(result.Bytes!.AsMemory()).Document;
        var decision = Assert.IsType<DmnDecision>(imported.DrgElements[1]);
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        Assert.Equal("CrossTable", table.PreferredOrientation);
        Assert.Equal("\"none\"", table.Outputs[0].DefaultOutputEntry!.Text);
        Assert.Equal("accepted", table.Rules[0].AnnotationEntries[0].Text);
        var shape = Assert.IsType<DmnShape>(imported.DiagramInterchange!.Diagrams[0].Elements[0]);
        Assert.Equal("urn:new", shape.DmnElementRef!.NamespaceUri);
        Assert.Null(shape.Id);
        Assert.Null(imported.Definitions.Id);
    }

    [Fact]
    public void WriteAddGraphAndDiagramToEmptySourceKeepsOriginalNamespaces()
    {
        const string xml = "<dmn:definitions xmlns:dmn=\"https://www.omg.org/spec/DMN/20240513/MODEL/\" name=\"Empty\" namespace=\"urn:new\"/>";
        var document = DmnXmlReader.Read(xml).Document;
        var edited = document with
        {
            DrgElements = [new DmnDecision { Id = "decision", Name = "Decision", Logic = new DmnLiteralExpression { Text = "1" } }],
            DiagramInterchange = new DmnDiagramInterchange
            {
                Diagrams =
                [
                    new DmnDiagramModel
                    {
                        Elements =
                        [
                            new DmnShape
                            {
                                DmnElementRef = new DmnQualifiedName("tns:decision", "urn:new"),
                                Bounds = new DmnBounds { X = 0, Y = 0, Width = 100, Height = 50 },
                            },
                        ],
                    },
                ],
            },
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        var output = Encoding.UTF8.GetString(result.Bytes!);
        Assert.Contains("<dmn:definitions xmlns:dmn=\"https://www.omg.org/spec/DMN/20240513/MODEL/\" name=\"Empty\" namespace=\"urn:new\">", output, StringComparison.Ordinal);
        var reread = DmnXmlReader.Read(result.Bytes!.AsMemory()).Document;
        Assert.Single(reread.DrgElements);
        var shape = Assert.IsType<DmnShape>(reread.DiagramInterchange!.Diagrams[0].Elements[0]);
        Assert.Equal("urn:new", shape.DmnElementRef!.NamespaceUri);
        Assert.Equal(0, shape.Bounds!.X);
    }

    [Fact]
    public void WriteInsertRuleAndRemoveSafeRuleRetainsRequestedOrder()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision name="D"><decisionTable><output name="o"/><rule id="a"><outputEntry><text>1</text></outputEntry></rule><rule id="b"><outputEntry><text>2</text></outputEntry></rule></decisionTable></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var newRule = new DmnDecisionRule { Id = "c", OutputEntries = [new DmnLiteralExpression { Text = "3" }] };
        var editedTable = table with { Rules = [newRule, table.Rules[1]] };
        var edited = document with { DrgElements = document.DrgElements.SetItem(0, decision with { Logic = editedTable }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        var reread = DmnXmlReader.Read(result.Bytes!.AsMemory()).Document;
        var actual = Assert.IsType<DmnDecisionTable>(Assert.IsType<DmnDecision>(reread.DrgElements[0]).Logic);
        Assert.Collection(actual.Rules, rule => Assert.Equal("c", rule.Id), rule => Assert.Equal("b", rule.Id));
    }

    [Fact]
    public void WriteReorderAcrossCommentRefusesMovingHiddenContent()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision name="D"><decisionTable><output/><rule id="a"><outputEntry><text>1</text></outputEntry></rule><!-- keep with rules --><rule id="b"><outputEntry><text>2</text></outputEntry></rule></decisionTable></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var edited = document with
        {
            DrgElements = document.DrgElements.SetItem(0, decision with { Logic = table with { Rules = [table.Rules[1], table.Rules[0]] } }),
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static item => item.Message.Contains("preserved content", StringComparison.Ordinal));
    }

    [Fact]
    public void WriteEditTextWithCommentRefusesDroppingComment()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision name="D"><literalExpression><text>a<!--hidden-->b</text></literalExpression></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var literal = Assert.IsType<DmnLiteralExpression>(decision.Logic);
        var edited = document with { DrgElements = document.DrgElements.SetItem(0, decision with { Logic = literal with { Text = "c" } }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static item => item.Message.Contains("comments", StringComparison.Ordinal));
    }

    [Fact]
    public void WriteEditCdataReportsLocalNormalization()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision name="D"><literalExpression><text><![CDATA[a < b]]></text></literalExpression></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var literal = Assert.IsType<DmnLiteralExpression>(decision.Logic);
        var edited = document with { DrgElements = document.DrgElements.SetItem(0, decision with { Logic = literal with { Text = "a > b" } }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success);
        Assert.Contains(result.Diagnostics, static item => item.Code == "DMN_EXPORT_TEXT_NORMALIZED");
        Assert.Contains("<text>a &gt; b</text>", Encoding.UTF8.GetString(result.Bytes!), StringComparison.Ordinal);
    }

    [Fact]
    public void WriteChangeImportedNamespaceDeclarationsRefuses()
    {
        const string xml = "<definitions xmlns=\"https://www.omg.org/spec/DMN/20240513/MODEL/\" name=\"D\" namespace=\"urn:d\"/>";
        var document = DmnXmlReader.Read(xml).Document;
        var edited = document with
        {
            Definitions = document.Definitions with
            {
                NamespaceDeclarations = document.Definitions.NamespaceDeclarations.Add("v", "urn:vendor"),
            },
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static item => item.Message.Contains("namespace declarations", StringComparison.Ordinal));
    }

    [Fact]
    public void WriteDuplicateTransientHandleRefusesEvenWhenXmlIdsAreDifferent()
    {
        var first = new DmnDecision { Id = "a", Name = "A" };
        var duplicate = first with { Id = "b", Name = "B" };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [first, duplicate],
        };

        var result = DmnXmlWriter.Write(document);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static item => item.Message.Contains("unique", StringComparison.Ordinal));
    }

    [Fact]
    public void ReadUnknownDecisionLogicMarksItReadOnly()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <decision name="D"><v:customExpression>secret</v:customExpression></decision>
            </definitions>
            """;

        var result = DmnXmlReader.Read(xml);

        var expression = Assert.IsType<DmnOpaqueExpression>(Assert.IsType<DmnDecision>(result.Document.DrgElements[0]).Logic);
        Assert.Equal("urn:vendor", expression.NamespaceUri);
        Assert.Contains("secret", expression.SourceXml, StringComparison.Ordinal);
    }

    [Fact]
    public void WriteAddDescriptionBeforeExistingExtensionPreservesSchemaOrder()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <decision name="D"><extensionElements><v:data/></extensionElements><literalExpression><text>1</text></literalExpression></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var edited = document with { DrgElements = document.DrgElements.SetItem(0, decision with { Description = "new" }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        var output = Encoding.UTF8.GetString(result.Bytes!);
        Assert.True(output.IndexOf(">new</", StringComparison.Ordinal) < output.IndexOf("<extensionElements>", StringComparison.Ordinal));
        Assert.Contains("<extensionElements><v:data/></extensionElements>", output, StringComparison.Ordinal);
    }

    [Fact]
    public void WriteAddVariableBeforePreservedDecisionReferences()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision name="D"><supportedObjective href="#objective"/></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var edited = document with
        {
            DrgElements = document.DrgElements.SetItem(0, decision with { Variable = new DmnInformationItem { Name = "x" } }),
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(static item => item.Message)));
        var output = Encoding.UTF8.GetString(result.Bytes!);
        Assert.True(output.IndexOf("<variable ", StringComparison.Ordinal) < output.IndexOf("<supportedObjective", StringComparison.Ordinal));
        Assert.Contains("<supportedObjective href=\"#objective\"/>", output, StringComparison.Ordinal);
    }

    [Fact]
    public void WriteExistingDiagramQNameWithUnboundPrefixRefuses()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/" xmlns:tns="urn:d" name="D" namespace="urn:d">
              <dmndi:DMNDI><dmndi:DMNDiagram><dmndi:DMNShape dmnElementRef="tns:a"/></dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var interchange = document.DiagramInterchange!;
        var diagram = interchange.Diagrams[0];
        var shape = Assert.IsType<DmnShape>(diagram.Elements[0]);
        var modified = shape with { DmnElementRef = new DmnQualifiedName("missing:b", "urn:d") };
        var edited = document with
        {
            DiagramInterchange = interchange with
            {
                Diagrams = interchange.Diagrams.SetItem(0, diagram with { Elements = diagram.Elements.SetItem(0, modified) }),
            },
        };

        var result = DmnXmlWriter.Write(edited);

        Assert.Equal("urn:d", document.Source!.GetNamespaceUri(shape.Handle, "tns"));
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static item => item.Message.Contains("namespace", StringComparison.Ordinal));
    }

    [Fact]
    public void ReadQualifiedNameKeepsSpellingAndResolvesTrimmedLocalName()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/" xmlns:tns="urn:d" name="D" namespace="urn:d">
              <dmndi:DMNDI><dmndi:DMNDiagram><dmndi:DMNShape dmnElementRef="  tns:decision  "/></dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """;

        var document = DmnXmlReader.Read(xml).Document;

        var shape = Assert.IsType<DmnShape>(document.DiagramInterchange!.Diagrams[0].Elements[0]);
        Assert.Equal("  tns:decision  ", shape.DmnElementRef!.LexicalValue);
        Assert.Equal("decision", shape.DmnElementRef.LocalName);
        Assert.Equal("urn:d", shape.DmnElementRef.NamespaceUri);
    }

    [Fact]
    public void WriteRemovingFirstOfDuplicateDescriptionsRefuses()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision id="d"><description>first</description><description>second</description></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var edited = document with { DrgElements = document.DrgElements.SetItem(0, decision with { Description = null }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static item => item.Code == "DMN_EXPORT_UNSAFE");
    }

    [Fact]
    public void WriteRemovingFirstOfDuplicateDecisionLogicsRefuses()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision id="d"><literalExpression><text>1</text></literalExpression><decisionTable/></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var edited = document with { DrgElements = document.DrgElements.SetItem(0, decision with { Logic = null }) };

        var result = DmnXmlWriter.Write(edited);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static item => item.Code == "DMN_EXPORT_UNSAFE");
    }

    [Fact]
    public void WriteRequirementSourceKindWithoutReferenceRefuses()
    {
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements =
            [
                new DmnDecision
                {
                    Requirements = [new DmnRequirement { SourceKind = DmnRequirementSourceKind.Input }],
                },
            ],
        };

        var result = DmnXmlWriter.Write(document);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static item => item.Code == "DMN_EXPORT_UNSAFE");
    }
}
