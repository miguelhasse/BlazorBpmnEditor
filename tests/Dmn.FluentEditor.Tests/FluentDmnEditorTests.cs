using System.Globalization;
using System.Text;
using Bunit;
using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Tests;
using Hasseware.AspNetCore.Components.Dmn.Validation;
using Hasseware.FluentUI.AspNetCore.Components.Dmn;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.DmnEditor.Tests;

public sealed class FluentDmnEditorTests : BunitContext
{
    public FluentDmnEditorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupDmnComponents();
        Services.AddFluentUIComponents();
        Services.AddFluentDmnEditor();
    }

    [Fact]
    public void RegistrationDoesNotConfigureFluentForTheHost()
    {
        var services = new ServiceCollection();
        services.AddFluentDmnEditor();
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(LibraryConfiguration));
    }

    [Fact]
    public void PublicContractUsesCoreTypesAndNoOtherEditorKit()
    {
        var type = typeof(FluentDmnEditor);
        Assert.Equal(typeof(DmnEditorSession), type.GetProperty(nameof(FluentDmnEditor.Session))!.PropertyType);
        Assert.Equal(typeof(EventCallback<DmnExportResult>), type.GetProperty(nameof(FluentDmnEditor.XmlExported))!.PropertyType);
        Assert.Equal(typeof(EventCallback<DmnEditorSelection>), type.GetProperty(nameof(FluentDmnEditor.NavigationRequested))!.PropertyType);
        Assert.Equal(typeof(EventCallback<DmnEditResult>), type.GetProperty(nameof(FluentDmnEditor.EditRejected))!.PropertyType);
        var references = type.Assembly.GetReferencedAssemblies().Select(assembly => assembly.Name).ToArray();
        Assert.DoesNotContain(references, name => name is not null && name.Contains("Bpmn", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(references, name => name == "Hasseware.AspNetCore.Components.DmnEditor");
    }

    [Fact]
    public void FluentButtonsExposeRolesAndDisabledState()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_table");
        Assert.True(session.OpenLogic(decision.Handle));
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));
        var buttons = editor.FindAll("fluent-button");

        Assert.NotEmpty(buttons);
        Assert.Contains(buttons, button => button.HasAttribute("disabled"));
        Assert.All(buttons, button =>
        {
            Assert.Equal("button", button.GetAttribute("role"));
            Assert.Equal(button.HasAttribute("disabled"), button.GetAttribute("aria-disabled") == "true");
        });
    }

    [Fact]
    public async Task ReadOnlyStillAllowsNavigationAndLosslessExport()
    {
        var original = FixtureBytes("literal-and-vendor.dmn");
        using var session = new DmnEditorSession(DmnXmlReader.Read(original.AsMemory()).Document, "document");
        var decision = session.Document.DrgElements.OfType<DmnDecision>().First();
        DmnExportResult? exported = null;
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.ReadOnly, true)
            .Add(component => component.XmlExported, result => exported = result));

        Assert.True(editor.FindComponent<Hasseware.AspNetCore.Components.Dmn.DmnDiagram>().Instance.ReadOnly);
        Assert.NotEmpty(editor.FindAll("[data-dmn-action='undo'][disabled]"));
        Assert.NotEmpty(editor.FindAll("[data-dmn-action='import'][disabled]"));
        await editor.InvokeAsync(() => Assert.True(session.Select(new DmnEditorSelection(decision.Handle))));
        Assert.Equal(decision.Handle, session.Selection?.Element);
        await editor.Find("[data-dmn-action='export']").ClickAsync(new MouseEventArgs());
        Assert.True(exported?.Success);
        Assert.Equal(original, exported!.Bytes);
        Assert.Equal(0, session.Revision);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void EitherReadOnlySourceDisablesMutations(bool parameterReadOnly, bool sessionReadOnly)
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document", isReadOnly: sessionReadOnly);
        var decision = Decision(session, "decision_editable_literal");
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.ReadOnly, parameterReadOnly));

        Assert.Contains("Read-only", editor.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain(editor.FindComponents<FluentDmnField>(), field => !field.Instance.ReadOnly);
        Assert.Empty(editor.FindAll("[data-dmn-action='create-node']"));
        Assert.Equal(sessionReadOnly, session.IsReadOnly);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DisposedSessionRemainsSafeAcrossHostRenders(bool disposeBeforeMount)
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        if (disposeBeforeMount) session.Dispose();
        var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));
        if (!disposeBeforeMount) await editor.InvokeAsync(session.Dispose);

        editor.WaitForAssertion(() => Assert.Contains("The editing session has ended.", editor.Markup, StringComparison.Ordinal));
        editor.Render(parameters => parameters.Add(component => component.Style, "color: red"));
        Assert.False(editor.FindComponent<DmnHistoryShortcutScope>().Instance.Enabled);
        Assert.Empty(editor.FindAll("[data-dmn-action='undo']"));
        Assert.Contains("The editing session has ended.", editor.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LiteralEditUsesSharedHistoryAndReportsDocumentChanges()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_literal");
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.True(session.OpenLogic(decision.Handle));
        var notifications = new List<DmnDocument>();
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.DocumentChanged, document => notifications.Add(document)));
        var literal = Assert.IsType<DmnLiteralExpression>(decision.Logic);
        var field = Field(editor, literal.Handle, "Text");
        var input = field.FindComponent<FluentTextArea>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("\"after edit\""));
        await CommitAsync(field);

        Assert.Equal("\"after edit\"", Assert.IsType<DmnLiteralExpression>(Decision(session, "decision_editable_literal").Logic).Text);
        Assert.True(session.CanUndo);
        await editor.Find("[data-dmn-action='undo']").ClickAsync(new MouseEventArgs());
        Assert.Equal("\"before edit\"", Assert.IsType<DmnLiteralExpression>(Decision(session, "decision_editable_literal").Logic).Text);
        await editor.Find("[data-dmn-action='redo']").ClickAsync(new MouseEventArgs());
        Assert.Equal("\"after edit\"", Assert.IsType<DmnLiteralExpression>(Decision(session, "decision_editable_literal").Logic).Text);
        editor.WaitForAssertion(() => Assert.Equal(3, notifications.Count));
        var export = DmnXmlWriter.Write(session.Document);
        Assert.True(export.Success);
        var xml = Encoding.UTF8.GetString(export.Bytes!);
        Assert.Contains("v:contextSettings", xml, StringComparison.Ordinal);
        Assert.Contains("do not replace", xml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DraftRejectsSelectionRoundTripAndCannotOverwriteNewerState()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var first = Decision(session, "decision_editable_literal");
        var second = Decision(session, "decision_editable_table");
        Assert.True(session.Select(new DmnEditorSelection(first.Handle)));
        DmnEditResult? result = null;
        var field = Render<FluentDmnField>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.Label, "Name")
            .Add(component => component.Value, first.Name)
            .Add(component => component.Command, value => new DmnSetDecisionPropertyCommand(first.Handle, DmnDecisionProperty.Name, value))
            .Add(component => component.Result, value => result = value));
        var input = field.FindComponent<FluentTextInput>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("stale draft"));
        Assert.True(session.Select(new DmnEditorSelection(second.Handle)));
        Assert.True(session.Select(new DmnEditorSelection(first.Handle)));
        field.Render();
        Assert.Contains("draft is stale", field.Markup, StringComparison.OrdinalIgnoreCase);
        await CommitAsync(field);

        Assert.False(result?.IsSuccess);
        Assert.Equal("DMN_STALE_STATE", result?.ErrorCode);
        Assert.Equal(first.Name, Decision(session, "decision_editable_literal").Name);
        Assert.Equal(0, session.Revision);
    }

    [Fact]
    public async Task FieldDraftCannotBeAppliedAfterHostReadOnlyRoundTrip()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_literal");
        DmnEditResult? result = null;
        var field = Render<FluentDmnField>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.Label, "Name")
            .Add(component => component.Value, decision.Name)
            .Add(component => component.Command, value => new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, value))
            .Add(component => component.Result, value => result = value));
        var input = field.FindComponent<FluentTextInput>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("pending"));
        field.Render(parameters => parameters.Add(component => component.ReadOnly, true));
        Assert.Contains("draft is stale", field.Markup, StringComparison.OrdinalIgnoreCase);
        field.Render(parameters => parameters.Add(component => component.ReadOnly, false));
        await CommitAsync(field);
        Assert.Equal("DMN_STALE_STATE", result?.ErrorCode);
        Assert.Equal(decision.Name, Decision(session, "decision_editable_literal").Name);
    }

    [Fact]
    public async Task FieldCommitsOnBlurAndEscapeRestoresCurrentValue()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_literal");
        DmnEditResult? result = null;
        var field = Render<FluentDmnField>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.Label, "Name")
            .Add(component => component.Value, decision.Name)
            .Add(component => component.Command, value => new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, value))
            .Add(component => component.Result, value => result = value));
        Assert.Empty(field.FindAll("[data-dmn-action='apply-field'], [data-dmn-action='cancel-field']"));
        var input = field.FindComponent<FluentTextInput>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("discarded"));
        await field.Find("[aria-label='Name']").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });
        await CommitAsync(field);

        Assert.Null(result);
        Assert.Equal(decision.Name, input.Instance.Value);
        Assert.Equal(decision.Name, Decision(session, "decision_editable_literal").Name);

        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("Committed"));
        await CommitAsync(field);

        Assert.True(result?.IsSuccess);
        Assert.Equal("Committed", Decision(session, "decision_editable_literal").Name);
        Assert.True(session.CanUndo);
    }

    [Fact]
    public async Task FocusingAnOutdatedRenderedFieldDoesNotRebaseItsDraft()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_literal");
        DmnEditResult? rejected = null;
        var field = Render<FluentDmnField>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.Label, "Name")
            .Add(component => component.Value, decision.Name)
            .Add(component => component.Command, value => new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, value))
            .Add(component => component.Result, result => rejected = result));
        Assert.True(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Newer value")).IsSuccess);
        await field.Find("[aria-label='Name']").FocusInAsync(new FocusEventArgs());
        var input = field.FindComponent<FluentTextInput>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("Old view draft"));
        await CommitAsync(field);

        Assert.Equal("DMN_STALE_STATE", rejected?.ErrorCode);
        Assert.Equal("Newer value", Decision(session, "decision_editable_literal").Name);
    }

    [Fact]
    public async Task ExplicitEmptyTextIsDistinctFromMissingValue()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_literal");
        Assert.Null(decision.Label);
        var field = Render<FluentDmnField>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.Label, "Label")
            .Add(component => component.Value, decision.Label)
            .Add(component => component.Command, value => new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Label, value)));
        var input = field.FindComponent<FluentTextInput>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("temporary"));
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync(string.Empty));
        await CommitAsync(field);
        Assert.Equal(string.Empty, Decision(session, "decision_editable_literal").Label);
        Assert.True(session.CanUndo);
    }

    [Fact]
    public async Task TableCellsAndRulesUseCoreCommandsWithoutChangingOrientationOrOpaqueXml()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_table");
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.True(session.OpenLogic(decision.Handle));
        var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));
        var cell = table.Rules[0].OutputEntries[0];
        var field = Field(editor, cell.Handle, "Text");
        var input = field.FindComponent<FluentTextArea>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("\"updated\""));
        await CommitAsync(field);
        await editor.Find("[data-dmn-action='add-rule']").ClickAsync(new MouseEventArgs());

        var updated = Assert.IsType<DmnDecisionTable>(Decision(session, "decision_editable_table").Logic);
        Assert.Equal("\"updated\"", updated.Rules[0].OutputEntries[0].Text);
        Assert.Equal(2, updated.Rules.Length);
        Assert.Equal(table.PreferredOrientation, updated.PreferredOrientation);
        var xml = Encoding.UTF8.GetString(DmnXmlWriter.Write(session.Document).Bytes!);
        Assert.Contains("v:contextSettings", xml, StringComparison.Ordinal);
        Assert.Contains("Nested expressions and comments must survive", xml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TablePolicyAndColumnOperationsRespectSharedConstraints()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_table");
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.True(session.OpenLogic(decision.Handle));
        DmnEditResult? rejected = null;
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.EditRejected, result => rejected = result));
        var policy = Field(editor, table.Handle, "hit-policy");
        var policyInput = policy.FindComponent<FluentTextInput>();
        await policyInput.InvokeAsync(() => policyInput.Instance.ValueChanged.InvokeAsync("COLLECT"));
        await CommitAsync(policy);
        var aggregation = Field(editor, table.Handle, "aggregation");
        var aggregationInput = aggregation.FindComponent<FluentTextInput>();
        await aggregationInput.InvokeAsync(() => aggregationInput.Instance.ValueChanged.InvokeAsync("SUM"));
        await CommitAsync(aggregation);
        await editor.Find("[data-dmn-action='add-output']").ClickAsync(new MouseEventArgs());
        Assert.NotNull(rejected?.ErrorCode);
        Assert.Single(Assert.IsType<DmnDecisionTable>(Decision(session, "decision_editable_table").Logic).Outputs);

        await editor.Find("[data-dmn-action='add-input']").ClickAsync(new MouseEventArgs());
        await editor.Find("[aria-label='Move input 2 earlier']").ClickAsync(new MouseEventArgs());
        var changed = Assert.IsType<DmnDecisionTable>(Decision(session, "decision_editable_table").Logic);
        Assert.Equal(table.Inputs[0].Handle, changed.Inputs[1].Handle);
        Assert.Equal(table.Rules[0].InputEntries[0].Handle, changed.Rules[0].InputEntries[1].Handle);
        Assert.Equal("COLLECT", changed.HitPolicy);
        Assert.Equal("SUM", changed.Aggregation);
    }

    [Fact]
    public async Task RuleCellTypeAndLanguageRemainIndependentlyEditable()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_table");
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.True(session.OpenLogic(decision.Handle));
        var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));
        var input = table.Rules[0].InputEntries[0];
        var output = table.Rules[0].OutputEntries[0];
        await ApplyInputFieldAsync(editor, input.Handle, "TypeRef", "number");
        await ApplyInputFieldAsync(editor, input.Handle, "ExpressionLanguage", "urn:feel-input");
        await ApplyInputFieldAsync(editor, output.Handle, "TypeRef", "string");
        await ApplyInputFieldAsync(editor, output.Handle, "ExpressionLanguage", "urn:feel-output");

        var changed = Assert.IsType<DmnDecisionTable>(Decision(session, "decision_editable_table").Logic);
        Assert.Equal("number", changed.Rules[0].InputEntries[0].TypeRef);
        Assert.Equal("urn:feel-input", changed.Rules[0].InputEntries[0].ExpressionLanguage);
        Assert.Equal("string", changed.Rules[0].OutputEntries[0].TypeRef);
        Assert.Equal("urn:feel-output", changed.Rules[0].OutputEntries[0].ExpressionLanguage);
    }

    [Theory]
    [InlineData("decision_context", "cannot be edited here")]
    [InlineData("decision_imported_values", "Imported values")]
    public void UnsupportedLogicIsVisibleButCannotBeReplaced(string decisionId, string message)
    {
        var original = FixtureBytes("preserved-expressions.dmn");
        using var session = new DmnEditorSession(DmnXmlReader.Read(original.AsMemory()).Document, "document");
        var decision = Decision(session, decisionId);
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.True(session.OpenLogic(decision.Handle));
        var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));

        Assert.Contains(message, editor.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(editor.FindAll($"[data-dmn-logic-view='{decision.Handle}']"));
        Assert.Empty(editor.FindAll("[data-dmn-action='replace-table']"));
        Assert.Empty(editor.FindAll("[data-dmn-action='replace-literal']"));
        Assert.Equal(original, DmnXmlWriter.Write(session.Document).Bytes);
    }

    [Fact]
    public async Task BusinessKnowledgeLogicAndRootOpaqueContentStayReadOnly()
    {
        var original = FixtureBytes("drd-multiple-diagrams.dmn");
        using var session = new DmnEditorSession(DmnXmlReader.Read(original.AsMemory()).Document, "document");
        var baseline = session.Document;
        var model = session.Document.DrgElements.OfType<DmnBusinessKnowledgeModel>().Single(item => item.Id == "bkm_policy");
        Assert.True(session.Select(new DmnEditorSelection(model.Handle)));
        var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));
        Assert.Contains("encapsulatedLogic", editor.Find("pre").TextContent, StringComparison.Ordinal);
        Assert.Empty(editor.FindAll("[data-dmn-action='create-literal']"));
        await editor.InvokeAsync(() => Assert.True(session.Select(new DmnEditorSelection())));
        Assert.Contains("itemDefinition", editor.Markup, StringComparison.Ordinal);
        Assert.Same(baseline, session.Document);
    }

    [Fact]
    public async Task BuiltInValidationShowsUncheckedChecksAndMarksOldReportStale()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.ValidateOnChange, false));
        Assert.Contains("Not validated yet", editor.Find("[data-dmn-validation]").TextContent, StringComparison.OrdinalIgnoreCase);
        await editor.Find("[data-dmn-action='validate']").ClickAsync(new MouseEventArgs());
        var validation = editor.Find("[data-dmn-validation]").TextContent;
        Assert.Contains("did not complete", validation, StringComparison.Ordinal);

        var decision = Decision(session, "decision_editable_literal");
        var result = session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Renamed"));
        Assert.True(result.IsSuccess);
        editor.WaitForAssertion(() => Assert.Contains("validate again", editor.Find("[data-dmn-validation]").TextContent, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task BuiltInValidationRunsOnLoadAndAfterEveryChange()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));

        editor.WaitForAssertion(() => Assert.Contains("did not complete", editor.Find("[data-dmn-validation]").TextContent, StringComparison.Ordinal));
        Assert.DoesNotContain("Not validated yet", editor.Find("[data-dmn-validation]").TextContent, StringComparison.OrdinalIgnoreCase);

        var decision = Decision(session, "decision_editable_literal");
        await editor.InvokeAsync(() => session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Renamed")));

        editor.WaitForAssertion(() =>
        {
            var validation = editor.Find("[data-dmn-validation]").TextContent;
            Assert.DoesNotContain("validate again", validation, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("did not complete", validation, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task ValidationDiscardsResultsWhenSessionChangesDuringAwait()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var validator = new DelayedValidator();
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.ExpressionValidator, validator)
            .Add(component => component.ValidateOnChange, false));

        var validating = editor.Find("[data-dmn-action='validate']").ClickAsync(new MouseEventArgs());
        await validator.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        var decision = Decision(session, "decision_editable_literal");
        Assert.True(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "New name")).IsSuccess);
        validator.Release.SetResult();
        await validating;

        Assert.Contains("DMN_STALE_STATE", editor.Find(".dmn-editor__notices [role='alert']").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Not validated yet", editor.Find("[data-dmn-validation]").TextContent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HostDiagnosticsShowFailedChecksAndNavigateKnownSemanticHandles()
    {
        using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
        var decision = Decision(session, "decision_editable_literal");
        var report = new DmnValidationReport(
            [new("schema", DmnValidationCheckStatus.Failed, Detail: "schema unavailable"),
             new("expressions", DmnValidationCheckStatus.NotChecked)],
            [new DmnDiagnostic("TEST_FAILURE", Hasseware.AspNetCore.Components.Dmn.Validation.DmnDiagnosticSeverity.Error, "Example error")
             {
                 ElementHandle = decision.Handle.ToString(),
                 ElementId = decision.Id,
                 Property = "name",
                 LineNumber = 12,
             }]);
        DmnEditorSelection? navigated = null;
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.ValidationReport, report)
            .Add(component => component.NavigationRequested, selection => navigated = selection));
        var diagnostics = editor.Find("[data-dmn-validation]").TextContent;
        Assert.Contains("did not complete", diagnostics, StringComparison.Ordinal);
        Assert.Contains("TEST_FAILURE", diagnostics, StringComparison.Ordinal);
        Assert.Contains("Line 12", editor.Find("[data-dmn-action='open-diagnostic']").GetAttribute("title"), StringComparison.Ordinal);
        await editor.Find("[data-dmn-action='open-diagnostic']").ClickAsync(new MouseEventArgs());
        Assert.Equal(decision.Handle, navigated?.Element);
    }

    [Fact]
    public async Task DiagramKeyboardRequestsSelectInspectAndRespectReadOnly()
    {
        using var session = new DmnEditorSession(Fixture("drd-multiple-diagrams.dmn"), "document");
        var decision = Decision(session, "decision_prior");
        DmnEditorSelection? navigated = null;
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.NavigationRequested, selection => navigated = selection));
        var shape = editor.Find("[data-dmn-semantic-id='decision_prior']");
        await shape.TriggerEventAsync("ondmndiagramkeydown", new KeyboardEventArgs { Key = "F2" });
        Assert.Equal(decision.Handle, session.Selection?.Element);
        shape = editor.Find("[data-dmn-semantic-id='decision_prior']");
        await shape.TriggerEventAsync("ondmndiagramkeydown", new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(decision.Handle, navigated?.Element);

        editor.Render(parameters => parameters.Add(component => component.ReadOnly, true));
        shape = editor.Find("[data-dmn-semantic-id='decision_prior']");
        await shape.TriggerEventAsync("ondmndiagramkeydown", new KeyboardEventArgs { Key = "Delete" });
        Assert.Equal(0, session.Revision);
        Assert.NotNull(Decision(session, "decision_prior"));
    }

    [Fact]
    public async Task ScopedHistoryShortcutsAffectOnlyTheirOwningWritableSession()
    {
        using var first = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "first");
        using var second = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "second");
        var firstDecision = Decision(first, "decision_editable_literal");
        var secondDecision = Decision(second, "decision_editable_literal");
        Assert.True(first.Execute(new DmnSetDecisionPropertyCommand(firstDecision.Handle, DmnDecisionProperty.Name, "First change")).IsSuccess);
        Assert.True(second.Execute(new DmnSetDecisionPropertyCommand(secondDecision.Handle, DmnDecisionProperty.Name, "Second change")).IsSuccess);
        var firstEditor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, first));
        var secondEditor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, second));
        var firstScope = firstEditor.Find("[data-dmn-history-scope]");
        var firstScopeId = firstScope.GetAttribute("data-dmn-history-scope")!;

        await firstScope.TriggerEventAsync("ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = firstScopeId, Key = "z", CtrlKey = true });
        Assert.Equal(firstDecision.Name, Decision(first, "decision_editable_literal").Name);
        Assert.Equal("Second change", Decision(second, "decision_editable_literal").Name);
        var emptyHistoryVersion = first.StateVersion;
        await firstScope.TriggerEventAsync("ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = firstScopeId, Key = "z", CtrlKey = true });
        Assert.Equal(emptyHistoryVersion, first.StateVersion);
        await firstScope.TriggerEventAsync("ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = firstScopeId, Key = "Z", MetaKey = true, ShiftKey = true });
        Assert.Equal("First change", Decision(first, "decision_editable_literal").Name);
        await firstScope.TriggerEventAsync("ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = firstScopeId, Key = "z", CtrlKey = true });
        await firstScope.TriggerEventAsync("ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = firstScopeId, Key = "y", CtrlKey = true });
        Assert.Equal("First change", Decision(first, "decision_editable_literal").Name);
        await firstScope.TriggerEventAsync("ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = firstScopeId, Key = "z", CtrlKey = true, AltKey = true });
        Assert.Equal("First change", Decision(first, "decision_editable_literal").Name);

        secondEditor.Render(parameters => parameters.Add(component => component.ReadOnly, true));
        Assert.False(secondEditor.FindComponent<DmnHistoryShortcutScope>().Instance.Enabled);
        var secondScope = secondEditor.Find("[data-dmn-history-scope]");
        var secondScopeId = secondScope.GetAttribute("data-dmn-history-scope")!;
        await secondScope.TriggerEventAsync("ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = secondScopeId, Key = "z", CtrlKey = true });
        Assert.Equal("Second change", Decision(second, "decision_editable_literal").Name);
        secondEditor.Render(parameters => parameters.Add(component => component.ReadOnly, false));
        await secondEditor.InvokeAsync(() => second.SetReadOnly(true));
        Assert.False(secondEditor.FindComponent<DmnHistoryShortcutScope>().Instance.Enabled);
        await secondScope.TriggerEventAsync("ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = secondScopeId, Key = "z", CtrlKey = true });
        Assert.Equal("Second change", Decision(second, "decision_editable_literal").Name);
    }

    [Fact]
    public async Task KeyboardDeleteRequiresConfirmationAndRestoresFocus()
    {
        using var session = new DmnEditorSession(Fixture("empty.dmn"), "document");
        var diagram = new Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram { Id = "diagram" };
        var decision = new DmnDecision { Id = "unreferenced", Name = "Unreferenced" };
        var shape = new DmnShape { Id = "shape", Bounds = new DmnBounds { X = 1, Y = 2, Width = 100, Height = 50 } };
        Assert.True(session.Execute(new DmnDiagramCreateCommand(diagram)).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramCreateNodeCommand(decision, diagram.Handle, shape)).IsSuccess);
        var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));
        var before = session.Revision;
        await editor.Find("[data-dmn-semantic-id='unreferenced']").TriggerEventAsync("ondmndiagramkeydown", new KeyboardEventArgs { Key = "Delete" });
        Assert.Equal(before, session.Revision);
        Assert.Contains("Deleting", editor.Find("[data-dmn-delete-confirmation]").TextContent, StringComparison.Ordinal);
        var focusCalls = JSInterop.Invocations.Count(invocation => invocation.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase));
        await editor.Find("[data-dmn-action='confirm-keyboard-delete']").ClickAsync(new MouseEventArgs());
        Assert.DoesNotContain(session.Document.DrgElements, element => element.Handle == decision.Handle);
        editor.WaitForAssertion(() => Assert.True(JSInterop.Invocations.Count(invocation => invocation.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase)) > focusCalls));
    }

    [Fact]
    public async Task KeyboardDeleteConfirmationCannotSurviveReadOnlyRoundTrip()
    {
        using var session = new DmnEditorSession(Fixture("drd-multiple-diagrams.dmn"), "document");
        DmnEditResult? rejected = null;
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.EditRejected, result => rejected = result));
        await editor.Find("[data-dmn-semantic-id='decision_prior']").TriggerEventAsync("ondmndiagramkeydown", new KeyboardEventArgs { Key = "Delete" });
        editor.Render(parameters => parameters.Add(component => component.ReadOnly, true));
        Assert.NotEmpty(editor.FindAll("[data-dmn-action='confirm-keyboard-delete'][disabled]"));
        editor.Render(parameters => parameters.Add(component => component.ReadOnly, false));
        await editor.Find("[data-dmn-action='confirm-keyboard-delete']").ClickAsync(new MouseEventArgs());
        Assert.Equal("DMN_STALE_STATE", rejected?.ErrorCode);
        Assert.NotNull(Decision(session, "decision_prior"));
        await editor.Find("[data-dmn-action='cancel-keyboard-delete']").ClickAsync(new MouseEventArgs());
        Assert.Empty(editor.FindAll("[data-dmn-delete-confirmation]"));
    }

    [Fact]
    public async Task DocumentPropertiesCanBeReopenedAndEditedWithoutChangingNamespace()
    {
        using var session = new DmnEditorSession(Fixture("literal-and-vendor.dmn"), "document");
        var decision = session.Document.DrgElements.OfType<DmnDecision>().First();
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));
        await editor.InvokeAsync(() => Assert.True(session.Select(new DmnEditorSelection())));
        var definitions = session.Document.Definitions;
        var field = Field(editor, definitions.Handle, "Name");
        var input = field.FindComponent<FluentTextInput>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("Updated model"));
        await CommitAsync(field);

        Assert.Equal("Updated model", session.Document.Definitions.Name);
        Assert.Equal(definitions.Namespace, session.Document.Definitions.Namespace);
        Assert.DoesNotContain(editor.FindComponents<FluentDmnField>(), component => component.Instance.Label == "Model namespace");
        Assert.True(session.Undo().IsSuccess);
        Assert.Equal(definitions.Name, session.Document.Definitions.Name);
        Assert.Contains("v:metadata", Encoding.UTF8.GetString(DmnXmlWriter.Write(session.Document).Bytes!), StringComparison.Ordinal);
    }

    [Fact]
    public async Task HostExportCallbackExceptionIsVisible()
    {
        using var session = new DmnEditorSession(Fixture("empty.dmn"), "document");
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.XmlExported, (DmnExportResult _) => Task.FromException(new InvalidOperationException("save failed"))));
        await editor.Find("[data-dmn-action='export']").ClickAsync(new MouseEventArgs());
        Assert.Contains("save failed", editor.Find(".dmn-editor__notices [role='alert']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportFailureReachesHostAndIsVisible()
    {
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "\u0001", Namespace = "urn:invalid" },
        };
        using var session = new DmnEditorSession(document, "document");
        DmnExportResult? result = null;
        var editor = Render<FluentDmnEditor>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.XmlExported, exported => result = exported));
        await editor.Find("[data-dmn-action='export']").ClickAsync(new MouseEventArgs());

        Assert.False(result?.Success);
        Assert.NotEmpty(result!.Diagnostics);
        Assert.NotEmpty(editor.FindAll(".dmn-editor__notices [role='alert']"));
    }

    [Fact]
    public void CommonCellSelectorsHaveGermanAccessibleLabels()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
            using var session = new DmnEditorSession(Fixture("preserved-expressions.dmn"), "document");
            var decision = Decision(session, "decision_editable_table");
            var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
            Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
            Assert.True(session.OpenLogic(decision.Handle));
            var editor = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, session));
            var rule = table.Rules[0];
            var input = editor.Find($"[data-dmn-cell-kind='input'][data-dmn-rule='{rule.Handle}'][data-dmn-column='0']");
            var output = editor.Find($"[data-dmn-cell-kind='output'][data-dmn-rule='{rule.Handle}'][data-dmn-column='0']");
            Assert.Contains("Regel 1, Eingabe 1", input.TextContent, StringComparison.Ordinal);
            Assert.Contains("Typreferenz, Regel 1, Eingabe 1", input.TextContent, StringComparison.Ordinal);
            Assert.Contains("Ausdruckssprache, Regel 1, Eingabe 1", input.TextContent, StringComparison.Ordinal);
            Assert.Contains("Regel 1, Ausgabe 1", output.TextContent, StringComparison.Ordinal);
            Assert.NotEmpty(input.QuerySelectorAll("label[data-dmn-text-entry]"));
            Assert.NotEmpty(output.QuerySelectorAll("label[data-dmn-text-entry]"));
            Assert.NotEmpty(editor.FindAll("[data-dmn-action='add-input']"));
            Assert.NotEmpty(editor.FindAll("[data-dmn-action='add-rule']"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    private static DmnDocument Fixture(string name) => DmnXmlReader.Read(FixtureBytes(name).AsMemory()).Document;
    private static byte[] FixtureBytes(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
    private static DmnDecision Decision(DmnEditorSession session, string id) =>
        session.Document.DrgElements.OfType<DmnDecision>().Single(decision => decision.Id == id);

    private static IRenderedComponent<FluentDmnField> Field(IRenderedComponent<FluentDmnEditor> editor, DmnElementHandle handle, string property) =>
        editor.FindComponents<FluentDmnField>().Single(field => field.Instance.Identifier == $"{handle}:{property}");

    private static Task CommitAsync(IRenderedComponent<FluentDmnField> field)
    {
        var areas = field.FindComponents<FluentTextArea>();
        if (areas.Count > 0)
        {
            return areas[0].InvokeAsync(() => areas[0].Instance.OnFocusOut.InvokeAsync(new FocusEventArgs()));
        }

        var input = field.FindComponent<FluentTextInput>();
        return input.InvokeAsync(() => input.Instance.OnFocusOut.InvokeAsync(new FocusEventArgs()));
    }

    private static async Task ApplyInputFieldAsync(IRenderedComponent<FluentDmnEditor> editor, DmnElementHandle handle, string property, string value)
    {
        var field = Field(editor, handle, property);
        var input = field.FindComponent<FluentTextInput>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync(value));
        await CommitAsync(field);
    }

    private sealed class DelayedValidator : IDmnExpressionValidator
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask<DmnExpressionValidationResult> ValidateAsync(
            DmnExpressionValidationRequest request, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return new DmnExpressionValidationResult(DmnExpressionValidationStatus.Valid, []) { Profile = "test" };
        }
    }
}
