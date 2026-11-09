using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DmnDecisionEditingTests
{
    [Fact]
    public void DecisionAndInputMetadataEditsPreserveUnrelatedFields()
    {
        var decision = new DmnDecision { Id = "decision", Name = "D", Logic = new DmnLiteralExpression { Text = "1" } };
        var input = new DmnInputData { Id = "input", Name = "Input" };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [decision, input],
        };
        using var session = new DmnEditorSession(document, "source");

        AssertSuccess(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Renamed")));
        AssertSuccess(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Label, "Decision label")));
        AssertSuccess(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Description, "Decision description")));
        AssertSuccess(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Question, "Which?")));
        AssertSuccess(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.AllowedAnswers, "Yes or no")));
        AssertSuccess(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.VariableName, "result")));
        AssertSuccess(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.VariableType, "string")));
        AssertSuccess(session.Execute(new DmnSetInputDataPropertyCommand(input.Handle, DmnInputDataProperty.Name, "Renamed input")));
        AssertSuccess(session.Execute(new DmnSetInputDataPropertyCommand(input.Handle, DmnInputDataProperty.Label, "Input label")));
        AssertSuccess(session.Execute(new DmnSetInputDataPropertyCommand(input.Handle, DmnInputDataProperty.Description, "Input description")));
        AssertSuccess(session.Execute(new DmnSetInputDataPropertyCommand(input.Handle, DmnInputDataProperty.VariableName, "amount")));
        AssertSuccess(session.Execute(new DmnSetInputDataPropertyCommand(input.Handle, DmnInputDataProperty.VariableType, "number")));

        var actualDecision = Assert.IsType<DmnDecision>(session.Document.DrgElements[0]);
        var actualInput = Assert.IsType<DmnInputData>(session.Document.DrgElements[1]);
        Assert.Equal("decision", actualDecision.Id);
        Assert.Equal("Renamed", actualDecision.Name);
        Assert.Equal("Decision label", actualDecision.Label);
        Assert.Equal("Decision description", actualDecision.Description);
        Assert.Equal("Which?", actualDecision.Question);
        Assert.Equal("Yes or no", actualDecision.AllowedAnswers);
        Assert.Equal("result", actualDecision.Variable!.Name);
        Assert.Equal("string", actualDecision.Variable.TypeRef);
        Assert.Same(decision.Logic, actualDecision.Logic);
        Assert.Equal("input", actualInput.Id);
        Assert.Equal("Renamed input", actualInput.Name);
        Assert.Equal("Input label", actualInput.Label);
        Assert.Equal("Input description", actualInput.Description);
        Assert.Equal("amount", actualInput.Variable!.Name);
        Assert.Equal("number", actualInput.Variable.TypeRef);
        Assert.Null(actualDecision.Variable.Id);
        Assert.Null(actualInput.Variable.Id);
    }

    [Fact]
    public void DecisionLogicReplacementRequiresExplicitIntentAndSupportsUndo()
    {
        var decision = new DmnDecision { Name = "D" };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [decision],
        };
        using var session = new DmnEditorSession(document, "source");

        AssertSuccess(session.Execute(new DmnSetDecisionLogicCommand(decision.Handle, DmnDecisionLogicKind.LiteralExpression)));
        Assert.Equal("DMN_LOGIC_EXISTS", session.Execute(new DmnSetDecisionLogicCommand(
            decision.Handle, DmnDecisionLogicKind.DecisionTable)).ErrorCode);
        AssertSuccess(session.Execute(new DmnSetDecisionLogicCommand(decision.Handle, DmnDecisionLogicKind.DecisionTable, true)));
        var table = Assert.IsType<DmnDecisionTable>(Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Logic);
        Assert.Single(table.Outputs);
        Assert.Null(table.Id);
        Assert.Null(table.Outputs[0].Id);
        AssertSuccess(session.Undo());
        Assert.IsType<DmnLiteralExpression>(Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Logic);
        AssertSuccess(session.Redo());
        AssertSuccess(session.Execute(new DmnSetDecisionLogicCommand(decision.Handle, DmnDecisionLogicKind.None, true)));
        Assert.Null(Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Logic);
    }

    [Fact]
    public void LiteralTextTypeAndLanguageRoundTripWithoutBpmnPrefix()
    {
        var literal = new DmnLiteralExpression { Text = "before" };
        var decision = new DmnDecision { Name = "D", Logic = literal };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [decision],
        };
        using var session = new DmnEditorSession(document, "source");

        AssertSuccess(session.Execute(new DmnSetExpressionPropertyCommand(literal.Handle, DmnExpressionProperty.Text, " if x then 1 else 2 ")));
        AssertSuccess(session.Execute(new DmnSetExpressionPropertyCommand(literal.Handle, DmnExpressionProperty.TypeRef, "number")));
        AssertSuccess(session.Execute(new DmnSetExpressionPropertyCommand(literal.Handle, DmnExpressionProperty.ExpressionLanguage, "urn:dialect")));

        var exported = DmnXmlWriter.Write(session.Document);
        Assert.True(exported.Success);
        var reread = DmnXmlReader.Read(exported.Bytes!.AsMemory()).Document;
        var actual = Assert.IsType<DmnLiteralExpression>(Assert.IsType<DmnDecision>(reread.DrgElements[0]).Logic);
        Assert.Equal(" if x then 1 else 2 ", actual.Text);
        Assert.Equal("number", actual.TypeRef);
        Assert.Equal("urn:dialect", actual.ExpressionLanguage);
    }

    [Fact]
    public void SupportedSubtreeEditKeepsOpaqueLogicVendorXmlAndCdataNotice()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <decision id="a" name="Editable"><literalExpression><text><![CDATA[x < 5]]></text></literalExpression></decision>
              <decision id="b" name="Opaque"><context><contextEntry><v:payload keep="yes"/></contextEntry></context></decision>
              <v:unrelated>retain &amp; preserve</v:unrelated>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var literal = Assert.IsType<DmnLiteralExpression>(decision.Logic);
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new DmnSetExpressionPropertyCommand(literal.Handle, DmnExpressionProperty.Text, "x > 5"));

        AssertSuccess(result);
        Assert.Contains(result.Diagnostics, item => item.Code == "DMN_EXPORT_TEXT_NORMALIZED");
        var xmlAfter = System.Text.Encoding.UTF8.GetString(DmnXmlWriter.Write(session.Document).Bytes!);
        Assert.Contains("<context><contextEntry><v:payload keep=\"yes\"/></contextEntry></context>", xmlAfter, StringComparison.Ordinal);
        Assert.Contains("<v:unrelated>retain &amp; preserve</v:unrelated>", xmlAfter, StringComparison.Ordinal);
        Assert.Contains("<text>x &gt; 5</text>", xmlAfter, StringComparison.Ordinal);
    }

    private static void AssertSuccess(DmnEditResult result) =>
        Assert.True(result.IsSuccess, $"{result.ErrorCode}: {result.Message} {string.Join("; ", result.Diagnostics.Select(static item => item.Message))}");
}
