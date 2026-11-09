using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DmnTableEditingTests
{
    [Theory]
    [InlineData("Rule-as-Row")]
    [InlineData("Rule-as-Column")]
    [InlineData("CrossTable")]
    public void RuleAndColumnEditsPreserveOrientationAndCellAlignment(string orientation)
    {
        using var session = CreateSession(orientation);
        var table = Table(session);
        var oldInput = table.Inputs[0].Handle;
        var oldRule = table.Rules[0].Handle;

        AssertSuccess(session.Execute(new DmnAddTableColumnCommand(table.Handle, DmnTableColumnKind.Input, 0)));
        AssertSuccess(session.Execute(new DmnAddTableColumnCommand(table.Handle, DmnTableColumnKind.Output, 1)));
        AssertSuccess(session.Execute(new DmnAddTableColumnCommand(table.Handle, DmnTableColumnKind.Annotation, 1)));
        AssertSuccess(session.Execute(new DmnAddTableRuleCommand(table.Handle, 0)));
        table = Table(session);
        Assert.Equal(2, table.Inputs.Length);
        Assert.Equal(2, table.Outputs.Length);
        Assert.Equal(2, table.Annotations.Length);
        Assert.All(table.Rules, rule =>
        {
            Assert.Equal(2, rule.InputEntries.Length);
            Assert.Equal(2, rule.OutputEntries.Length);
            Assert.Equal(2, rule.AnnotationEntries.Length);
        });

        var inputCell = table.Rules[1].InputEntries[1].Handle;
        AssertSuccess(session.Execute(new DmnMoveTableColumnCommand(table.Handle, DmnTableColumnKind.Input, oldInput, 0)));
        AssertSuccess(session.Execute(new DmnMoveTableRuleCommand(table.Handle, oldRule, 0)));
        table = Table(session);
        Assert.Equal(oldInput, table.Inputs[0].Handle);
        Assert.Equal(oldRule, table.Rules[0].Handle);
        Assert.Equal(inputCell, table.Rules[0].InputEntries[0].Handle);

        AssertSuccess(session.Execute(new DmnRemoveTableColumnCommand(table.Handle, DmnTableColumnKind.Input, oldInput)));
        AssertSuccess(session.Execute(new DmnRemoveTableColumnCommand(table.Handle, DmnTableColumnKind.Output, table.Outputs[1].Handle)));
        AssertSuccess(session.Execute(new DmnRemoveTableColumnCommand(table.Handle, DmnTableColumnKind.Annotation, table.Annotations[1].Handle)));
        AssertSuccess(session.Execute(new DmnRemoveTableRuleCommand(table.Handle, oldRule)));
        table = Table(session);
        Assert.Equal(orientation, table.PreferredOrientation);
        Assert.Single(table.Inputs);
        Assert.Single(table.Outputs);
        Assert.Single(table.Annotations);
        Assert.Single(table.Rules);
        var reread = DmnXmlReader.Read(DmnXmlWriter.Write(session.Document).Bytes!.AsMemory()).Document;
        var rereadTable = Assert.IsType<DmnDecisionTable>(Assert.IsType<DmnDecision>(reread.DrgElements[0]).Logic);
        Assert.Equal(orientation, rereadTable.PreferredOrientation);
    }

    [Fact]
    public void ExpressionColumnAndAnnotationPropertiesPreserveExactText()
    {
        using var session = CreateSession("CrossTable");
        var table = Table(session);
        var input = table.Inputs[0];
        var output = table.Outputs[0];
        var rule = table.Rules[0];
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input.Handle, DmnTableColumnProperty.InputExpressionText, "amount")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input.Handle, DmnTableColumnProperty.InputExpressionTypeRef, "number")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input.Handle, DmnTableColumnProperty.InputExpressionLanguage, "urn:feel")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input.Handle, DmnTableColumnProperty.AllowedValuesText, "[1..10]")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output.Handle, DmnTableColumnProperty.Name, "risk")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output.Handle, DmnTableColumnProperty.TypeRef, "string")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output.Handle, DmnTableColumnProperty.AllowedValuesText, "\"high\", \"low\"")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output.Handle, DmnTableColumnProperty.DefaultOutputText, "\"low\"")));
        AssertSuccess(session.Execute(new DmnSetExpressionPropertyCommand(rule.InputEntries[0].Handle, DmnExpressionProperty.Text, "> 5")));
        AssertSuccess(session.Execute(new DmnSetExpressionPropertyCommand(rule.OutputEntries[0].Handle, DmnExpressionProperty.Text, "\"high\"")));
        AssertSuccess(session.Execute(new DmnSetTableAnnotationCommand(table.Handle, rule.AnnotationEntries[0].Handle, "Reviewed")));
        table = Table(session);

        Assert.Equal("amount", table.Inputs[0].InputExpression!.Text);
        Assert.Equal("number", table.Inputs[0].InputExpression!.TypeRef);
        Assert.Equal("urn:feel", table.Inputs[0].InputExpression!.ExpressionLanguage);
        Assert.Equal("[1..10]", table.Inputs[0].InputValues!.Text);
        Assert.Equal("risk", table.Outputs[0].Name);
        Assert.Equal("\"high\", \"low\"", table.Outputs[0].OutputValues!.Text);
        Assert.Equal("\"low\"", table.Outputs[0].DefaultOutputEntry!.Text);
        Assert.Equal("> 5", table.Rules[0].InputEntries[0].Text);
        Assert.Equal("\"high\"", table.Rules[0].OutputEntries[0].Text);
        Assert.Equal("Reviewed", table.Rules[0].AnnotationEntries[0].Text);
    }

    [Fact]
    public void HitPoliciesRequireCompatibleCollectAggregation()
    {
        using var session = CreateSession("Rule-as-Row");
        var table = Table(session);
        Assert.Equal("DMN_AGGREGATION_POLICY", session.Execute(new DmnSetTablePolicyCommand(table.Handle, "FIRST", "SUM")).ErrorCode);
        Assert.Equal("DMN_HIT_POLICY_INVALID", session.Execute(new DmnSetTablePolicyCommand(table.Handle, "UNKNOWN", null)).ErrorCode);
        AssertSuccess(session.Execute(new DmnSetTablePolicyCommand(table.Handle, "COLLECT", "SUM")));
        Assert.Equal("DMN_AGGREGATION_OUTPUTS", session.Execute(
            new DmnAddTableColumnCommand(table.Handle, DmnTableColumnKind.Output, 1)).ErrorCode);
        AssertSuccess(session.Execute(new DmnSetTablePolicyCommand(table.Handle, "RULE ORDER", null)));
        AssertSuccess(session.Execute(new DmnAddTableColumnCommand(table.Handle, DmnTableColumnKind.Output, 1)));
        Assert.Equal("DMN_AGGREGATION_OUTPUTS", session.Execute(new DmnSetTablePolicyCommand(table.Handle, "COLLECT", "COUNT")).ErrorCode);
        Assert.Equal("RULE ORDER", Table(session).HitPolicy);
    }

    [Fact]
    public void DuplicatingRuleCreatesFreshIdentitiesAndIsOneUndoableEdit()
    {
        using var source = CreateSession("Rule-as-Row");
        var decision = Assert.IsType<DmnDecision>(source.Document.DrgElements[0]);
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var rule = table.Rules[0] with
        {
            Id = "original-rule",
            InputEntries = [table.Rules[0].InputEntries[0] with { Id = "original-input" }],
            OutputEntries = [table.Rules[0].OutputEntries[0] with { Id = "original-output" }],
        };
        var document = source.Document with
        {
            DrgElements = [decision with { Logic = table with { Rules = [rule] } }],
        };
        using var session = new DmnEditorSession(document, "source");

        AssertSuccess(session.Execute(new DmnDuplicateTableRuleCommand(table.Handle, rule.Handle, 1)));

        var duplicatedRules = Table(session).Rules;
        Assert.Equal(2, duplicatedRules.Length);
        var duplicate = duplicatedRules[1];
        Assert.NotEqual(rule.Handle, duplicate.Handle);
        Assert.Null(duplicate.Id);
        Assert.Equal(rule.InputEntries[0].Text, duplicate.InputEntries[0].Text);
        Assert.NotEqual(rule.InputEntries[0].Handle, duplicate.InputEntries[0].Handle);
        Assert.Null(duplicate.InputEntries[0].Id);
        Assert.Equal(rule.OutputEntries[0].Text, duplicate.OutputEntries[0].Text);
        Assert.NotEqual(rule.OutputEntries[0].Handle, duplicate.OutputEntries[0].Handle);
        Assert.Null(duplicate.OutputEntries[0].Id);
        Assert.Equal(rule.AnnotationEntries[0].Text, duplicate.AnnotationEntries[0].Text);
        Assert.NotEqual(rule.AnnotationEntries[0].Handle, duplicate.AnnotationEntries[0].Handle);

        AssertSuccess(session.Undo());
        Assert.Single(Table(session).Rules);
        AssertSuccess(session.Redo());
        Assert.Equal(2, Table(session).Rules.Length);
    }

    [Fact]
    public void DuplicatingRuleRefusesOpaqueImportedOutputValues()
    {
        using var source = CreateSession("Rule-as-Row");
        var decision = Assert.IsType<DmnDecision>(source.Document.DrgElements[0]);
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var rule = table.Rules[0] with
        {
            OutputEntries =
            [
                table.Rules[0].OutputEntries[0] with
                {
                    ImportedValues = new DmnOpaqueElement
                    {
                        LocalName = "importedValues",
                        NamespaceUri = "https://www.omg.org/spec/DMN/20240513/MODEL/",
                        SourceXml = "<importedValues xmlns=\"https://www.omg.org/spec/DMN/20240513/MODEL/\" />",
                    },
                },
            ],
        };
        var document = source.Document with
        {
            DrgElements = [decision with { Logic = table with { Rules = [rule] } }],
        };
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnDuplicateTableRuleCommand(table.Handle, rule.Handle, 1));

        Assert.Equal("DMN_EXPRESSION_READ_ONLY", result.ErrorCode);
        Assert.Single(Table(session).Rules);
    }

    [Fact]
    public void ColumnOperationsRejectMismatchedImportedRuleWithoutRepairingIt()
    {
        var decision = new DmnDecision
        {
            Logic = new DmnDecisionTable
            {
                Inputs = [new DmnInputClause()],
                Outputs = [new DmnOutputClause()],
                Rules = [new DmnDecisionRule { OutputEntries = [new DmnLiteralExpression { Text = "x" }] }],
            },
        };
        var document = new DmnDocument { Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" }, DrgElements = [decision] };
        using var session = new DmnEditorSession(document, "source");
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var result = session.Execute(new DmnAddTableColumnCommand(table.Handle, DmnTableColumnKind.Input, 0));
        Assert.Equal("DMN_TABLE_DIMENSIONS", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void ClauseMetadataAndOptionalValuesCanBeEditedAndRemoved()
    {
        using var session = CreateSession("CrossTable");
        var table = Table(session);
        var input = table.Inputs[0].Handle;
        var output = table.Outputs[0].Handle;
        var annotation = table.Annotations[0].Handle;
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input, DmnTableColumnProperty.Label, "Input label")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input, DmnTableColumnProperty.Description, "Input description")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input, DmnTableColumnProperty.AllowedValuesText, "[1..10]")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input, DmnTableColumnProperty.AllowedValuesTypeRef, "number")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input, DmnTableColumnProperty.AllowedValuesLanguage, "urn:tests")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.Label, "Output label")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.Description, "Output description")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.AllowedValuesText, "\"a\", \"b\"")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.AllowedValuesTypeRef, "string")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.AllowedValuesLanguage, "urn:tests")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.DefaultOutputText, "\"b\"")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.DefaultOutputTypeRef, "string")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.DefaultOutputLanguage, "urn:feel")));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, annotation, DmnTableColumnProperty.Name, "Explanation")));
        AssertSuccess(session.Execute(new DmnSetTablePropertyCommand(table.Handle, DmnTableProperty.OutputLabel, "Result")));
        AssertSuccess(session.Execute(new DmnSetTablePropertyCommand(table.Handle, DmnTableProperty.TypeRef, "string")));
        table = Table(session);
        Assert.Equal("Input label", table.Inputs[0].Label);
        Assert.Equal("Input description", table.Inputs[0].Description);
        Assert.Equal("number", table.Inputs[0].InputValues!.TypeRef);
        Assert.Equal("urn:tests", table.Inputs[0].InputValues!.ExpressionLanguage);
        Assert.Equal("Output label", table.Outputs[0].Label);
        Assert.Equal("Output description", table.Outputs[0].Description);
        Assert.Equal("string", table.Outputs[0].OutputValues!.TypeRef);
        Assert.Equal("urn:tests", table.Outputs[0].OutputValues!.ExpressionLanguage);
        Assert.Equal("string", table.Outputs[0].DefaultOutputEntry!.TypeRef);
        Assert.Equal("urn:feel", table.Outputs[0].DefaultOutputEntry!.ExpressionLanguage);
        Assert.Equal("Explanation", table.Annotations[0].Name);
        Assert.Equal("Result", table.OutputLabel);
        Assert.Equal("string", table.TypeRef);
        var revision = session.Revision;
        Assert.False(session.Execute(new DmnSetTableColumnPropertyCommand(
            table.Handle, annotation, DmnTableColumnProperty.Name, "Explanation")).IsChanged);
        Assert.Equal(revision, session.Revision);

        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, input, DmnTableColumnProperty.AllowedValuesText, null)));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.AllowedValuesText, null)));
        AssertSuccess(session.Execute(new DmnSetTableColumnPropertyCommand(table.Handle, output, DmnTableColumnProperty.DefaultOutputText, null)));
        table = Table(session);
        Assert.Null(table.Inputs[0].InputValues);
        Assert.Null(table.Outputs[0].OutputValues);
        Assert.Null(table.Outputs[0].DefaultOutputEntry);
    }

    [Theory]
    [InlineData(DmnTableColumnKind.Output)]
    [InlineData(DmnTableColumnKind.Annotation)]
    public void MovingOutputOrAnnotationMovesEveryMatchingCell(DmnTableColumnKind kind)
    {
        using var session = CreateSession("Rule-as-Column");
        var table = Table(session);
        AssertSuccess(session.Execute(new DmnAddTableColumnCommand(table.Handle, kind, 1)));
        table = Table(session);
        var originalColumn = kind == DmnTableColumnKind.Output ? table.Outputs[0].Handle : table.Annotations[0].Handle;
        var originalCell = kind == DmnTableColumnKind.Output
            ? table.Rules[0].OutputEntries[0].Handle
            : table.Rules[0].AnnotationEntries[0].Handle;

        AssertSuccess(session.Execute(new DmnMoveTableColumnCommand(table.Handle, kind, originalColumn, 1)));

        table = Table(session);
        Assert.Equal(originalColumn, kind == DmnTableColumnKind.Output ? table.Outputs[1].Handle : table.Annotations[1].Handle);
        Assert.Equal(originalCell, kind == DmnTableColumnKind.Output
            ? table.Rules[0].OutputEntries[1].Handle
            : table.Rules[0].AnnotationEntries[1].Handle);
        Assert.Equal("Rule-as-Column", table.PreferredOrientation);
    }

    [Theory]
    [InlineData("UNIQUE")]
    [InlineData("FIRST")]
    [InlineData("PRIORITY")]
    [InlineData("ANY")]
    [InlineData("COLLECT")]
    [InlineData("RULE ORDER")]
    [InlineData("OUTPUT ORDER")]
    public void AllStandardHitPoliciesAreAuthorable(string policy)
    {
        using var session = CreateSession("Rule-as-Row");
        var table = Table(session);
        AssertSuccess(session.Execute(new DmnSetTablePolicyCommand(table.Handle, policy, null)));
        Assert.Equal(policy, Table(session).HitPolicy);
    }

    [Theory]
    [InlineData("SUM")]
    [InlineData("COUNT")]
    [InlineData("MIN")]
    [InlineData("MAX")]
    public void AllStandardCollectAggregationsAreAuthorable(string aggregation)
    {
        using var session = CreateSession("Rule-as-Row");
        var table = Table(session);
        AssertSuccess(session.Execute(new DmnSetTablePolicyCommand(table.Handle, "COLLECT", aggregation)));
        Assert.Equal(aggregation, Table(session).Aggregation);
    }

    private static DmnEditorSession CreateSession(string orientation)
    {
        var table = new DmnDecisionTable
        {
            PreferredOrientation = orientation,
            Inputs = [new DmnInputClause { InputExpression = new DmnLiteralExpression { Text = "x" } }],
            Outputs = [new DmnOutputClause { Name = "result" }],
            Annotations = [new DmnAnnotationClause { Name = "note" }],
            Rules =
            [
                new DmnDecisionRule
                {
                    InputEntries = [new DmnUnaryTests { Text = "-" }],
                    OutputEntries = [new DmnLiteralExpression { Text = "1" }],
                    AnnotationEntries = [new DmnRuleAnnotation { Text = "original" }],
                },
            ],
        };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [new DmnDecision { Name = "Decision", Logic = table }],
        };
        return new DmnEditorSession(document, "source");
    }

    private static DmnDecisionTable Table(DmnEditorSession session) =>
        Assert.IsType<DmnDecisionTable>(Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Logic);

    private static void AssertSuccess(DmnEditResult result) =>
        Assert.True(result.IsSuccess, $"{result.ErrorCode}: {result.Message} {string.Join("; ", result.Diagnostics.Select(static item => item.Message))}");
}
