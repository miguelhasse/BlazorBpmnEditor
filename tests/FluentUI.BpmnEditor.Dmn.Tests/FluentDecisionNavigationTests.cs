using Bunit;
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class FluentDecisionNavigationTests : BunitContext
{
    public FluentDecisionNavigationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
    }

    [Fact]
    public async Task ReadOnlyPanelCanOpenDecisionWithoutCreatingAnEdit()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        BpmnDecisionLookup? resolved = null;
        host.Resolve = (lookup, _) =>
        {
            resolved = lookup;
            return Task.FromResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        };
        var document = LinkedDocument();
        var scope = DecisionTestHost.Render(this, document, host.Context(), isReadOnly: true);
        await SelectAsync(scope);

        Assert.Empty(scope.FindAll("[data-decision-action=choose]"));
        Assert.False(scope.FindComponent<FluentBpmnDecisionOpen>().FindComponent<FluentButton>().Instance.Disabled);
        await ClickOpenAsync(scope);

        var request = Assert.Single(host.Opened);
        Assert.True(request.IsBpmnReadOnly);
        Assert.True(request.IsCurrent);
        Assert.Equal("Shipping", resolved!.DecisionId);
        Assert.IsType<Camunda7DecisionBinding>(resolved.Binding);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
        Assert.Contains("Decision opened", scope.Find("[data-decision-open-status]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StandaloneOpenComponentWorksWithoutPropertyPanel()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = LinkedDocument();
        var lookup = new BpmnDecisionLookup(adapter.ProfileId, "Shipping", Binding: new Camunda7DecisionBinding("Shipping"));
        var scope = RenderStandalone(document, host.Context(), lookup);
        await SelectAsync(scope);

        await ClickOpenAsync(scope);

        Assert.True(Assert.Single(host.Opened).IsBpmnReadOnly);
        Assert.Empty(scope.FindComponents<FluentBpmnDecisionPicker>());
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task CompletedNavigationStatusClearsWhenStandaloneSelectionChanges()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = LinkedDocument();
        var lookup = new BpmnDecisionLookup(adapter.ProfileId, "Shipping", Binding: new Camunda7DecisionBinding("Shipping"));
        var scope = RenderStandalone(document, host.Context(), lookup);
        await SelectAsync(scope);
        await ClickOpenAsync(scope);
        Assert.Contains("Decision opened", scope.Find("[data-decision-open-status]").TextContent, StringComparison.Ordinal);

        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Other"]));

        Assert.Contains("Select a business rule task", scope.Find("[data-decision-open-status]").TextContent, StringComparison.Ordinal);
        Assert.True(scope.FindComponent<FluentBpmnDecisionOpen>().FindComponent<FluentButton>().Instance.Disabled);
        Assert.Single(host.Opened);
    }

    [Fact]
    public async Task SelectingAnUnlinkedTaskReplacesCompletedNavigationStatus()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var scope = DecisionTestHost.Render(this, LinkedDocument(), host.Context(), isReadOnly: true);
        await SelectAsync(scope);
        await ClickOpenAsync(scope);

        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Other"]));

        Assert.Contains("No decision is linked", scope.Find("[data-decision-open-status]").TextContent, StringComparison.Ordinal);
        Assert.True(scope.FindComponent<FluentBpmnDecisionOpen>().FindComponent<FluentButton>().Instance.Disabled);
        Assert.Single(host.Opened);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StandaloneNavigationRejectsWrongSelectionOrNonBusinessRuleTask(bool nonBusinessRuleTask)
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var resolved = false;
        var host = new DecisionTestHost
        {
            Resolve = (_, _) =>
            {
                resolved = true;
                return Task.FromResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
            },
        };
        var document = LinkedDocument();
        if (nonBusinessRuleTask)
        {
            document = document with
            {
                FlowNodes = document.FlowNodes.Select(node => node.Id == "Task"
                    ? node with { Type = BpmnFlowNodeType.ServiceTask } : node).ToArray(),
            };
        }

        var lookup = new BpmnDecisionLookup(adapter.ProfileId, "Shipping");
        var scope = RenderStandalone(document, host.Context(), lookup);
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync([nonBusinessRuleTask ? "Task" : "Other"]));

        Assert.True(scope.FindComponent<FluentBpmnDecisionOpen>().FindComponent<FluentButton>().Instance.Disabled);
        Assert.False(resolved);
        Assert.Empty(host.Opened);
        Assert.Contains("Select a business rule task", scope.Find("[data-decision-open-status]").TextContent, StringComparison.Ordinal);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task MissingLinkShowsDisabledOpenAndExplainsWhy()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context(), isReadOnly: true);
        await SelectAsync(scope);

        var open = scope.FindComponent<FluentBpmnDecisionOpen>();
        Assert.True(open.FindComponent<FluentButton>().Instance.Disabled);
        var button = open.Find("[data-decision-action=open]");
        var status = open.Find("[data-decision-open-status]");
        Assert.Equal("Open linked decision", button.TextContent.Trim());
        Assert.Contains("No decision is linked.", status.TextContent, StringComparison.Ordinal);
        Assert.Equal(status.Id, button.GetAttribute("aria-describedby"));
        Assert.Empty(host.Opened);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StandaloneNavigationRequiresEffectiveSessionProfile(bool missingProfile)
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = LinkedDocument();
        var lookup = new BpmnDecisionLookup(missingProfile ? adapter.ProfileId : ZeebeDecisionBinding.Id, "Shipping");
        var scope = RenderStandalone(document, host.Context(), lookup, missingProfile ? new BpmnOptions() : null);
        await SelectAsync(scope);

        Assert.True(scope.FindComponent<FluentBpmnDecisionOpen>().FindComponent<FluentButton>().Instance.Disabled);
        Assert.Contains("unavailable", scope.Find("[data-decision-open-status]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(host.Opened);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task StandaloneNavigationRejectsLookupWithWrongBindingProfile()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = LinkedDocument();
        var lookup = new BpmnDecisionLookup(adapter.ProfileId, "Shipping", Binding: new ZeebeDecisionBinding("Shipping", "result"));
        var scope = RenderStandalone(document, host.Context(), lookup);
        await SelectAsync(scope);

        Assert.True(scope.FindComponent<FluentBpmnDecisionOpen>().FindComponent<FluentButton>().Instance.Disabled);
        Assert.Contains("unavailable", scope.Find("[data-decision-open-status]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(host.Opened);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData(BpmnDecisionLookupStatus.Missing, "not found")]
    [InlineData(BpmnDecisionLookupStatus.Ambiguous, "ambiguous")]
    [InlineData(BpmnDecisionLookupStatus.Forbidden, "forbidden")]
    [InlineData(BpmnDecisionLookupStatus.Unavailable, "unavailable")]
    public async Task NavigationDoesNotChooseFromNonUniqueOrUnavailableResults(BpmnDecisionLookupStatus status, string message)
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost
        {
            Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.Failure(status, "host detail")),
        };
        var scope = DecisionTestHost.Render(this, LinkedDocument(), host.Context(), isReadOnly: true);
        await SelectAsync(scope);

        await ClickOpenAsync(scope);

        Assert.Empty(host.Opened);
        Assert.Contains(message, scope.Find("[data-decision-open-status]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("host detail", scope.Find("[data-decision-open-status]").TextContent, StringComparison.Ordinal);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task ResolverExceptionIsVisible()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost
        {
            Resolve = (_, _) => Task.FromException<BpmnDecisionResolution>(new InvalidOperationException("resolver failed")),
        };
        var scope = DecisionTestHost.Render(this, LinkedDocument(), host.Context(), isReadOnly: true);
        await SelectAsync(scope);

        await ClickOpenAsync(scope);

        Assert.Contains("resolver failed", scope.Find("[data-decision-open-status][role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Empty(host.Opened);
    }

    [Fact]
    public async Task SelectionRoundTripInvalidatesPendingNavigationEvenWhenResolverIgnoresCancellation()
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
        var document = LinkedDocument();
        var scope = DecisionTestHost.Render(this, document, host.Context(), isReadOnly: true);
        await SelectAsync(scope);

        var open = ClickOpenAsync(scope);
        Assert.Contains("Opening", scope.Find("[data-decision-open-status]").TextContent, StringComparison.Ordinal);
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Other"]));
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));
        Assert.True(token.IsCancellationRequested);
        pending.SetResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        await open;

        Assert.Empty(host.Opened);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task InterruptedStandaloneNavigationExplainsSelectionInsteadOfStaleStatus()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var pending = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = new DecisionTestHost { Resolve = (_, _) => pending.Task };
        var lookup = new BpmnDecisionLookup(adapter.ProfileId, "Shipping", Binding: new Camunda7DecisionBinding("Shipping"));
        var scope = RenderStandalone(LinkedDocument(), host.Context(), lookup);
        await SelectAsync(scope);

        var opening = ClickOpenAsync(scope);
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Other"]));
        Assert.Contains("Select a business rule task", scope.Find("[data-decision-open-status]").TextContent, StringComparison.Ordinal);
        pending.SetResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        await opening;

        Assert.Contains("Select a business rule task", scope.Find("[data-decision-open-status]").TextContent, StringComparison.Ordinal);
        Assert.Empty(host.Opened);
    }

    [Fact]
    public async Task HostRevisionChangeInvalidatesNavigatorCallbackContext()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = new DecisionTestHost { Open = (_, _) => pending.Task };
        var document = LinkedDocument();
        var context = host.Context();
        var scope = DecisionTestHost.Render(this, document, context, isReadOnly: true);
        await SelectAsync(scope);

        var open = ClickOpenAsync(scope);
        var navigation = Assert.Single(host.Opened);
        Assert.True(navigation.IsCurrent);
        DecisionTestHost.Rerender(scope, document, context with { BpmnRevision = "bpmn-r2" }, isReadOnly: true);
        Assert.False(navigation.IsCurrent);
        pending.SetResult();
        await open;

        Assert.False(scope.Instance.Session.CanUndo);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task DisposingOpenComponentCancelsPendingNavigation()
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
        var document = LinkedDocument();
        var scope = DecisionTestHost.Render(this, document, host.Context(), isReadOnly: true);
        await SelectAsync(scope);

        var opening = ClickOpenAsync(scope);
        var component = scope.FindComponent<FluentBpmnDecisionOpen>();
        await component.InvokeAsync(component.Instance.Dispose);
        Assert.True(token.IsCancellationRequested);
        pending.SetResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        await opening;

        Assert.Empty(host.Opened);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    private IRenderedComponent<BpmnEditorScope> RenderStandalone(
        BpmnDocument document, FluentBpmnDecisionContext context, BpmnDecisionLookup lookup, BpmnOptions? options = null)
    {
        RenderFragment content = builder =>
        {
            builder.OpenComponent<CascadingValue<FluentBpmnDecisionContext>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<>.Value), context);
            builder.AddComponentParameter(2, nameof(CascadingValue<>.ChildContent), (RenderFragment)(child =>
            {
                child.OpenComponent<FluentBpmnDecisionOpen>(0);
                child.AddComponentParameter(1, nameof(FluentBpmnDecisionOpen.Lookup), lookup);
                child.AddComponentParameter(2, nameof(FluentBpmnDecisionOpen.TargetElementId), "Task");
                child.CloseComponent();
            }));
            builder.CloseComponent();
        };
        return Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.IsReadOnly, true)
            .Add(component => component.Options, options)
            .Add(component => component.ChildContent, content));
    }

    private void Configure(IBpmnDecisionBindingAdapter adapter)
    {
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
    }

    private static BpmnDocument LinkedDocument() => DecisionTestHost.Document(new BpmnElementExtras
    {
        ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}decisionRef"] = "Shipping",
        },
    });

    private static Task SelectAsync(IRenderedComponent<BpmnEditorScope> scope) =>
        scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));

    private static Task ClickOpenAsync(IRenderedComponent<BpmnEditorScope> scope) =>
        scope.Find("[data-decision-action=open]").ClickAsync(new MouseEventArgs());
}
