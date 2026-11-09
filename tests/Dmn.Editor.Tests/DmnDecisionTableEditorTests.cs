using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editor;

public sealed class DmnDecisionTableEditorTests : BunitContext
{
    public DmnDecisionTableEditorTests()
    {
        Services.AddDmnEditor();
        JSInterop.SetupDmnComponents();
    }

    [Fact]
    public void EditsCellsPoliciesAndPreservesOriginalOrientation()
    {
        using var session = TableSession();
        SelectDecision(session);
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        Edit(editor, "Rule 1, input 1", ">= 18");
        Edit(editor, "Rule 1, output 1", "\"adult\"");
        Edit(editor, "Rule 1, annotation 1", "verified");
        Edit(editor, "Hit policy", "COLLECT");
        Edit(editor, "Collect aggregation", "SUM");

        var table = CurrentTable(session);
        Assert.Equal(">= 18", table.Rules[0].InputEntries[0].Text);
        Assert.Equal("\"adult\"", table.Rules[0].OutputEntries[0].Text);
        Assert.Equal("verified", table.Rules[0].AnnotationEntries[0].Text);
        Assert.Equal("COLLECT", table.HitPolicy);
        Assert.Equal("SUM", table.Aggregation);
        Assert.Equal("CrossTable", table.PreferredOrientation);
        Assert.Contains("orientation is not changed", editor.Find(".dmn-editor__table").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void CellExpressionTypeAndLanguageAreEditableAndUndoable()
    {
        using var session = TableSession();
        SelectDecision(session);
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        Edit(editor, "Type reference, Rule 1, input 1", "number");
        Edit(editor, "Expression language, Rule 1, input 1", "urn:feel-input");
        Edit(editor, "Type reference, Rule 1, output 1", "string");
        Edit(editor, "Expression language, Rule 1, output 1", "urn:feel-output");

        var rule = CurrentTable(session).Rules[0];
        Assert.Equal("number", rule.InputEntries[0].TypeRef);
        Assert.Equal("urn:feel-input", rule.InputEntries[0].ExpressionLanguage);
        Assert.Equal("string", rule.OutputEntries[0].TypeRef);
        Assert.Equal("urn:feel-output", rule.OutputEntries[0].ExpressionLanguage);
        Button(editor, "Undo").Click();
        Assert.Null(CurrentTable(session).Rules[0].OutputEntries[0].ExpressionLanguage);
    }

    [Fact]
    public void CommonCellSelectorsAndGermanLabelsAreAvailable()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            using var session = TableSession();
            SelectDecision(session);
            var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));
            var rule = CurrentTable(session).Rules[0];

            foreach (var kind in new[] { "input", "output", "annotation" })
            {
                Assert.NotNull(editor.Find($"[data-dmn-cell-kind='{kind}'][data-dmn-rule='{rule.Handle}'][data-dmn-column='0']"));
            }

            Assert.NotNull(Control(editor, "Regel 1, Eingabe 1"));
            Assert.NotNull(Control(editor, "Typreferenz, Regel 1, Eingabe 1"));
            Assert.NotNull(Control(editor, "Ausdruckssprache, Regel 1, Ausgabe 1"));
            Assert.NotNull(Control(editor, "Regel 1, Anmerkung 1"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public void AddsMovesAndRemovesRowsAndColumnsThroughHistory()
    {
        using var session = TableSession();
        SelectDecision(session);
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        Button(editor, "Add input column").Click();
        Button(editor, "Add rule").Click();
        Assert.Equal(2, CurrentTable(session).Inputs.Length);
        Assert.Equal(2, CurrentTable(session).Rules.Length);
        Assert.All(CurrentTable(session).Rules, rule => Assert.Equal(2, rule.InputEntries.Length));

        Edit(editor, "Rule 2, input 1", "new row");
        Button(editor, "Move rule 2 up").Click();
        Assert.Equal("new row", CurrentTable(session).Rules[0].InputEntries[0].Text);
        Button(editor, "Remove Input 2").Click();
        Assert.Single(CurrentTable(session).Inputs);
        Assert.All(CurrentTable(session).Rules, rule => Assert.Single(rule.InputEntries));

        Button(editor, "Undo").Click();
        Assert.Equal(2, CurrentTable(session).Inputs.Length);
        Button(editor, "Redo").Click();
        Assert.Single(CurrentTable(session).Inputs);
    }

    [Fact]
    public void InvalidPolicyIsRefusedAndReported()
    {
        using var session = TableSession();
        SelectDecision(session);
        DmnEditResult? rejected = null;
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.EditRejected, result => rejected = result));

        Edit(editor, "Hit policy", "NOT A POLICY");

        Assert.Equal("UNIQUE", CurrentTable(session).HitPolicy);
        Assert.Equal("DMN_HIT_POLICY_INVALID", rejected?.ErrorCode);
        Assert.Contains("DMN_HIT_POLICY_INVALID", editor.Find("[role='alert']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CellDraftCannotOverwriteAConcurrentSessionEdit()
    {
        using var session = TableSession();
        SelectDecision(session);
        DmnEditResult? rejected = null;
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.EditRejected, result => rejected = result));
        var input = Control(editor, "Rule 1, input 1");
        input.Focus();
        input.Input("stale value");
        var cell = CurrentTable(session).Rules[0].InputEntries[0];

        await editor.InvokeAsync(() => session.Execute(new DmnSetExpressionPropertyCommand(
            cell.Handle, DmnExpressionProperty.Text, "external value")));
        Control(editor, "Rule 1, input 1").Change("stale value");

        Assert.Equal("external value", CurrentTable(session).Rules[0].InputEntries[0].Text);
        Assert.Equal("DMN_STALE_STATE", rejected?.ErrorCode);
    }

    [Fact]
    public void MalformedImportedDimensionsAreReportedWithoutDiscardingExtraCells()
    {
        using var session = TableSession(malformed: true);
        SelectDecision(session);
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        Assert.Contains("Missing cell in imported table", editor.Markup, StringComparison.Ordinal);
        Assert.Contains("extra cells", editor.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("extra value", editor.Markup, StringComparison.Ordinal);
        Button(editor, "Add input column").Click();

        Assert.Single(CurrentTable(session).Inputs);
        Assert.Contains("DMN_TABLE", editor.Find("[role='alert']").TextContent, StringComparison.Ordinal);
        Assert.Equal("extra value", CurrentTable(session).Rules[0].OutputEntries[1].Text);
    }

    [Fact]
    public void ImportedValuesAreNotPresentedAsEditableText()
    {
        using var session = TableSession(importedValues: true);
        SelectDecision(session);
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        Assert.True(Control(editor, "Rule 1, output 1").HasAttribute("readonly"));
        Assert.True(Control(editor, "Type reference, Rule 1, output 1").HasAttribute("readonly"));
        Assert.True(Control(editor, "Expression language, Rule 1, output 1").HasAttribute("readonly"));
        Assert.Contains("Imported values are preserved read-only", editor.Find(".dmn-editor__table").TextContent, StringComparison.Ordinal);
        Assert.Contains("<importedValues", editor.Find(".dmn-editor__table pre").TextContent, StringComparison.Ordinal);
    }

    private static DmnEditorSession TableSession(bool malformed = false, bool importedValues = false)
    {
        var output = importedValues
            ? new DmnLiteralExpression
            {
                ImportedValues = new DmnOpaqueElement
                {
                    LocalName = "importedValues",
                    NamespaceUri = "https://www.omg.org/spec/DMN/20240513/MODEL/",
                    SourceXml = "<importedValues xmlns=\"https://www.omg.org/spec/DMN/20240513/MODEL/\" />",
                },
            }
            : new DmnLiteralExpression { Text = "\"minor\"" };
        var rule = new DmnDecisionRule
        {
            InputEntries = malformed ? [] : [new DmnUnaryTests { Text = "< 18" }],
            OutputEntries = malformed ? [output, new DmnLiteralExpression { Text = "extra value" }] : [output],
            AnnotationEntries = [new DmnRuleAnnotation { Text = "note" }],
        };
        var table = new DmnDecisionTable
        {
            Id = "table",
            HitPolicy = "UNIQUE",
            PreferredOrientation = "CrossTable",
            Inputs = [new DmnInputClause { Label = "Age", InputExpression = new DmnLiteralExpression { Text = "age" } }],
            Outputs = [new DmnOutputClause { Name = "result" }],
            Annotations = [new DmnAnnotationClause { Name = "Note" }],
            Rules = [rule],
        };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Id = "definitions", Name = "Example", Namespace = "urn:example" },
            DrgElements = [new DmnDecision { Id = "decision", Name = "Eligibility", Logic = table }],
        };
        return new DmnEditorSession(document, "table-source");
    }

    private static void SelectDecision(DmnEditorSession session)
    {
        Assert.True(session.Select(new DmnEditorSelection(session.Document.DrgElements[0].Handle)));
        Assert.True(session.OpenLogic(session.Document.DrgElements[0].Handle));
    }

    private static DmnDecisionTable CurrentTable(DmnEditorSession session) =>
        Assert.IsType<DmnDecisionTable>(Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Logic);

    private static void Edit(IRenderedComponent<DmnEditor> editor, string label, string value)
    {
        var control = Control(editor, label);
        control.Focus();
        control.Input(value);
        control.Change(value);
    }

    private static IElement Control(IRenderedComponent<DmnEditor> editor, string label) =>
        editor.FindAll(".dmn-editor__table label")
            .First(item => item.QuerySelector("span")?.TextContent == label)
            .QuerySelector("input, textarea, select")!;

    private static IElement Button(IRenderedComponent<DmnEditor> editor, string text) =>
        editor.FindAll("button").First(item => item.TextContent.Trim() == text);
}
