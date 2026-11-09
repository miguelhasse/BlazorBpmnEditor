using AngleSharp.Dom;
using Bunit;
using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Resources;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Tests;
using Hasseware.AspNetCore.Components.Dmn.Validation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using DmnDiagnosticSeverity = Hasseware.AspNetCore.Components.Dmn.Validation.DmnDiagnosticSeverity;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editor;

public sealed class DmnEditorTests : BunitContext
{
    private const string Properties = "[data-dmn-properties]";
    private const string Logic = "[data-dmn-logic-view]";

    public DmnEditorTests()
    {
        Services.AddDmnEditor();
        JSInterop.SetupDmnComponents();
    }

    [Fact]
    public void LiteralExpressionOpensInTheCanvasRegionWithNativeControls()
    {
        using var session = LiteralSession();
        var decision = Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements));
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        Assert.Empty(editor.FindAll(Logic));
        editor.Find("[data-dmn-action='open-logic']").Click();

        Assert.Equal("1 + 1", Control(editor, "Expression", Logic).GetAttribute("value"));
        Assert.Equal("textarea", Control(editor, "Expression", Logic).LocalName);
        Assert.Contains("Original", editor.Find(".dmn-logic__breadcrumb [aria-current='page']").TextContent, StringComparison.Ordinal);
        Assert.Empty(editor.FindComponents<DmnJointDiagram>());
    }

    [Fact]
    public void AlreadyDisposedSessionRendersUnavailableState()
    {
        var session = LiteralSession();
        session.Dispose();

        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        Assert.Contains("session has ended", editor.Find("[role='alert']").TextContent, StringComparison.Ordinal);
        Assert.Empty(editor.FindAll("[data-dmn-action='undo']"));
    }

    [Fact]
    public async Task DisposedSessionRemainsUnavailableAfterParentRerender()
    {
        using var session = LiteralSession();
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        await editor.InvokeAsync(session.Dispose);
        editor.Render(parameters => parameters.Add(item => item.Session, session));

        Assert.Contains("session has ended", editor.Find("[role='alert']").TextContent, StringComparison.Ordinal);
        Assert.Empty(editor.FindAll("[data-dmn-action='undo']"));
    }

    [Fact]
    public void StandaloneEditorPartsDoNotOfferMutationsForDisposedSession()
    {
        var session = LiteralSession();
        session.Dispose();

        var field = Render<DmnEditorField>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.Label, "Name")
            .Add(item => item.Value, "Original"));
        var table = Render<DmnDecisionTableEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.Table, new DmnDecisionTable()));

        Assert.True(field.Find("input").HasAttribute("readonly"));
        Assert.Equal("Original", field.Find("input").GetAttribute("value"));
        Assert.Empty(table.FindAll("button"));
    }

    [Fact]
    public void EditingLiteralExpressionAndUndoUsesSharedHistory()
    {
        using var session = LiteralSession();
        var decision = Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements));
        Assert.True(session.OpenLogic(decision.Handle));
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        var expression = Control(editor, "Expression", Logic);
        expression.Focus();
        expression.Input("salary * 2");
        expression.Change("salary * 2");

        Assert.Equal("salary * 2", Literal(session).Text);
        Assert.True(session.CanUndo);
        editor.Find("[data-dmn-action='undo']").Click();
        Assert.Equal("1 + 1", Literal(session).Text);
        editor.Find("[data-dmn-action='redo']").Click();
        Assert.Equal("salary * 2", Literal(session).Text);
        Assert.NotEmpty(editor.FindAll(Logic));
    }

    [Fact]
    public void ScopedHistoryShortcutsChangeOnlyFocusedWritableSession()
    {
        using var first = LiteralSession();
        using var second = LiteralSession();
        var firstDecision = first.Document.DrgElements[0];
        var secondDecision = second.Document.DrgElements[0];
        first.Execute(new DmnSetDecisionPropertyCommand(firstDecision.Handle, DmnDecisionProperty.Name, "First"));
        second.Execute(new DmnSetDecisionPropertyCommand(secondDecision.Handle, DmnDecisionProperty.Name, "Second"));
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, first));
        _ = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, second));
        var scopeId = editor.Find("[data-dmn-history-scope]").GetAttribute("data-dmn-history-scope")!;

        editor.Find("[data-dmn-history-scope]").TriggerEvent(
            "ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = scopeId, Key = "z", CtrlKey = true });
        Assert.Equal("Original", Assert.IsType<DmnDecision>(first.Document.DrgElements[0]).Name);
        Assert.Equal("Second", Assert.IsType<DmnDecision>(second.Document.DrgElements[0]).Name);

        editor.Find("[data-dmn-history-scope]").TriggerEvent(
            "ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = scopeId, Key = "z", MetaKey = true, ShiftKey = true });
        Assert.Equal("First", Assert.IsType<DmnDecision>(first.Document.DrgElements[0]).Name);

        editor.Render(parameters => parameters.Add(item => item.ReadOnly, true));
        editor.Find("[data-dmn-history-scope]").TriggerEvent(
            "ondmndiagramhistory", new DmnHistoryShortcutEventArgs { ScopeId = scopeId, Key = "z", CtrlKey = true });
        Assert.Equal("First", Assert.IsType<DmnDecision>(first.Document.DrgElements[0]).Name);
        Assert.Equal("Second", Assert.IsType<DmnDecision>(second.Document.DrgElements[0]).Name);
    }

    [Fact]
    public void EscapeDiscardsFieldDraftAndChangeCommitsUndoably()
    {
        using var session = LiteralSession();
        var decision = Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements));
        session.Select(new DmnEditorSelection(decision.Handle));
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        var name = Control(editor, "Name");
        name.Focus();
        name.Input("discarded");
        name.KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.Equal("Original", Control(editor, "Name").GetAttribute("value"));
        Control(editor, "Name").Change("discarded");
        Assert.Equal("Original", Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Name);

        Control(editor, "Name").Focus();
        Control(editor, "Name").Change("Committed");
        Assert.Equal("Committed", Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Name);
        Assert.True(session.CanUndo);
    }

    [Fact]
    public async Task StaleDraftIsWarnedAndRejectedWithoutOverwritingExternalEdit()
    {
        using var session = LiteralSession();
        var decision = Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements));
        session.Select(new DmnEditorSelection(decision.Handle));
        DmnEditResult? rejected = null;
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.EditRejected, result => rejected = result));

        var name = Control(editor, "Name");
        name.Focus();
        name.Input("local draft");
        await editor.InvokeAsync(() => session.Execute(new DmnSetDecisionPropertyCommand(
            decision.Handle, DmnDecisionProperty.Name, "external change")));

        editor.WaitForAssertion(() => Assert.Contains("draft is out of date", editor.Markup, StringComparison.Ordinal));
        Control(editor, "Name").Change("local draft");

        Assert.Equal("external change", Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Name);
        Assert.Equal("DMN_STALE_STATE", rejected?.ErrorCode);
        Assert.Contains("DMN_STALE_STATE", editor.Find("[role='alert']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadOnlyParameterRoundTripInvalidatesExistingFieldDraft()
    {
        using var session = LiteralSession();
        var decision = Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements));
        session.Select(new DmnEditorSelection(decision.Handle));
        DmnEditResult? rejected = null;
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.EditRejected, result => rejected = result));
        var name = Control(editor, "Name");
        name.Focus();
        name.Input("pending");

        editor.Render(parameters => parameters.Add(item => item.ReadOnly, true));
        editor.Render(parameters => parameters.Add(item => item.ReadOnly, false));
        Assert.Contains("draft is out of date", editor.Markup, StringComparison.Ordinal);
        Control(editor, "Name").Change("pending");

        Assert.Equal("Original", Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Name);
        Assert.Equal("DMN_STALE_STATE", rejected?.ErrorCode);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ReadOnlyPreventsMutationsButPermitsNavigationAndExport(bool parameterReadOnly, bool sessionReadOnly)
    {
        using var session = LiteralSession();
        session.SetReadOnly(sessionReadOnly);
        var decision = Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements));
        DmnExportResult? exported = null;
        var importCount = 0;
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.ReadOnly, parameterReadOnly)
            .Add(item => item.XmlImportRequested, () => importCount++)
            .Add(item => item.XmlExported, result => exported = result));

        Assert.True(editor.Find("[data-dmn-action='import']").HasAttribute("disabled"));
        Assert.True(editor.Find("[data-dmn-action='undo']").HasAttribute("disabled"));
        Assert.Empty(editor.FindAll(".dmn-editor__stencil"));
        Assert.NotNull(editor.Find("[data-dmn-editor] [role='status'].dmn-editor__readonly"));
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.Equal(decision.Handle, session.Selection?.Element);
        Assert.True(Control(editor, "Name").HasAttribute("readonly"));
        Assert.Empty(editor.FindAll("[data-dmn-action='replace-table']"));
        editor.Find("[data-dmn-action='open-logic']").Click();
        Assert.True(Control(editor, "Expression", Logic).HasAttribute("readonly"));
        editor.Find("[data-dmn-action='export']").Click();
        Assert.True(exported?.Success);
        Assert.NotEmpty(exported!.Bytes!);
        Assert.Equal(0, importCount);
    }

    [Fact]
    public void UnsupportedLogicIsVisibleReadOnlyAndNoOpExportRetainsBytes()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" id="defs" name="Example" namespace="urn:example">
              <decision id="d" name="Review"><context id="opaque"><contextEntry><literalExpression><text>1</text></literalExpression></contextEntry></context></decision>
            </definitions>
            """;
        var bytes = System.Text.Encoding.UTF8.GetBytes(xml);
        using var session = new DmnEditorSession(DmnXmlReader.Read(bytes.AsMemory()).Document, "source");
        var decision = Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements));
        session.Select(new DmnEditorSelection(decision.Handle));
        DmnExportResult? exported = null;
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.XmlExported, result => exported = result));

        editor.Find("[data-dmn-action='open-logic']").Click();

        var logic = editor.Find(Logic);
        Assert.Contains("cannot be edited", logic.TextContent, StringComparison.Ordinal);
        Assert.Contains("<context", logic.QuerySelector("pre")!.TextContent, StringComparison.Ordinal);
        Assert.Empty(logic.QuerySelectorAll("textarea, input"));
        editor.Find("[data-dmn-action='export']").Click();
        Assert.Equal(bytes, exported?.Bytes);
    }

    [Fact]
    public void DocumentPropertiesAreEditableAndNavigationReturnsToThem()
    {
        using var session = LiteralSession();
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session));

        var name = Control(editor, "Name");
        name.Focus();
        name.Input("Changed document");
        name.Change("Changed document");
        var expressionLanguage = Control(editor, "Expression language");
        expressionLanguage.Focus();
        expressionLanguage.Change("urn:feel");

        Assert.Equal("Changed document", session.Document.Definitions.Name);
        Assert.Equal("urn:feel", session.Document.Definitions.ExpressionLanguage);
        Assert.True(Control(editor, "Namespace").HasAttribute("readonly"));
        var element = session.Document.DrgElements[0].Handle;
        Assert.True(session.Select(new DmnEditorSelection(element)));
        Assert.Equal(element, session.Selection?.Element);
        Assert.True(session.Select(new DmnEditorSelection()));
        Assert.Null(session.Selection?.Element);
        Assert.Equal("Changed document", Control(editor, "Name").GetAttribute("value"));
        editor.Find("[data-dmn-action='undo']").Click();
        Assert.Null(session.Document.Definitions.ExpressionLanguage);
    }

    [Fact]
    public void DocumentImportsAndOpaqueContentRemainReadOnlyAndVisible()
    {
        using var session = new DmnEditorSession(new DmnDocument
        {
            Definitions = new DmnDefinitions { Id = "definitions", Name = "Example", Namespace = "urn:example" },
            Imports = [new DmnImport { Name = "External", Namespace = "urn:external", LocationUri = "host:reference", ImportType = "DMN" }],
            PreservedElements =
            [
                new DmnOpaqueElement
                {
                    LocalName = "itemDefinition",
                    NamespaceUri = "https://www.omg.org/spec/DMN/20240513/MODEL/",
                    SourceXml = "<itemDefinition name=\"Opaque\" />",
                },
            ],
        }, "source");
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        var import = Control(editor, "Imports");
        Assert.True(import.HasAttribute("readonly"));
        Assert.Contains("urn:external", import.GetAttribute("value"), StringComparison.Ordinal);
        Assert.Contains("host:reference", import.GetAttribute("value"), StringComparison.Ordinal);
        Assert.Contains("itemDefinition", editor.Find($"{Properties} pre").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FieldUsesRenderedGuardWhenSessionChangesBeforeFocus()
    {
        using var session = LiteralSession();
        var decision = session.Document.DrgElements[0];
        DmnEditorFieldChange? submitted = null;
        var field = Render<DmnEditorField>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.Label, "Name")
            .Add(item => item.Value, "Original")
            .Add(item => item.Changed, change => submitted = change));

        await field.InvokeAsync(() => session.Execute(new DmnSetDecisionPropertyCommand(
            decision.Handle, DmnDecisionProperty.Name, "External")));
        var input = field.Find("input");
        input.Focus();
        input.Change("Stale");

        Assert.True(submitted?.IsStale);
        Assert.Equal("External", Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Name);
    }

    [Fact]
    public async Task DelayedFieldCallbackDoesNotDiscardNewDraft()
    {
        using var session = LiteralSession();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var field = Render<DmnEditorField>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.Label, "Name")
            .Add(item => item.Value, "Original")
            .Add(item => item.Changed, async _ =>
            {
                started.TrySetResult();
                await release.Task;
            }));

        var input = field.Find("input");
        input.Focus();
        var pending = input.ChangeAsync(new ChangeEventArgs { Value = "First" });
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        field.Find("input").Focus();
        field.Find("input").Input("New draft");
        release.TrySetResult();
        await pending;

        Assert.Equal("New draft", field.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void BuiltInValidationShowsUncheckedProvidersInsteadOfClaimingSuccess()
    {
        using var session = LiteralSession();
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.ValidateOnChange, false));
        Assert.Contains("Not validated yet", Footer(editor), StringComparison.Ordinal);

        editor.Find("[data-dmn-action='validate']").Click();

        editor.WaitForAssertion(() =>
        {
            Assert.Contains("Some checks did not complete", Footer(editor), StringComparison.Ordinal);
            Assert.DoesNotContain("No problems found", Footer(editor), StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task BuiltInValidationRunsOnLoadAndAfterEveryChange()
    {
        using var session = LiteralSession();
        var decision = session.Document.DrgElements[0];
        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        editor.WaitForAssertion(() => Assert.Contains("Some checks did not complete", Footer(editor), StringComparison.Ordinal));
        Assert.DoesNotContain("Not validated yet", Footer(editor), StringComparison.Ordinal);

        await editor.InvokeAsync(() => session.Execute(new DmnSetDecisionPropertyCommand(
            decision.Handle, DmnDecisionProperty.Name, "Changed")));

        editor.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("validate again", Footer(editor), StringComparison.Ordinal);
            Assert.Contains("Some checks did not complete", Footer(editor), StringComparison.Ordinal);
        });
    }

    [Fact]
    public void HostValidationFailuresAndIncompleteChecksRemainVisible()
    {
        using var session = LiteralSession();
        var report = new DmnValidationReport(
            [new("schema", DmnValidationCheckStatus.NotChecked), new("feel", DmnValidationCheckStatus.Failed, Detail: "provider offline")],
            [new("DMN_TEST", DmnDiagnosticSeverity.Error, "Invalid input")]);
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.ValidationReport, report));

        var footer = Footer(editor);
        Assert.Contains("1 errors", footer, StringComparison.Ordinal);
        Assert.Contains("Some checks did not complete", footer, StringComparison.Ordinal);
        Assert.Contains("DMN_TEST", footer, StringComparison.Ordinal);
        Assert.Contains("Invalid input", footer, StringComparison.Ordinal);
        Assert.NotNull(editor.Find(".dmn-validation__item--error"));
    }

    [Fact]
    public async Task DiagnosticNavigatesOnlyWhileItsReportIsCurrent()
    {
        using var session = LiteralSession();
        var decision = session.Document.DrgElements[0];
        DmnEditorSelection? navigated = null;
        var report = new DmnValidationReport(
            [new("structure", DmnValidationCheckStatus.Completed)],
            [new DmnDiagnostic("DMN_TEST", DmnDiagnosticSeverity.Error, "Invalid input")
            {
                ElementHandle = decision.Handle.ToString(),
                ElementId = "decision",
                Property = "name",
                LineNumber = 7,
                LinePosition = 3,
            }]);
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.ValidationReport, report)
            .Add(item => item.NavigationRequested, selection => navigated = selection));

        var go = editor.Find("[data-dmn-action='open-diagnostic']");
        Assert.Contains("Element decision", go.GetAttribute("title"), StringComparison.Ordinal);
        Assert.Contains("Line 7", go.GetAttribute("title"), StringComparison.Ordinal);
        go.Click();
        Assert.Equal(decision.Handle, navigated?.Element);
        Assert.Equal(decision.Handle, session.Selection?.Element);

        await editor.InvokeAsync(() => session.Execute(new DmnSetDecisionPropertyCommand(
            decision.Handle, DmnDecisionProperty.Name, "Changed")));
        Assert.Contains("validate again", Footer(editor), StringComparison.Ordinal);
        Assert.True(editor.Find("[data-dmn-action='open-diagnostic']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task DelayedValidationIsDiscardedWhenSelectionChanges()
    {
        using var session = LiteralSession();
        var decision = session.Document.DrgElements[0];
        var validator = new DelayedValidator();
        DmnEditResult? rejected = null;
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.ExpressionValidator, validator)
            .Add(item => item.ValidateOnChange, false)
            .Add(item => item.EditRejected, result => rejected = result));

        var pending = editor.Find("[data-dmn-action='validate']").ClickAsync(new MouseEventArgs());
        await validator.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        await editor.InvokeAsync(() => session.Select(new DmnEditorSelection(decision.Handle)));
        validator.Complete();
        await pending;

        Assert.Equal("DMN_STALE_STATE", rejected?.ErrorCode);
        Assert.Contains("Not validated yet", Footer(editor), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DisposingEditorCancelsInFlightValidation()
    {
        using var session = LiteralSession();
        var validator = new DelayedValidator();
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.ExpressionValidator, validator)
            .Add(item => item.ValidateOnChange, false));

        var pending = editor.Find("[data-dmn-action='validate']").ClickAsync(new MouseEventArgs());
        await validator.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        await DisposeComponentsAsync();
        Assert.True(validator.CancellationToken.IsCancellationRequested);
        validator.Complete();
        await pending;
    }

    [Fact]
    public void RefusedExportIsDeliveredToHostAndDisplayed()
    {
        using var session = new DmnEditorSession(new DmnDocument
        {
            Definitions = new DmnDefinitions { Id = "definitions", Name = "Example", Namespace = "urn:example" },
            DrgElements =
            [
                new DmnDecision
                {
                    Id = "decision",
                    Name = "Broken",
                    Logic = new DmnOpaqueExpression
                    {
                        LocalName = "context",
                        NamespaceUri = "https://www.omg.org/spec/DMN/20240513/MODEL/",
                        SourceXml = "<context",
                    },
                },
            ],
        }, "source");
        DmnExportResult? exported = null;
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.XmlExported, result => exported = result));

        editor.Find("[data-dmn-action='export']").Click();

        Assert.NotNull(exported);
        Assert.False(exported.Success);
        Assert.Null(exported.Bytes);
        Assert.NotEmpty(exported.Diagnostics);
        Assert.Contains("could not be exported", editor.Find("[role='alert']").TextContent, StringComparison.Ordinal);
        Assert.Contains(exported.Diagnostics[0].Code, editor.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExistingReportIsMarkedStaleAfterDocumentChanges()
    {
        using var session = LiteralSession();
        var decision = Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements));
        var report = new DmnValidationReport([new("structure", DmnValidationCheckStatus.Completed)], []);
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.ValidationReport, report));
        Assert.Contains("No problems found", Footer(editor), StringComparison.Ordinal);

        await editor.InvokeAsync(() => session.Execute(new DmnSetDecisionPropertyCommand(
            decision.Handle, DmnDecisionProperty.Name, "Changed")));

        editor.WaitForAssertion(() => Assert.Contains("validate again", Footer(editor), StringComparison.Ordinal));
    }

    [Fact]
    public void HostCallbackFailureIsShownAndReported()
    {
        using var session = LiteralSession();
        DmnEditResult? rejected = null;
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.ValidationRequested, () => Task.FromException(new InvalidOperationException("provider offline")))
            .Add(item => item.EditRejected, result => rejected = result));

        editor.Find("[data-dmn-action='validate']").Click();

        editor.WaitForAssertion(() => Assert.Contains("provider offline", editor.Find("[role='alert']").TextContent, StringComparison.Ordinal));
        Assert.Equal("DMN_VALIDATION_CALLBACK_FAILED", rejected?.ErrorCode);
    }

    [Fact]
    public void HostLocalizerOverridesBuiltInChrome()
    {
        Services.AddSingleton<IStringLocalizer<DmnStrings>>(new TestLocalizer());
        using var session = LiteralSession();

        var editor = Render<DmnEditor>(parameters => parameters.Add(item => item.Session, session));

        Assert.Equal("Rückgängig", editor.Find("[data-dmn-action='undo']").TextContent.Trim());
    }

    [Fact]
    public async Task SessionChangesNotifyDocumentCallbackAndDisposalUnsubscribes()
    {
        using var session = LiteralSession();
        var decision = Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements));
        var documents = new List<DmnDocument>();
        var editor = Render<DmnEditor>(parameters => parameters
            .Add(item => item.Session, session)
            .Add(item => item.DocumentChanged, document => documents.Add(document)));

        await editor.InvokeAsync(() => session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.Empty(documents);
        await editor.InvokeAsync(() => session.Execute(new DmnSetDecisionPropertyCommand(
            decision.Handle, DmnDecisionProperty.Name, "Changed")));
        Assert.Single(documents);
        await DisposeComponentsAsync();
        session.Undo();
        Assert.Single(documents);
    }

    private static DmnEditorSession LiteralSession()
    {
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Id = "definitions", Name = "Example", Namespace = "urn:example" },
            DrgElements =
            [
                new DmnDecision
                {
                    Id = "decision",
                    Name = "Original",
                    Logic = new DmnLiteralExpression { Id = "expression", Text = "1 + 1" },
                },
            ],
        };
        return new DmnEditorSession(document, "source");
    }

    private static DmnLiteralExpression Literal(DmnEditorSession session) =>
        Assert.IsType<DmnLiteralExpression>(Assert.IsType<DmnDecision>(Assert.Single(session.Document.DrgElements)).Logic);

    private static IElement Control(IRenderedComponent<DmnEditor> editor, string label, string scope = Properties) =>
        editor.FindAll($"{scope} label")
            .First(item => item.QuerySelector("span")?.TextContent == label)
            .QuerySelector("input, textarea, select")!;

    private static string Footer(IRenderedComponent<DmnEditor> editor) =>
        editor.Find("[data-dmn-validation]").TextContent;

    private sealed class TestLocalizer : IStringLocalizer<DmnStrings>
    {
        public LocalizedString this[string name] => name == "Toolbar.Undo"
            ? new LocalizedString(name, "Rückgängig")
            : new LocalizedString(name, name, resourceNotFound: true);

        public LocalizedString this[string name, params object[] arguments] => this[name];

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }

    private sealed class DelayedValidator : IDmnExpressionValidator
    {
        private readonly TaskCompletionSource<DmnExpressionValidationResult> _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken CancellationToken { get; private set; }

        public ValueTask<DmnExpressionValidationResult> ValidateAsync(
            DmnExpressionValidationRequest request,
            CancellationToken cancellationToken = default)
        {
            CancellationToken = cancellationToken;
            Started.TrySetResult();
            return new ValueTask<DmnExpressionValidationResult>(_completion.Task);
        }

        public void Complete() => _completion.TrySetResult(
            new DmnExpressionValidationResult(DmnExpressionValidationStatus.Valid, []) { Profile = "test-feel" });
    }
}
