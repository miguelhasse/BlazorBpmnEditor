using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class DecisionNavigationTests : DecisionUiTestContext
{
    [Fact]
    public async Task ReadOnlyEditorOpensLinkedDecisionWithoutEnablingEditsOrHistory()
    {
        var document = Document(CamundaBinding());
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document, readOnly: true);

        Assert.DoesNotContain(editor.FindAll("[data-bpmn-decision-picker] button"),
            button => button.TextContent.Contains("Choose", StringComparison.Ordinal));
        Assert.DoesNotContain(editor.FindAll("[data-bpmn-decision-picker] button"),
            button => button.TextContent.Contains("Edit decision binding", StringComparison.Ordinal));
        var open = Button(editor, "Open linked decision");
        Assert.False(open.HasAttribute("disabled"));
        await open.ClickAsync(new());

        var request = Assert.Single(Host.Opened);
        Assert.True(request.IsBpmnReadOnly);
        Assert.True(request.IsCurrent);
        Assert.Equal(Decision, request.Decision);
        Assert.Equal("Old", Assert.Single(Host.Lookups).DecisionId);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData(BpmnDecisionLookupStatus.Missing, "No matching decision")]
    [InlineData(BpmnDecisionLookupStatus.Ambiguous, "ambiguous")]
    [InlineData(BpmnDecisionLookupStatus.Forbidden, "forbidden")]
    [InlineData(BpmnDecisionLookupStatus.Unavailable, "unavailable")]
    public async Task OpenShowsResolutionOutcomeWithoutNavigating(BpmnDecisionLookupStatus status, string message)
    {
        Host.Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.Failure(status, "Resolver detail"));
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), Document(CamundaBinding()), readOnly: true);

        await Button(editor, "Open linked decision").ClickAsync(new());

        Assert.Contains(message, editor.Find("[data-bpmn-decision-open]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Resolver detail", editor.Find("[data-bpmn-decision-open]").TextContent, StringComparison.Ordinal);
        Assert.Empty(Host.Opened);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task LateResolutionCannotNavigateAfterSelectionChanges()
    {
        var source = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        Host.Resolve = (_, cancellation) =>
        {
            token = cancellation;
            return source.Task;
        };
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), Document(CamundaBinding()), readOnly: true);
        var pending = Button(editor, "Open linked decision").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Contains("Resolving decision", editor.Markup, StringComparison.Ordinal));

        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([OtherTaskId]));
        Assert.True(token.IsCancellationRequested);
        source.SetResult(BpmnDecisionResolution.FromCandidates([Decision]));
        await pending;

        Assert.Empty(Host.Opened);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task HostCallbackReceivesRevocableRequestAndRevision()
    {
        var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Host.Navigate = (_, _) => source.Task;
        var (integration, editor) = await RenderScopedPanelAsync(
            new Camunda7DecisionBindingAdapter(), Document(CamundaBinding()), readOnly: true);
        var pending = Button(editor, "Open linked decision").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Single(Host.Opened));
        var request = Assert.Single(Host.Opened);
        Assert.Equal("bpmn-v1", request.Context.SourceRevision);
        Assert.True(request.IsCurrent);

        integration.Render(parameters => parameters.Add(component => component.CatalogRevision, "catalog-v2"));
        Assert.False(request.IsCurrent);
        source.SetResult();
        await pending;
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task DynamicReferenceIsPassedToHostResolverWithoutEvaluation()
    {
        var editor = await RenderPanelAsync(
            new Camunda7DecisionBindingAdapter(), Document(CamundaBinding("${tenantDecision}")), readOnly: true);

        await Button(editor, "Open linked decision").ClickAsync(new());

        var lookup = Assert.Single(Host.Lookups);
        Assert.Equal("${tenantDecision}", lookup.DecisionId);
        Assert.True(Assert.IsType<Camunda7DecisionBinding>(lookup.Binding).IsDynamicReference);
        Assert.Single(Host.Opened);
    }

    [Fact]
    public async Task OpenCanBePlacedIndependentlyOfPropertyPicker()
    {
        ConfigureServices(new Camunda7DecisionBindingAdapter());
        var document = Document(CamundaBinding());
        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.IsReadOnly, true)
            .AddChildContent<BpmnDecisionOpen>(open => open.Add(component => component.ProfileId, Camunda7DecisionBinding.Id)));
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));

        await Button(editor, "Open linked decision").ClickAsync(new());

        Assert.Empty(editor.FindAll("[data-bpmn-decision-picker]"));
        Assert.Single(Host.Opened);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StandaloneOpenExplainsTheCurrentSelectionAfterChangingTasks(bool resolutionPending)
    {
        ConfigureServices(new Camunda7DecisionBindingAdapter());
        var source = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (resolutionPending)
        {
            Host.Resolve = (_, _) => source.Task;
        }

        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, Document(CamundaBinding()))
            .Add(component => component.IsReadOnly, true)
            .AddChildContent<BpmnDecisionOpen>(open => open.Add(component => component.ProfileId, Camunda7DecisionBinding.Id)));
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));
        var pending = Button(editor, "Open linked decision").ClickAsync(new());
        if (resolutionPending)
        {
            editor.WaitForAssertion(() => Assert.Contains("Resolving decision", editor.Markup, StringComparison.Ordinal));
        }
        else
        {
            await pending;
            Assert.Contains("Decision opened.", editor.Markup, StringComparison.Ordinal);
        }

        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([OtherTaskId]));
        var open = editor.Find("[data-bpmn-decision-open] [data-decision-action=open]");
        var status = editor.Find("[data-decision-open-status]");
        Assert.True(open.HasAttribute("disabled"));
        Assert.Equal("No decision is linked.", status.TextContent.Trim());
        Assert.Equal(status.Id, open.GetAttribute("aria-describedby"));

        if (resolutionPending)
        {
            source.SetResult(BpmnDecisionResolution.FromCandidates([Decision]));
            await pending;
            Assert.Empty(Host.Opened);
        }

        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([]));
        status = editor.Find("[data-decision-open-status]");
        Assert.Equal("Select a business rule task to view its decision.", status.TextContent.Trim());
        Assert.Equal(status.Id, open.GetAttribute("aria-describedby"));
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task InterruptedOpenReportsStaleWhenTheNewTaskIsAlsoLinked()
    {
        ConfigureServices(new Camunda7DecisionBindingAdapter());
        var source = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        Host.Resolve = (_, _) => source.Task;
        var document = Document(CamundaBinding());
        document = document with
        {
            FlowNodes = document.FlowNodes.Select(node => node.Id == OtherTaskId
                ? node with { Extras = CamundaBinding("OtherDecision") }
                : node).ToArray(),
        };
        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.IsReadOnly, true)
            .AddChildContent<BpmnDecisionOpen>(open => open.Add(component => component.ProfileId, Camunda7DecisionBinding.Id)));
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));
        var pending = Button(editor, "Open linked decision").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.Contains("Resolving decision", editor.Markup, StringComparison.Ordinal));

        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([OtherTaskId]));

        var open = editor.Find("[data-bpmn-decision-open] [data-decision-action=open]");
        var status = editor.Find("[data-decision-open-status]");
        Assert.False(open.HasAttribute("disabled"));
        Assert.Contains("selection, document or revision changed", status.TextContent, StringComparison.Ordinal);
        Assert.Equal(status.Id, open.GetAttribute("aria-describedby"));
        source.SetResult(BpmnDecisionResolution.FromCandidates([Decision]));
        await pending;
        Assert.Empty(Host.Opened);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task RemovingNavigatorDuringOpenExplainsWhyNavigationIsUnavailable()
    {
        Services.AddSingleton<IBpmnDecisionCatalog>(Host);
        Services.AddSingleton<IBpmnDecisionResolver>(Host);
        Services.AddBpmnEditorDmn();
        Services.AddBpmnEditor(options => options.UseDecisionProfile(new Camunda7DecisionBindingAdapter()));
        var source = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        Host.Resolve = (_, cancellation) =>
        {
            token = cancellation;
            return source.Task;
        };
        var integration = Render<BpmnDecisionIntegrationScope>(parameters => parameters
            .Add(component => component.Navigator, Host)
            .AddChildContent<BpmnEditorScope>(editor => editor
                .Add(component => component.Document, Document(CamundaBinding()))
                .Add(component => component.IsReadOnly, true)
                .AddChildContent<BpmnDecisionOpen>(open => open.Add(component => component.ProfileId, Camunda7DecisionBinding.Id))));
        var renderedEditor = integration.FindComponent<BpmnEditorScope>();
        await renderedEditor.InvokeAsync(() => renderedEditor.Instance.Session.SetSelectionAsync([TaskId]));
        var pending = Button(renderedEditor, "Open linked decision").ClickAsync(new());
        integration.WaitForAssertion(() => Assert.Contains("Resolving decision", integration.Markup, StringComparison.Ordinal));

        integration.Render(parameters => parameters.Add(component => component.Navigator, null));

        var open = integration.Find("[data-bpmn-decision-open] [data-decision-action=open]");
        var status = integration.Find("[data-decision-open-status]");
        Assert.True(token.IsCancellationRequested);
        Assert.True(open.HasAttribute("disabled"));
        Assert.Contains("unavailable", status.TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(status.Id, open.GetAttribute("aria-describedby"));
        source.SetResult(BpmnDecisionResolution.FromCandidates([Decision]));
        await pending;
        Assert.Empty(Host.Opened);
        Assert.False(renderedEditor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task StandaloneOpenRejectsAProfileOutsideTheEditorsEffectiveOptions()
    {
        ConfigureServices(new Camunda7DecisionBindingAdapter());
        var localOptions = new BpmnOptions();
        localOptions.UseDecisionProfile(new ZeebeDecisionBindingAdapter());
        var document = Document(CamundaBinding());
        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.Options, localOptions)
            .Add(component => component.IsReadOnly, true)
            .AddChildContent<BpmnDecisionOpen>(open => open.Add(component => component.ProfileId, Camunda7DecisionBinding.Id)));
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));

        Assert.Contains("unavailable", editor.Find("[data-bpmn-decision-open] [role=alert]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.True(editor.Find("[data-bpmn-decision-open] [data-decision-action=open]").HasAttribute("disabled"));
        Assert.Empty(Host.Lookups);
        Assert.Empty(Host.Opened);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("\t")]
    public async Task UnlinkedDecisionExplainsDisabledOpenInReadOnlyMode(string? reference)
    {
        var document = Document(reference is null ? null : CamundaBinding(reference));
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document, readOnly: true);
        var open = editor.Find("[data-bpmn-decision-open] [data-decision-action=open]");

        Assert.True(open.HasAttribute("disabled"));
        Assert.Equal("Open linked decision", open.TextContent.Trim());
        var status = editor.Find("[data-decision-open-status]");
        Assert.Equal("No decision is linked.", status.TextContent.Trim());
        Assert.Equal(status.Id, open.GetAttribute("aria-describedby"));
        Assert.Empty(editor.FindAll("[data-decision-action=choose], [data-decision-action=edit-binding]"));
        Assert.Empty(Host.Opened);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task PerEditorHostServicesOverrideContainerServices()
    {
        var alternative = new BpmnDecisionReference("private-document", "urn:private", "Private", "Private decision", "v4");
        var perEditor = new DecisionHost
        {
            Search = (_, _) => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([alternative])),
            Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.FromCandidates([alternative])),
        };
        var adapter = new Camunda7DecisionBindingAdapter();
        var (integration, editor) = await RenderScopedPanelAsync(adapter);
        integration.Render(parameters => parameters
            .Add(component => component.Catalog, perEditor)
            .Add(component => component.Resolver, perEditor)
            .Add(component => component.Navigator, perEditor));

        await ChooseAsync(editor, alternative);
        await Button(editor, "Apply decision binding").ClickAsync(new());
        await Button(editor, "Open linked decision").ClickAsync(new());

        Assert.Equal("Private", Assert.IsType<Camunda7DecisionBinding>(
            adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!)).DecisionRef);
        Assert.Equal(alternative, Assert.Single(perEditor.Opened).Decision);
        Assert.Empty(Host.Lookups);
        Assert.Empty(Host.Opened);
    }
}
