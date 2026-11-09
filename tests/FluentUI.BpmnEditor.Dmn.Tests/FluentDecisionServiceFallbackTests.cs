using Bunit;
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class FluentDecisionServiceFallbackTests : BunitContext
{
    public FluentDecisionServiceFallbackTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
    }

    [Fact]
    public async Task ServicesResolveFromDependencyInjectionWithoutAHostContext()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        Register(host);
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), null);
        await SelectAsync(scope);

        await ClickAsync(scope, "choose");
        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");
        await ClickAsync(scope, "open");

        Assert.Equal("Shipping", Assert.IsType<Camunda7DecisionBinding>(
            adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!)).DecisionRef);
        Assert.Single(host.Opened);
        Assert.True(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task PerEditorServiceOverridesDiWhileMissingServicesFallBack()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var fallbackSearches = 0;
        var fallbackResolutions = 0;
        var overrideSearches = 0;
        var fallback = new DecisionTestHost
        {
            Search = (_, _) =>
            {
                fallbackSearches++;
                return Task.FromResult(BpmnDecisionCatalogResult.Failure(BpmnDecisionLookupStatus.Forbidden));
            },
            Resolve = (_, _) =>
            {
                fallbackResolutions++;
                return Task.FromResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
            },
        };
        var perEditor = new DecisionTestHost
        {
            Search = (_, _) =>
            {
                overrideSearches++;
                return Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([DecisionTestHost.Decision]));
            },
        };
        Register(fallback);
        var context = new FluentBpmnDecisionContext { Catalog = perEditor };
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), context);
        await SelectAsync(scope);

        await ClickAsync(scope, "choose");
        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");
        await ClickAsync(scope, "open");

        Assert.Equal(0, fallbackSearches);
        Assert.Equal(1, overrideSearches);
        Assert.Equal(2, fallbackResolutions);
        Assert.Single(fallback.Opened);
        Assert.Empty(perEditor.Opened);
    }

    [Fact]
    public async Task DynamicReferenceCanBeAuthoredWithoutCatalogOrHostContext()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, null);
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        Assert.Contains("unavailable", scope.Find("[data-decision-search-status]").TextContent, StringComparison.OrdinalIgnoreCase);
        await scope.Find("input[data-decision-field=reference]")
            .InputAsync(new ChangeEventArgs { Value = "${manualDecision}" });

        await ClickAsync(scope, "apply");

        Assert.Equal("${manualDecision}", Assert.IsType<Camunda7DecisionBinding>(
            adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!)).DecisionRef);
        Assert.True(scope.Instance.Session.CanUndo);
        Assert.Empty(scope.FindAll("[data-decision-action=select]"));
    }

    private void Configure(IBpmnDecisionBindingAdapter adapter)
    {
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
    }

    private void Register(DecisionTestHost host)
    {
        Services.AddSingleton<IBpmnDecisionCatalog>(host);
        Services.AddSingleton<IBpmnDecisionResolver>(host);
        Services.AddSingleton<IBpmnDecisionNavigator>(host);
    }

    private static Task SelectAsync(IRenderedComponent<BpmnEditorScope> scope) =>
        scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));

    private static Task ClickAsync(IRenderedComponent<BpmnEditorScope> scope, string action) =>
        scope.Find($"[data-decision-action={action}]").ClickAsync(new MouseEventArgs());
}
