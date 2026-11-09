using AngleSharp.Dom;
using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Di;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public abstract class DecisionUiTestContext : BunitContext
{
    protected const string TaskId = "Task";
    protected const string OtherTaskId = "Other";
    protected static readonly BpmnDecisionReference Decision =
        new("document-a", "urn:decisions", "Approve", "Approve order", "dmn-v1");

    protected DecisionHost Host { get; } = new();

    protected async Task<IRenderedComponent<BpmnEditorScope>> RenderPanelAsync(
        IBpmnDecisionBindingAdapter adapter,
        BpmnDocument? document = null,
        bool readOnly = false,
        Action<BpmnOptions>? configure = null)
    {
        ConfigureServices(adapter, configure);
        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document ?? Document())
            .Add(component => component.IsReadOnly, readOnly)
            .Add(component => component.KitDefaults, BpmnStandardDefaults.Kit)
            .AddChildContent<BpmnPropertyPanel>());
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));
        return editor;
    }

    protected async Task<(IRenderedComponent<BpmnDecisionIntegrationScope> Integration, IRenderedComponent<BpmnEditorScope> Editor)>
        RenderScopedPanelAsync(
            IBpmnDecisionBindingAdapter adapter,
            BpmnDocument? document = null,
            bool readOnly = false,
            RenderFragment<BpmnDecisionDraftEditorContext>? bindingEditor = null,
            Action<BpmnOptions>? configure = null)
    {
        ConfigureServices(adapter, configure);
        var integration = Render<BpmnDecisionIntegrationScope>(parameters => parameters
            .Add(component => component.SourceRevision, "bpmn-v1")
            .Add(component => component.CatalogRevision, "catalog-v1")
            .Add(component => component.BindingEditor, bindingEditor)
            .AddChildContent<BpmnEditorScope>(editor => editor
                .Add(component => component.Document, document ?? Document())
                .Add(component => component.IsReadOnly, readOnly)
                .Add(component => component.KitDefaults, BpmnStandardDefaults.Kit)
                .AddChildContent<BpmnPropertyPanel>()));
        var renderedEditor = integration.FindComponent<BpmnEditorScope>();
        await renderedEditor.InvokeAsync(() => renderedEditor.Instance.Session.SetSelectionAsync([TaskId]));
        return (integration, renderedEditor);
    }

    protected void ConfigureServices(IBpmnDecisionBindingAdapter adapter, Action<BpmnOptions>? configure = null)
    {
        Services.AddSingleton<IBpmnDecisionCatalog>(Host);
        Services.AddSingleton<IBpmnDecisionResolver>(Host);
        Services.AddSingleton<IBpmnDecisionNavigator>(Host);
        Services.AddBpmnEditorDmn();
        Services.AddBpmnEditor(options =>
        {
            configure?.Invoke(options);
            options.UseDecisionProfile(adapter);
        });
    }

    protected static BpmnDocument Document(BpmnElementExtras? extras = null)
    {
        var document = new BpmnDocumentBuilder()
            .Node(TaskId, BpmnFlowNodeType.BusinessRuleTask, new Bounds(20, 20, 100, 80))
            .Node(OtherTaskId, BpmnFlowNodeType.BusinessRuleTask, new Bounds(200, 20, 100, 80))
            .Build();
        return extras is null ? document : document with
        {
            FlowNodes = document.FlowNodes.Select(node => node.Id == TaskId ? node with { Extras = extras } : node).ToArray(),
        };
    }

    protected static BpmnElementExtras CamundaBinding(string decisionId = "Old") => new()
    {
        ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}decisionRef"] = decisionId,
        },
    };

    protected static BpmnElementExtras ZeebeWorker() => new()
    {
        Extensions =
        [
            new(BpmnExtensionSchemas.ZeebeNamespace, "taskDefinition",
                new Dictionary<string, string> { ["type"] = "worker" }, []),
        ],
    };

    protected static IElement Button(IRenderedComponent<BpmnEditorScope> root, string text) =>
        root.FindAll("button").Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));

    protected static IElement DecisionButton(IRenderedComponent<BpmnEditorScope> root, BpmnDecisionReference decision) =>
        root.FindAll("[data-bpmn-decision-picker] ul button")
            .Single(button => button.GetAttribute("aria-label")?.Contains(decision.DocumentId, StringComparison.Ordinal) == true);

    protected static async Task ChooseAsync(IRenderedComponent<BpmnEditorScope> editor, BpmnDecisionReference? decision = null)
    {
        await Button(editor, "Choose decision").ClickAsync(new());
        await DecisionButton(editor, decision ?? Decision).ClickAsync(new());
    }

    public sealed class DecisionHost : IBpmnDecisionCatalog, IBpmnDecisionResolver, IBpmnDecisionNavigator
    {
        public Func<BpmnDecisionCatalogQuery, CancellationToken, Task<BpmnDecisionCatalogResult>> Search { get; set; } =
            (_, _) => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([Decision]));

        public Func<BpmnDecisionLookup, CancellationToken, Task<BpmnDecisionResolution>> Resolve { get; set; } =
            (_, _) => Task.FromResult(BpmnDecisionResolution.FromCandidates([Decision]));

        public Func<BpmnDecisionNavigationRequest, CancellationToken, Task> Navigate { get; set; } =
            (_, _) => Task.CompletedTask;

        public List<BpmnDecisionLookup> Lookups { get; } = [];

        public List<BpmnDecisionNavigationRequest> Opened { get; } = [];

        public Task<BpmnDecisionCatalogResult> SearchAsync(BpmnDecisionCatalogQuery query, CancellationToken cancellationToken = default) =>
            Search(query, cancellationToken);

        public Task<BpmnDecisionResolution> ResolveAsync(BpmnDecisionLookup lookup, CancellationToken cancellationToken = default)
        {
            Lookups.Add(lookup);
            return Resolve(lookup, cancellationToken);
        }

        public Task OpenAsync(BpmnDecisionNavigationRequest request, CancellationToken cancellationToken = default)
        {
            Opened.Add(request);
            return Navigate(request, cancellationToken);
        }
    }
}
