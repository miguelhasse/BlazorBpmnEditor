using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class HostDecisionProfileTests : DecisionUiTestContext
{
    [Fact]
    public async Task HostTypedEditorSuppliesRequiredProfileFieldWithoutInventingDefaults()
    {
        var adapter = new HostDecisionAdapter();
        RenderFragment<BpmnDecisionDraftEditorContext> template = context => builder =>
        {
            var binding = Assert.IsType<HostDecisionBinding>(context.Binding);
            builder.OpenElement(0, "label");
            builder.AddAttribute(1, "for", "host-tenant");
            builder.AddContent(2, "Host tenant");
            builder.CloseElement();
            builder.OpenElement(3, "input");
            builder.AddAttribute(4, "id", "host-tenant");
            builder.AddAttribute(5, "value", binding.Tenant);
            builder.AddAttribute(6, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(
                this, args => context.BindingChanged.InvokeAsync(binding with { Tenant = args.Value as string })));
            builder.CloseElement();
        };
        var document = Document();
        var (_, editor) = await RenderScopedPanelAsync(adapter, document, bindingEditor: template,
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());
        Assert.Contains("HOST-TENANT", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Same(document, editor.Instance.Session.EditedDocument);

        editor.Find("#host-tenant").Input("tenant-a");
        await Button(editor, "Apply decision binding").ClickAsync(new());

        var binding = Assert.IsType<HostDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("Approve", binding.Reference);
        Assert.Equal("tenant-a", binding.Tenant);
        var lookup = Assert.Single(Host.Lookups);
        Assert.Equal("tenant-a", Assert.IsType<HostDecisionBinding>(lookup.Binding).Tenant);
        Assert.True(editor.Instance.Session.CanUndo);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task HostProfileWithoutCustomEditorKeepsExistingFields()
    {
        var adapter = new HostDecisionAdapter();
        var extras = new BpmnElementExtras
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["{urn:host}decision"] = "Old",
                ["{urn:host}tenant"] = "existing-tenant",
            },
        };
        var document = Document(extras);
        var (_, editor) = await RenderScopedPanelAsync(adapter, document,
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);

        Assert.Contains("Existing host profile fields are retained", editor.Markup, StringComparison.Ordinal);
        await Button(editor, "Apply decision binding").ClickAsync(new());

        var task = editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!;
        var binding = Assert.IsType<HostDecisionBinding>(adapter.Read(task));
        Assert.Equal("Approve", binding.Reference);
        Assert.Equal("existing-tenant", binding.Tenant);
    }

    [Fact]
    public async Task HostEditorCannotReplaceDraftWithAnotherProfile()
    {
        var adapter = new HostDecisionAdapter();
        RenderFragment<BpmnDecisionDraftEditorContext> template = context => builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "type", "button");
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create(this,
                () => context.BindingChanged.InvokeAsync(new ZeebeDecisionBinding(ResultVariable: "wrong"))));
            builder.AddContent(3, "Wrong profile");
            builder.CloseElement();
        };
        var document = Document();
        var (_, editor) = await RenderScopedPanelAsync(adapter, document, bindingEditor: template,
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);

        await Button(editor, "Wrong profile").ClickAsync(new());
        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains("different profile", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task HostDraftThatChangesProfileAfterEditingIsNotMappedOrApplied()
    {
        BpmnDecisionDraftEditorContext? current = null;
        RenderFragment<BpmnDecisionDraftEditorContext> template = context => builder =>
        {
            current = context;
            builder.AddContent(0, "Host binding editor");
        };
        var adapter = new HostDecisionAdapter();
        var document = Document();
        var (_, editor) = await RenderScopedPanelAsync(adapter, document, bindingEditor: template,
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);
        var draft = Assert.IsType<HostDecisionBinding>(Assert.IsType<BpmnDecisionDraftEditorContext>(current).Binding);
        draft.CurrentProfileId = "other";

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains("different profile", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Equal(0, adapter.SelectionCalls);
        Assert.Empty(Host.Lookups);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task HostProfileResolvesTheEngineReferenceProducedByItsAdapter()
    {
        var adapter = new HostDecisionAdapter { PrefixReferenceWithTenant = true };
        var extras = new BpmnElementExtras
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["{urn:host}tenant"] = "tenant-a",
            },
        };
        var (_, editor) = await RenderScopedPanelAsync(adapter, Document(extras),
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Equal("tenant-a::Approve", Assert.Single(Host.Lookups).DecisionId);
        Assert.Equal("tenant-a::Approve",
            Assert.IsType<HostDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!)).Reference);
    }

    [Fact]
    public async Task PerEditorOptionsUseTheirOwnAdapterEvenForTheSameProfileId()
    {
        var globalAdapter = new HostDecisionAdapter();
        var localAdapter = new HostDecisionAdapter { PrefixReferenceWithTenant = true };
        ConfigureServices(globalAdapter, options => options.Extensions.AddZeebe());
        var localOptions = new BpmnOptions();
        localOptions.Extensions.AddZeebe();
        localOptions.UseDecisionProfile(localAdapter);
        var extras = new BpmnElementExtras
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["{urn:host}tenant"] = "tenant-a",
            },
        };
        var document = Document(extras);
        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.Options, localOptions)
            .Add(component => component.KitDefaults, BpmnStandardDefaults.Kit)
            .AddChildContent<BpmnPropertyPanel>());
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());
        await Button(editor, "Open linked decision").ClickAsync(new());

        Assert.Equal(0, globalAdapter.SelectionCalls);
        Assert.Equal(1, localAdapter.SelectionCalls);
        Assert.Equal(2, Host.Lookups.Count);
        Assert.All(Host.Lookups, lookup => Assert.Equal("tenant-a::Approve", lookup.DecisionId));
        Assert.Equal("tenant-a::Approve",
            Assert.IsType<HostDecisionBinding>(localAdapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!)).Reference);
        Assert.Single(Host.Opened);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task AuthorizedBindingIsNotRecomputedByStatefulHostAdapter()
    {
        var adapter = new HostDecisionAdapter { ChangeReferenceOnRepeatedSelection = true };
        var extras = new BpmnElementExtras
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["{urn:host}tenant"] = "tenant-a",
            },
        };
        var (_, editor) = await RenderScopedPanelAsync(adapter, Document(extras),
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Equal(1, adapter.SelectionCalls);
        Assert.Equal("Approve", Assert.Single(Host.Lookups).DecisionId);
        Assert.Equal("Approve",
            Assert.IsType<HostDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!)).Reference);
    }

    [Fact]
    public async Task AuthorizedPlanDoesNotRegenerateCommandsAfterResolution()
    {
        var adapter = new HostDecisionAdapter { ChangeCommandsOnRepeatedPlan = true };
        var extras = new BpmnElementExtras
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["{urn:host}tenant"] = "tenant-a",
            },
        };
        var (_, editor) = await RenderScopedPanelAsync(adapter, Document(extras),
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Equal(1, adapter.CommandCalls);
        Assert.Equal("Approve", Assert.Single(Host.Lookups).DecisionId);
        Assert.Equal("Approve",
            Assert.IsType<HostDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!)).Reference);
    }

    [Fact]
    public async Task LateHostDraftCallbackCannotOverwriteNewerDraft()
    {
        BpmnDecisionDraftEditorContext? current = null;
        RenderFragment<BpmnDecisionDraftEditorContext> template = context => builder =>
        {
            current = context;
            builder.AddContent(0, "Host binding editor");
        };
        var adapter = new HostDecisionAdapter();
        var (_, editor) = await RenderScopedPanelAsync(adapter, bindingEditor: template,
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);
        var stale = Assert.IsType<BpmnDecisionDraftEditorContext>(current);

        await editor.InvokeAsync(() => stale.BindingChanged.InvokeAsync(new HostDecisionBinding(Tenant: "newer")));
        await editor.InvokeAsync(() => stale.BindingChanged.InvokeAsync(new HostDecisionBinding(Tenant: "obsolete")));
        await Button(editor, "Apply decision binding").ClickAsync(new());

        var binding = Assert.IsType<HostDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("newer", binding.Tenant);
    }

    [Fact]
    public async Task HostDraftCallbackCannotChangeBindingWhileResolutionIsPending()
    {
        BpmnDecisionDraftEditorContext? current = null;
        RenderFragment<BpmnDecisionDraftEditorContext> template = context => builder =>
        {
            current = context;
            builder.AddContent(0, "Host binding editor");
        };
        var source = new TaskCompletionSource<BpmnDecisionResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        Host.Resolve = (_, cancellation) =>
        {
            token = cancellation;
            return source.Task;
        };
        var adapter = new HostDecisionAdapter();
        var extras = new BpmnElementExtras
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["{urn:host}tenant"] = "original",
            },
        };
        var (_, editor) = await RenderScopedPanelAsync(adapter, Document(extras), bindingEditor: template,
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);
        var pending = Button(editor, "Apply decision binding").ClickAsync(new());
        editor.WaitForAssertion(() => Assert.True(editor.Find("[data-bpmn-decision-picker] fieldset").HasAttribute("disabled")));

        var duringApply = Assert.IsType<BpmnDecisionDraftEditorContext>(current);
        await editor.InvokeAsync(() => duringApply.BindingChanged.InvokeAsync(new HostDecisionBinding(Tenant: "late")));
        Assert.False(token.IsCancellationRequested);
        source.SetResult(BpmnDecisionResolution.FromCandidates([Decision]));
        await pending;

        var binding = Assert.IsType<HostDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("Approve", binding.Reference);
        Assert.Equal("original", binding.Tenant);
    }

    [Fact]
    public async Task HostDraftCallbackFromOldRevisionCannotChangeReopenedDraft()
    {
        BpmnDecisionDraftEditorContext? current = null;
        RenderFragment<BpmnDecisionDraftEditorContext> template = context => builder =>
        {
            current = context;
            builder.AddContent(0, "Host binding editor");
        };
        var adapter = new HostDecisionAdapter();
        var (integration, editor) = await RenderScopedPanelAsync(adapter, bindingEditor: template,
            configure: options => options.Extensions.AddZeebe());
        await ChooseAsync(editor);
        var stale = Assert.IsType<BpmnDecisionDraftEditorContext>(current);

        integration.Render(parameters => parameters.Add(component => component.SourceRevision, "bpmn-v2"));
        await ChooseAsync(editor);
        var fresh = Assert.IsType<BpmnDecisionDraftEditorContext>(current);
        await editor.InvokeAsync(() => fresh.BindingChanged.InvokeAsync(new HostDecisionBinding(Tenant: "current")));
        await editor.InvokeAsync(() => stale.BindingChanged.InvokeAsync(new HostDecisionBinding(Tenant: "obsolete")));
        await Button(editor, "Apply decision binding").ClickAsync(new());

        var binding = Assert.IsType<HostDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("current", binding.Tenant);
    }

    private sealed record HostDecisionBinding(string? Reference = null, string? Tenant = null) : BpmnDecisionBinding
    {
        public string CurrentProfileId { get; set; } = HostDecisionAdapter.Id;

        public override string ProfileId => CurrentProfileId;

        public override string? DecisionReference => Reference;

        public override bool IsDynamicReference => false;
    }

    private sealed class HostDecisionAdapter : IBpmnDecisionBindingAdapter
    {
        public const string Id = "host-test";

        public bool PrefixReferenceWithTenant { get; init; }

        public bool ChangeReferenceOnRepeatedSelection { get; init; }

        public bool ChangeCommandsOnRepeatedPlan { get; init; }

        public int SelectionCalls { get; private set; }

        public int CommandCalls { get; private set; }

        public string ProfileId => Id;

        public BpmnExtensionSchema? ExtensionSchema => null;

        public BpmnDecisionBinding Read(BpmnFlowNode task) => new HostDecisionBinding(
            task.Extras.ForeignAttributes.GetValueOrDefault("{urn:host}decision"),
            task.Extras.ForeignAttributes.GetValueOrDefault("{urn:host}tenant"));

        public BpmnDecisionBinding WithDecision(BpmnDecisionBinding binding, BpmnDecisionReference decision)
        {
            SelectionCalls++;
            var hostBinding = (HostDecisionBinding)binding;
            return hostBinding with
            {
                Reference = ChangeReferenceOnRepeatedSelection && SelectionCalls > 1
                    ? "unresolved-other-decision"
                    : PrefixReferenceWithTenant ? $"{hostBinding.Tenant}::{decision.DecisionId}" : decision.DecisionId,
            };
        }

        public IReadOnlyList<BpmnDecisionDiagnostic> Validate(BpmnFlowNode task, BpmnDecisionBinding binding) =>
            binding is HostDecisionBinding { Tenant.Length: > 0 }
                ? []
                : [new("HOST-TENANT", "A host tenant is required.", "tenant")];

        public IReadOnlyList<BpmnEditCommand> CreateCommands(BpmnFlowNode task, BpmnDecisionBinding binding)
        {
            CommandCalls++;
            var before = (HostDecisionBinding)Read(task);
            var after = (HostDecisionBinding)binding;
            if (ChangeCommandsOnRepeatedPlan && CommandCalls > 1)
            {
                after = after with { Reference = "unresolved-other-decision" };
            }

            var commands = new List<BpmnEditCommand>();
            if (before.Reference != after.Reference)
            {
                commands.Add(new SetForeignAttributeCommand(task.Id, "urn:host", "decision", after.Reference));
            }

            if (before.Tenant != after.Tenant)
            {
                commands.Add(new SetForeignAttributeCommand(task.Id, "urn:host", "tenant", after.Tenant));
            }

            return commands;
        }
    }
}
