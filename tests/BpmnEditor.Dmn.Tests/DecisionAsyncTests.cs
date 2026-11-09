using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class DecisionAsyncTests : DecisionUiTestContext
{
    [Fact]
    public async Task SupersededSearchIsCancelledAndLateResultCannotReplaceNewerResults()
    {
        var first = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var newer = new BpmnDecisionReference("document-new", "urn:new", "New", "New decision", "v2");
        CancellationToken firstToken = default;
        Host.Search = (query, token) =>
        {
            if (string.IsNullOrEmpty(query.SearchText))
            {
                firstToken = token;
                return first.Task;
            }

            return Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([newer]));
        };
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter());

        var pending = Button(editor, "Choose decision").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Contains("Loading decisions", editor.Markup, StringComparison.Ordinal));
        Assert.True(editor.Find("[data-decision-action=search]").HasAttribute("disabled"));
        editor.Find("[data-bpmn-decision-picker] input[type=search]").Input("new");
        Assert.True(firstToken.IsCancellationRequested);
        Assert.False(editor.Find("[data-decision-action=search]").HasAttribute("disabled"));
        await Button(editor, "Search").ClickAsync(new());
        first.SetResult(BpmnDecisionCatalogResult.FromDecisions([Decision]));
        await pending;

        Assert.Contains("document-new", editor.Find("[data-bpmn-decision-picker]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("document-a", editor.Find("[data-bpmn-decision-picker]").TextContent, StringComparison.Ordinal);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChangingCatalogSelectionPreservesTheEditedProfileDraft(bool searchAgain)
    {
        var other = new BpmnDecisionReference("document-b", "urn:other", "Reject", "Reject order", "v2");
        Host.Search = (_, _) => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([Decision, other]));
        Host.Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.FromCandidates([other]));
        var adapter = new ZeebeDecisionBindingAdapter();
        var document = Document();
        var editor = await RenderPanelAsync(adapter, document);
        await ChooseAsync(editor);
        editor.Find("[data-decision-field=result-variable]").Input("outcome");
        editor.Find("[data-decision-field=binding]").Input("versionTag");
        editor.Find("[data-decision-field=version-tag]").Input("stable");

        if (searchAgain)
        {
            editor.Find("[data-decision-field=search]").Input("Reject");
            await editor.Find("[data-decision-action=search]").ClickAsync(new());
        }

        await DecisionButton(editor, other).ClickAsync(new());

        Assert.Equal("outcome", editor.Find("[data-decision-field=result-variable]").GetAttribute("value"));
        Assert.Equal("versionTag", editor.Find("[data-decision-field=binding]").GetAttribute("value"));
        Assert.Equal("stable", editor.Find("[data-decision-field=version-tag]").GetAttribute("value"));
        await editor.Find("[data-decision-action=apply]").ClickAsync(new());
        var binding = Assert.IsType<ZeebeDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("Reject", binding.DecisionId);
        Assert.Equal("outcome", binding.ResultVariable);
        Assert.Equal("versionTag", binding.BindingType);
        Assert.Equal("stable", binding.VersionTag);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task SelectionAwayAndBackInvalidatesPendingSearch()
    {
        var source = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        Host.Search = (_, cancellation) =>
        {
            token = cancellation;
            return source.Task;
        };
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter());
        var pending = Button(editor, "Choose decision").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Contains("Loading decisions", editor.Markup, StringComparison.Ordinal));

        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([OtherTaskId]));
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));
        Assert.True(token.IsCancellationRequested);
        source.SetResult(BpmnDecisionCatalogResult.FromDecisions([Decision]));
        await pending;

        Assert.DoesNotContain("document-a", editor.Markup, StringComparison.Ordinal);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostRevisionChangeCancelsOutstandingSearch(bool changeBpmnRevision)
    {
        var source = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        Host.Search = (_, cancellation) =>
        {
            token = cancellation;
            return source.Task;
        };
        var (integration, editor) = await RenderScopedPanelAsync(new Camunda7DecisionBindingAdapter());
        var pending = Button(editor, "Choose decision").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Contains("Loading decisions", editor.Markup, StringComparison.Ordinal));

        if (changeBpmnRevision)
        {
            integration.Render(parameters => parameters.Add(component => component.SourceRevision, "bpmn-v2"));
        }
        else
        {
            integration.Render(parameters => parameters.Add(component => component.CatalogRevision, "catalog-v2"));
        }

        Assert.True(token.IsCancellationRequested);
        source.SetResult(BpmnDecisionCatalogResult.FromDecisions([Decision]));
        await pending;
        Assert.DoesNotContain("document-a", editor.Markup, StringComparison.Ordinal);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddingOrRemovingAnEmptyHostContextInvalidatesOutstandingSearch(bool removeContext)
    {
        var source = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        Host.Search = (_, cancellation) =>
        {
            token = cancellation;
            return source.Task;
        };
        ConfigureServices(new Camunda7DecisionBindingAdapter());
        var context = new BpmnDecisionIntegrationContext(null, null, null, null, null, null);
        var document = Document();
        RenderFragment panel = builder =>
        {
            builder.OpenComponent<BpmnPropertyPanel>(0);
            builder.CloseComponent();
        };
        RenderFragment content = builder =>
        {
            builder.OpenComponent<BpmnEditorScope>(0);
            builder.AddComponentParameter(1, nameof(BpmnEditorScope.Document), document);
            builder.AddComponentParameter(2, nameof(BpmnEditorScope.KitDefaults), BpmnStandardDefaults.Kit);
            builder.AddComponentParameter(3, nameof(BpmnEditorScope.ChildContent), panel);
            builder.CloseComponent();
        };
        var holder = Render<CascadingValue<BpmnDecisionIntegrationContext?>>(parameters => parameters
            .Add(component => component.Value, removeContext ? context : null)
            .Add(component => component.ChildContent, content));
        var renderedEditor = holder.FindComponent<BpmnEditorScope>();
        await renderedEditor.InvokeAsync(() => renderedEditor.Instance.Session.SetSelectionAsync([TaskId]));
        var pending = Button(renderedEditor, "Choose decision").ClickAsync(new());
        renderedEditor.WaitForAssertion(() => Assert.Contains("Loading decisions", renderedEditor.Markup, StringComparison.Ordinal));

        holder.Render(parameters => parameters
            .Add(component => component.Value, removeContext ? null : context)
            .Add(component => component.ChildContent, content));
        Assert.Same(renderedEditor.Instance, holder.FindComponent<BpmnEditorScope>().Instance);
        Assert.True(token.IsCancellationRequested);
        source.SetResult(BpmnDecisionCatalogResult.FromDecisions([Decision]));
        await pending;

        Assert.DoesNotContain("document-a", renderedEditor.Markup, StringComparison.Ordinal);
        Assert.False(renderedEditor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task RevisionChangeDuringResolutionPreventsEditEvenWhenHostIgnoresCancellation()
    {
        var source = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        Host.Resolve = (_, cancellation) =>
        {
            token = cancellation;
            return source.Task;
        };
        var document = Document();
        var (integration, editor) = await RenderScopedPanelAsync(new Camunda7DecisionBindingAdapter(), document);
        await ChooseAsync(editor);
        var pending = Button(editor, "Apply decision binding").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Contains("Resolving decision", editor.Markup, StringComparison.Ordinal));

        integration.Render(parameters => parameters.Add(component => component.SourceRevision, "bpmn-v2"));
        Assert.True(token.IsCancellationRequested);
        source.SetResult(BpmnDecisionResolution.FromCandidates([Decision]));
        await pending;

        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task ApplyingLocksDecisionInputsAndCancelDiscardsLateResolution()
    {
        var source = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        var other = new BpmnDecisionReference("document-b", "urn:other", "Reject", "Reject order", "v2");
        CancellationToken token = default;
        Host.Search = (_, _) => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([Decision, other]));
        Host.Resolve = (lookup, cancellation) =>
        {
            if (lookup.DecisionId == Decision.DecisionId)
            {
                token = cancellation;
                return source.Task;
            }

            return Task.FromResult(BpmnDecisionResolution.FromCandidates([other]));
        };
        var adapter = new Camunda7DecisionBindingAdapter();
        var document = Document();
        var editor = await RenderPanelAsync(adapter, document);
        await ChooseAsync(editor);
        var pending = Button(editor, "Apply decision binding").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Contains("Resolving decision", editor.Markup, StringComparison.Ordinal));

        Assert.True(editor.Find("[data-bpmn-decision-picker] input[type=search]").HasAttribute("disabled"));
        Assert.True(Button(editor, "Search").HasAttribute("disabled"));
        Assert.All(editor.FindAll("[data-bpmn-decision-picker] ul button"),
            button => Assert.True(button.HasAttribute("disabled")));
        Assert.True(editor.Find("[data-bpmn-decision-picker] fieldset").HasAttribute("disabled"));
        Assert.False(Button(editor, "Cancel").HasAttribute("disabled"));

        await Button(editor, "Cancel").ClickAsync(new());
        Assert.True(token.IsCancellationRequested);
        await ChooseAsync(editor, other);
        source.SetResult(BpmnDecisionResolution.FromCandidates([Decision]));
        await pending;
        Assert.Same(document, editor.Instance.Session.EditedDocument);

        await Button(editor, "Apply decision binding").ClickAsync(new());
        Assert.Equal("Reject",
            Assert.IsType<Camunda7DecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!)).DecisionRef);
        Assert.True(editor.Instance.Session.CanUndo);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task CommitCannotBeCancelledWhileHostPublicationIsPending()
    {
        var publication = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ConfigureServices(new Camunda7DecisionBindingAdapter());
        var document = Document();
        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.KitDefaults, BpmnStandardDefaults.Kit)
            .Add(component => component.OnDocumentChanged,
                EventCallback.Factory.Create<BpmnDocument>(this, _ => publication.Task))
            .AddChildContent<BpmnPropertyPanel>());
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));
        await ChooseAsync(editor);

        var pending = editor.Find("[data-decision-action=apply]").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.NotSame(document, editor.Instance.Session.EditedDocument));
        Assert.True(editor.Find("[data-decision-action=cancel]").HasAttribute("disabled"));
        Assert.True(editor.Find("[data-bpmn-decision-picker] fieldset").HasAttribute("disabled"));

        publication.SetResult();
        await pending;

        Assert.NotSame(document, editor.Instance.Session.EditedDocument);
        Assert.True(editor.Instance.Session.CanUndo);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task SwitchingToReadOnlyDuringResolutionPreventsEdit()
    {
        var source = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        Host.Resolve = (_, _) => source.Task;
        var document = Document();
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document);
        await ChooseAsync(editor);
        var pending = Button(editor, "Apply decision binding").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Contains("Resolving decision", editor.Markup, StringComparison.Ordinal));

        editor.Render(parameters => parameters.Add(component => component.IsReadOnly, true));
        source.SetResult(BpmnDecisionResolution.FromCandidates([Decision]));
        await pending;

        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
        Assert.DoesNotContain(editor.FindAll("[data-bpmn-decision-picker] button"),
            button => button.TextContent.Contains("Choose", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RemovingComponentCancelsSearchAndDiscardsLateResponse()
    {
        var source = new TaskCompletionSource<BpmnDecisionCatalogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        Host.Search = (_, cancellation) =>
        {
            token = cancellation;
            return source.Task;
        };
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter());
        var pending = Button(editor, "Choose decision").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Contains("Loading decisions", editor.Markup, StringComparison.Ordinal));

        editor.Render(parameters => parameters.Add(component => component.ChildContent, (RenderFragment?)null));
        Assert.True(token.IsCancellationRequested);
        source.SetResult(BpmnDecisionCatalogResult.FromDecisions([Decision]));
        await pending;

        Assert.Empty(editor.FindAll("[data-bpmn-decision-picker]"));
        Assert.False(editor.Instance.Session.CanUndo);
    }
}
