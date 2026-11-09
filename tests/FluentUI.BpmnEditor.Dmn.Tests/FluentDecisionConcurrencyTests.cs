using Bunit;
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class FluentDecisionConcurrencyTests : BunitContext
{
    public FluentDecisionConcurrencyTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
    }

    [Fact]
    public async Task SelectionRoundTripCancelsAndDiscardsOldSearch()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Configure(adapter);
        var pending = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = default(CancellationToken);
        var host = new DecisionTestHost
        {
            Search = (_, cancellation) =>
            {
                token = cancellation;
                return pending.Task;
            },
        };
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope, "Task");

        var search = ClickAsync(scope, "choose");
        Assert.Contains("Loading", scope.Find("[data-decision-search-status]").TextContent, StringComparison.Ordinal);
        await SelectAsync(scope, "Other");
        await SelectAsync(scope, "Task");
        Assert.True(token.IsCancellationRequested);
        pending.SetResult(BpmnDecisionCatalogResult.FromDecisions([DecisionTestHost.Decision]));
        await search;

        Assert.Empty(scope.FindAll("[data-decision-action=select]"));
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task DisposingPickerCancelsAndDiscardsPendingSearch()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Configure(adapter);
        var pending = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = default(CancellationToken);
        var host = new DecisionTestHost
        {
            Search = (_, cancellation) =>
            {
                token = cancellation;
                return pending.Task;
            },
        };
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope, "Task");

        var search = ClickAsync(scope, "choose");
        var picker = scope.FindComponent<FluentBpmnDecisionPicker>();
        await picker.InvokeAsync(picker.Instance.Dispose);
        Assert.True(token.IsCancellationRequested);
        pending.SetResult(BpmnDecisionCatalogResult.FromDecisions([DecisionTestHost.Decision]));
        await search;

        Assert.Empty(scope.FindAll("[data-decision-action=select]"));
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostRevisionChangesInvalidatePendingSearch(bool bpmnRevision)
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var pending = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = default(CancellationToken);
        var host = new DecisionTestHost
        {
            Search = (_, cancellation) =>
            {
                token = cancellation;
                return pending.Task;
            },
        };
        var document = DecisionTestHost.Document();
        var context = host.Context();
        var scope = DecisionTestHost.Render(this, document, context);
        await SelectAsync(scope, "Task");

        var search = ClickAsync(scope, "choose");
        var changed = bpmnRevision ? context with { BpmnRevision = "bpmn-r2" } : context with { CatalogRevision = "catalog-r2" };
        DecisionTestHost.Rerender(scope, document, changed);
        Assert.True(token.IsCancellationRequested);
        pending.SetResult(BpmnDecisionCatalogResult.FromDecisions([DecisionTestHost.Decision]));
        await search;

        Assert.Empty(scope.FindAll("[data-decision-action=select]"));
        Assert.Contains("context changed", scope.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task NewSearchWinsWhenOlderSearchCompletesLast()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var oldResult = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var newResult = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldToken = default(CancellationToken);
        var host = new DecisionTestHost
        {
            Search = (query, cancellation) => query.SearchText switch
            {
                "old" => OldSearch(cancellation),
                "new" => newResult.Task,
                _ => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([])),
            },
        };
        Task<BpmnDecisionCatalogResult> OldSearch(CancellationToken cancellation)
        {
            oldToken = cancellation;
            return oldResult.Task;
        }

        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), host.Context());
        await SelectAsync(scope, "Task");
        await ClickAsync(scope, "choose");
        await ChangeSearchAsync(scope, "old");
        var oldSearch = ClickAsync(scope, "search");
        await ChangeSearchAsync(scope, "new");
        Assert.True(oldToken.IsCancellationRequested);
        var newSearch = ClickAsync(scope, "search");

        var newer = new BpmnDecisionReference("new-doc", "urn:new", "New", "New result");
        newResult.SetResult(BpmnDecisionCatalogResult.FromDecisions([newer]));
        await newSearch;
        oldResult.SetResult(BpmnDecisionCatalogResult.FromDecisions([DecisionTestHost.Decision]));
        await oldSearch;

        Assert.Contains("New result", scope.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Shipping cost", scope.Markup, StringComparison.Ordinal);
        Assert.Single(scope.FindAll("[data-decision-action=select]"));
    }

    [Fact]
    public async Task SwitchingToReadOnlyCancelsOpenPickerAndPreventsEdits()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = DecisionTestHost.Document();
        var context = host.Context();
        var scope = DecisionTestHost.Render(this, document, context);
        await SelectAsync(scope, "Task");
        await ClickAsync(scope, "choose");
        await ChangeTextAsync(scope, "result-variable", "result");

        DecisionTestHost.Rerender(scope, document, context, isReadOnly: true);

        Assert.Empty(scope.FindAll("[data-decision-action=select]"));
        Assert.Empty(scope.FindAll("[data-decision-action=choose]"));
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task RemovingAnEmptyHostContextClosesManualDraft()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, new FluentBpmnDecisionContext());
        await SelectAsync(scope, "Task");
        await ClickAsync(scope, "choose");
        await ChangeTextAsync(scope, "reference", "${decisionKey}");

        DecisionTestHost.Rerender(scope, document, null);

        Assert.Empty(scope.FindAll("[data-decision-action=apply]"));
        Assert.Contains("context changed", scope.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task CancellingPendingResolutionPreventsEditEvenWhenHostIgnoresCancellation()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var pending = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = default(CancellationToken);
        var host = new DecisionTestHost
        {
            Resolve = (_, cancellation) =>
            {
                token = cancellation;
                return pending.Task;
            },
        };
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope, "Task");
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        var selection = ClickAsync(scope, "apply");
        Assert.Contains("Checking selected", scope.Find("[data-decision-edit-status]").TextContent, StringComparison.Ordinal);
        await ClickAsync(scope, "cancel");
        Assert.True(token.IsCancellationRequested);
        Assert.Empty(scope.FindAll("[data-decision-action=select]"));
        pending.SetResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        await selection;

        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
        await ClickAsync(scope, "choose");
        Assert.Single(scope.FindAll("[data-decision-action=select]"));
    }

    [Fact]
    public async Task CommitCannotBeCancelledWhileHostPublicationIsPending()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var document = DecisionTestHost.Document();
        var publication = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scope = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.KitDefaults, FluentBpmnDefaults.Kit)
            .Add(component => component.OnDocumentChanged,
                EventCallback.Factory.Create<BpmnDocument>(this, _ => publication.Task))
            .Add(component => component.ChildContent, DecisionTestHost.Panel(new DecisionTestHost().Context())));
        await SelectAsync(scope, "Task");
        await ClickAsync(scope, "choose");
        await ClickAsync(scope, "select");

        var pending = ClickAsync(scope, "apply");
        scope.WaitForAssertion(() => Assert.NotSame(document, scope.Instance.Session.EditedDocument));
        Assert.True(scope.FindComponent<FluentBpmnDecisionPicker>().FindComponents<FluentButton>()
            .Single(button => button.Instance.ChildContent is not null
                && button.Markup.Contains("data-decision-action=\"cancel\"", StringComparison.Ordinal))
            .Instance.Disabled);
        Assert.True(scope.Find("input[data-decision-field=reference]").HasAttribute("disabled"));

        publication.SetResult();
        await pending;

        Assert.True(scope.Instance.Session.CanUndo);
        await scope.InvokeAsync(scope.Instance.Session.UndoAsync);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task RevisionChangeDuringResolutionPreventsSelection()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var pending = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = new DecisionTestHost { Resolve = (_, _) => pending.Task };
        var document = DecisionTestHost.Document();
        var context = host.Context();
        var scope = DecisionTestHost.Render(this, document, context);
        await SelectAsync(scope, "Task");
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        var selection = ClickAsync(scope, "apply");
        DecisionTestHost.Rerender(scope, document, context with { BpmnRevision = "bpmn-r2" });
        pending.SetResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        await selection;

        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
        Assert.Empty(scope.FindAll("[data-decision-action=select]"));
    }

    private void Configure(IBpmnDecisionBindingAdapter adapter)
    {
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
    }

    private static Task SelectAsync(IRenderedComponent<BpmnEditorScope> scope, string id) =>
        scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync([id]));

    private static Task ClickAsync(IRenderedComponent<BpmnEditorScope> scope, string action) =>
        scope.Find($"[data-decision-action={action}]").ClickAsync(new MouseEventArgs());

    private static Task ChangeSearchAsync(IRenderedComponent<BpmnEditorScope> scope, string value)
    {
        var input = scope.FindComponents<FluentTextInput>().Single(component => component.Instance.Label == "Search decisions");
        return input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync(value));
    }

    private static Task ChangeTextAsync(IRenderedComponent<BpmnEditorScope> scope, string field, string value) =>
        scope.Find($"input[data-decision-field={field}]").InputAsync(new ChangeEventArgs { Value = value });
}
