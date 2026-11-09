using Bunit;
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Di;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;
using Microsoft.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Tests;

internal sealed class DecisionTestHost : IBpmnDecisionCatalog, IBpmnDecisionResolver, IBpmnDecisionNavigator
{
    public Func<BpmnDecisionCatalogQuery, CancellationToken, Task<BpmnDecisionCatalogResult>> Search { get; set; } =
        (_, _) => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([Decision]));

    public Func<BpmnDecisionLookup, CancellationToken, Task<BpmnDecisionResolution>> Resolve { get; set; } =
        (_, _) => Task.FromResult(BpmnDecisionResolution.FromCandidates([Decision]));

    public Func<BpmnDecisionNavigationRequest, CancellationToken, Task> Open { get; set; } =
        (_, _) => Task.CompletedTask;

    public List<BpmnDecisionNavigationRequest> Opened { get; } = [];

    public static BpmnDecisionReference Decision { get; } =
        new("doc-1", "urn:decisions", "Shipping", "Shipping cost", "dmn-r2");

    public Task<BpmnDecisionCatalogResult> SearchAsync(BpmnDecisionCatalogQuery query, CancellationToken cancellationToken = default) =>
        Search(query, cancellationToken);

    public Task<BpmnDecisionResolution> ResolveAsync(BpmnDecisionLookup lookup, CancellationToken cancellationToken = default) =>
        Resolve(lookup, cancellationToken);

    public Task OpenAsync(BpmnDecisionNavigationRequest request, CancellationToken cancellationToken = default)
    {
        Opened.Add(request);
        return Open(request, cancellationToken);
    }

    public FluentBpmnDecisionContext Context() => new()
    {
        Catalog = this,
        Resolver = this,
        Navigator = this,
        BpmnRevision = "bpmn-r1",
        CatalogRevision = "catalog-r1",
    };

    public static BpmnDocument Document(BpmnElementExtras? extras = null)
    {
        var document = new BpmnDocumentBuilder()
            .Node("Task", BpmnFlowNodeType.BusinessRuleTask, new Bounds(20, 20, 100, 80))
            .Node("Other", BpmnFlowNodeType.BusinessRuleTask, new Bounds(200, 20, 100, 80))
            .Build();
        return document with
        {
            FlowNodes = document.FlowNodes.Select(node => node.Id == "Task"
                ? node with { Extras = extras ?? BpmnElementExtras.None }
                : node).ToArray(),
        };
    }

    public static RenderFragment Panel(FluentBpmnDecisionContext? context) => builder =>
    {
        builder.OpenComponent<CascadingValue<FluentBpmnDecisionContext>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<>.Value), context);
        builder.AddComponentParameter(2, nameof(CascadingValue<>.ChildContent), (RenderFragment)(child =>
        {
            child.OpenComponent<FluentBpmnPropertyPanel>(0);
            child.CloseComponent();
        }));
        builder.CloseComponent();
    };

    public static IRenderedComponent<BpmnEditorScope> Render(
        BunitContext context, BpmnDocument document, FluentBpmnDecisionContext? host, bool isReadOnly = false,
        BpmnOptions? options = null) =>
        context.Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.IsReadOnly, isReadOnly)
            .Add(component => component.Options, options)
            .Add(component => component.KitDefaults, FluentBpmnDefaults.Kit)
            .Add(component => component.ChildContent, Panel(host)));

    public static void Rerender(IRenderedComponent<BpmnEditorScope> scope, BpmnDocument document,
        FluentBpmnDecisionContext? host, bool isReadOnly = false) =>
        scope.Render(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.IsReadOnly, isReadOnly)
            .Add(component => component.KitDefaults, FluentBpmnDefaults.Kit)
            .Add(component => component.ChildContent, Panel(host)));
}
