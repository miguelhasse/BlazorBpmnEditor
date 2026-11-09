using Bunit;
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class FluentDecisionHostProfileTests : BunitContext
{
    public FluentDecisionHostProfileTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
    }

    [Fact]
    public async Task HostDraftEditorSuppliesRequiredFieldsAndPreservesExistingHostData()
    {
        var adapter = new HostAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        BpmnDecisionLookup? lookup = null;
        host.Resolve = (value, _) =>
        {
            lookup = value;
            return Task.FromResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        };
        var context = host.Context() with { CustomDraftEditor = HostEditor };
        var document = DecisionTestHost.Document(new BpmnElementExtras
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [$"{{{HostAdapter.NamespaceUri}}}tenant"] = "existing-tenant",
            },
        });
        var scope = DecisionTestHost.Render(this, document, context);
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");
        Assert.Contains("Host policy is required", scope.Markup, StringComparison.Ordinal);
        Assert.Same(document, scope.Instance.Session.EditedDocument);

        await ChangeTextAsync(scope, "Host policy", "pinned");
        await ClickAsync(scope, "apply");
        var session = scope.Instance.Session;
        var binding = Assert.IsType<HostBinding>(adapter.Read(session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal("existing-tenant:Shipping", binding.DecisionId);
        Assert.Equal("existing-tenant", binding.Tenant);
        Assert.Equal("pinned", binding.Policy);
        Assert.Equal("existing-tenant:Shipping", lookup!.DecisionId);
        Assert.Null(lookup.DocumentId);
        Assert.Null(lookup.ModelNamespace);
        Assert.Equal("pinned", Assert.IsType<HostBinding>(lookup.Binding).Policy);
        await scope.InvokeAsync(session.UndoAsync);
        Assert.Same(document, session.EditedDocument);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public async Task MissingHostDraftEditorDoesNotInventRequiredFields()
    {
        var adapter = new HostAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        Assert.Contains("host-provided draft editor", scope.Markup, StringComparison.Ordinal);
        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");
        Assert.Contains("Host tenant is required", scope.Markup, StringComparison.Ordinal);
        Assert.Contains("Host policy is required", scope.Markup, StringComparison.Ordinal);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task SelectedHostBindingIsResolvedAndAppliedWithoutRecomputingIt()
    {
        var calls = 0;
        var adapter = new HostAdapter
        {
            Selection = (draft, decision) => draft with
            {
                DecisionId = ++calls == 1 ? $"{draft.Tenant}:{decision.DecisionId}" : "different-reference",
            },
        };
        Configure(adapter);
        var host = new DecisionTestHost();
        BpmnDecisionLookup? lookup = null;
        host.Resolve = (value, _) =>
        {
            lookup = value;
            return Task.FromResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        };
        var scope = DecisionTestHost.Render(this, ReadyHostDocument(), host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        Assert.Equal(1, calls);
        Assert.Equal("tenant:Shipping", lookup!.DecisionId);
        var binding = Assert.IsType<HostBinding>(adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal(lookup.DecisionId, binding.DecisionId);
        Assert.True(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task SelectedHostBindingAppliesTheExactPreparedCommandsAfterResolution()
    {
        var validations = 0;
        var commandPreparations = 0;
        var adapter = new HostAdapter
        {
            Validation = (task, binding) =>
            {
                if (binding.DecisionId is null
                    || task.Extras.ForeignAttributes.ContainsKey($"{{{HostAdapter.NamespaceUri}}}decision")) return [];
                return ++validations == 1 ? [] : [new("HOST-STATE", "Adapter validation ran again.")];
            },
            Commands = (task, binding) =>
            {
                commandPreparations++;
                return [new SetForeignAttributeCommand(task.Id, HostAdapter.NamespaceUri, "decision", binding.DecisionId)];
            },
        };
        Configure(adapter);
        var host = new DecisionTestHost();
        BpmnDecisionLookup? lookup = null;
        host.Resolve = (value, _) =>
        {
            lookup = value;
            return Task.FromResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        };
        var scope = DecisionTestHost.Render(this, ReadyHostDocument(), host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        Assert.Equal(1, validations);
        Assert.Equal(1, commandPreparations);
        var binding = Assert.IsType<HostBinding>(adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal(lookup!.DecisionId, binding.DecisionId);
        Assert.True(scope.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData("dynamic")]
    [InlineData("empty")]
    [InlineData("profile")]
    public async Task InvalidSelectedHostReferenceCannotBypassResolution(string invalidKind)
    {
        var adapter = new HostAdapter
        {
            Selection = (_, _) => invalidKind switch
            {
                "dynamic" => new InvalidHostBinding("=expression", true, HostAdapter.Id),
                "empty" => new InvalidHostBinding("", false, HostAdapter.Id),
                _ => new InvalidHostBinding("Shipping", false, "other-profile"),
            },
        };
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
        var document = ReadyHostDocument();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        Assert.False(resolved);
        Assert.Contains("non-empty static reference", scope.Find("[data-decision-edit-status][role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task MutatedHostDraftProfileIsRejectedBeforeSelection()
    {
        var adapter = new HostAdapter();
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
        FluentBpmnDecisionDraftContext? editor = null;
        var context = host.Context() with
        {
            CustomDraftEditor = draft =>
            {
                editor = draft;
                return _ => { };
            },
        };
        var document = ReadyHostDocument();
        var scope = DecisionTestHost.Render(this, document, context);
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        var mutableDraft = new MutableHostBinding();
        await scope.InvokeAsync(() => editor!.OnChanged.InvokeAsync(mutableDraft));
        mutableDraft.Profile = "other-profile";

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        Assert.False(resolved);
        Assert.Contains("does not match the selected profile",
            scope.Find("[data-decision-edit-status][role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task StaleHostDraftCallbackCannotModifyANewSelection()
    {
        var adapter = new HostAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        FluentBpmnDecisionDraftContext? oldDraft = null;
        var context = host.Context() with
        {
            CustomDraftEditor = draft =>
            {
                oldDraft = draft;
                return _ => { };
            },
        };
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, context);
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        Assert.NotNull(oldDraft);

        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Other"]));
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));
        await scope.InvokeAsync(() => oldDraft!.OnChanged.InvokeAsync(new HostBinding("Wrong", "wrong", "wrong")));
        await ClickAsync(scope, "choose");
        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        Assert.Contains("Host tenant is required", scope.Markup, StringComparison.Ordinal);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task OlderHostDraftCallbackCannotOverwriteNewerFields()
    {
        var adapter = new HostAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var snapshots = new List<FluentBpmnDecisionDraftContext>();
        var context = host.Context() with
        {
            CustomDraftEditor = draft =>
            {
                snapshots.Add(draft);
                return _ => { };
            },
        };
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), context);
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        var first = snapshots[^1];
        await scope.InvokeAsync(() => first.OnChanged.InvokeAsync(new HostBinding(null, "tenant", "old")));
        var newer = snapshots[^1];
        await scope.InvokeAsync(() => newer.OnChanged.InvokeAsync(new HostBinding(null, "tenant", "new")));

        await scope.InvokeAsync(() => first.OnChanged.InvokeAsync(new HostBinding(null, "stale", "stale")));
        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        var binding = Assert.IsType<HostBinding>(adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal("tenant", binding.Tenant);
        Assert.Equal("new", binding.Policy);
        Assert.Equal("tenant:Shipping", binding.DecisionId);
    }

    [Fact]
    public async Task HostDraftSeesStagedDecisionAndRejectsCallbacksFromBeforeSelection()
    {
        var adapter = new HostAdapter();
        Configure(adapter);
        var snapshots = new List<FluentBpmnDecisionDraftContext>();
        var context = new DecisionTestHost().Context() with
        {
            CustomDraftEditor = draft =>
            {
                snapshots.Add(draft);
                return _ => { };
            },
        };
        var scope = DecisionTestHost.Render(this, ReadyHostDocument(), context);
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        var beforeSelection = snapshots[^1];
        Assert.Null(beforeSelection.Decision);

        await ClickAsync(scope, "select");
        var selected = snapshots[^1];
        Assert.Equal(DecisionTestHost.Decision, selected.Decision);
        await scope.InvokeAsync(() => beforeSelection.OnChanged.InvokeAsync(new HostBinding("Wrong", "wrong", "wrong")));
        var draft = Assert.IsType<HostBinding>(selected.Draft);
        await scope.InvokeAsync(() => selected.OnChanged.InvokeAsync(draft with { Policy = "selected-policy" }));
        await ClickAsync(scope, "apply");

        var saved = Assert.IsType<HostBinding>(adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal("tenant:Shipping", saved.DecisionId);
        Assert.Equal("tenant", saved.Tenant);
        Assert.Equal("selected-policy", saved.Policy);
    }

    [Fact]
    public async Task CustomDraftEditorCanOverrideBuiltInProfileFields()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        FluentBpmnDecisionDraftContext? snapshot = null;
        var context = new DecisionTestHost().Context() with
        {
            CustomDraftEditor = draft =>
            {
                snapshot = draft;
                return builder => builder.AddContent(0, "Custom Camunda fields");
            },
        };
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), context);
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        Assert.Contains("Custom Camunda fields", scope.Markup, StringComparison.Ordinal);
        Assert.Empty(scope.FindAll("[data-decision-field=reference]"));
        Assert.NotNull(snapshot);
        var binding = Assert.IsType<Camunda7DecisionBinding>(snapshot.Draft);
        await scope.InvokeAsync(() => snapshot.OnChanged.InvokeAsync(binding with { DecisionRef = "${chosenDecision}" }));

        await ClickAsync(scope, "apply");

        Assert.Equal("${chosenDecision}", Assert.IsType<Camunda7DecisionBinding>(
            adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!)).DecisionRef);
        Assert.True(scope.Instance.Session.CanUndo);
    }

    private static RenderFragment HostEditor(FluentBpmnDecisionDraftContext context) => builder =>
    {
        var binding = (HostBinding)context.Draft;
        builder.OpenComponent<FluentTextInput>(0);
        builder.AddComponentParameter(1, nameof(FluentTextInput.Label), "Host tenant");
        builder.AddComponentParameter(2, nameof(FluentTextInput.Value), binding.Tenant);
        builder.AddComponentParameter(3, nameof(FluentTextInput.ValueChanged),
            EventCallback.Factory.Create<string?>(context,
                value => context.OnChanged.InvokeAsync(binding with { Tenant = value })));
        builder.CloseComponent();
        builder.OpenComponent<FluentTextInput>(4);
        builder.AddComponentParameter(5, nameof(FluentTextInput.Label), "Host policy");
        builder.AddComponentParameter(6, nameof(FluentTextInput.Value), binding.Policy);
        builder.AddComponentParameter(7, nameof(FluentTextInput.ValueChanged),
            EventCallback.Factory.Create<string?>(context,
                value => context.OnChanged.InvokeAsync(binding with { Policy = value })));
        builder.CloseComponent();
    };

    private void Configure(IBpmnDecisionBindingAdapter adapter)
    {
        Services.AddFluentBpmnEditor(options =>
        {
            options.Extensions.AddSchema(BpmnExtensionSchemas.Camunda7);
            options.UseDecisionProfile(adapter);
        });
        Services.AddFluentBpmnDecisionIntegration();
    }

    private static BpmnDocument ReadyHostDocument() => DecisionTestHost.Document(new BpmnElementExtras
    {
        ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [$"{{{HostAdapter.NamespaceUri}}}tenant"] = "tenant",
            [$"{{{HostAdapter.NamespaceUri}}}policy"] = "pinned",
        },
    });

    private static Task SelectAsync(IRenderedComponent<BpmnEditorScope> scope) =>
        scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));

    private static Task ClickAsync(IRenderedComponent<BpmnEditorScope> scope, string action) =>
        scope.Find($"[data-decision-action={action}]").ClickAsync(new MouseEventArgs());

    private static Task ChangeTextAsync(IRenderedComponent<BpmnEditorScope> scope, string label, string value)
    {
        var input = scope.FindComponents<FluentTextInput>().Single(component => component.Instance.Label == label);
        return input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync(value));
    }

    private sealed record HostBinding(string? DecisionId, string? Tenant, string? Policy) : BpmnDecisionBinding
    {
        public override string ProfileId => HostAdapter.Id;
        public override string? DecisionReference => DecisionId;
        public override bool IsDynamicReference => false;
    }

    private sealed record InvalidHostBinding(string? Reference, bool Dynamic, string Profile) : BpmnDecisionBinding
    {
        public override string ProfileId => Profile;
        public override string? DecisionReference => Reference;
        public override bool IsDynamicReference => Dynamic;
    }

    private sealed record MutableHostBinding : BpmnDecisionBinding
    {
        public string Profile { get; set; } = HostAdapter.Id;
        public override string ProfileId => Profile;
        public override string? DecisionReference => null;
        public override bool IsDynamicReference => false;
    }

    private sealed class HostAdapter : IBpmnDecisionBindingAdapter
    {
        public const string Id = "host-profile";
        public const string NamespaceUri = "urn:host";

        public Func<HostBinding, BpmnDecisionReference, BpmnDecisionBinding>? Selection { get; init; }
        public Func<BpmnFlowNode, HostBinding, IReadOnlyList<BpmnDecisionDiagnostic>>? Validation { get; init; }
        public Func<BpmnFlowNode, HostBinding, IReadOnlyList<BpmnEditCommand>>? Commands { get; init; }

        public string ProfileId => Id;
        public BpmnExtensionSchema? ExtensionSchema => null;

        public BpmnDecisionBinding Read(BpmnFlowNode task) => new HostBinding(
            Attribute(task, "decision"), Attribute(task, "tenant"), Attribute(task, "policy"));

        public BpmnDecisionBinding WithDecision(BpmnDecisionBinding binding, BpmnDecisionReference decision)
        {
            var host = (HostBinding)binding;
            return Selection?.Invoke(host, decision) ?? host with { DecisionId = host.Tenant + ":" + decision.DecisionId };
        }

        public IReadOnlyList<BpmnDecisionDiagnostic> Validate(BpmnFlowNode task, BpmnDecisionBinding binding)
        {
            var host = (HostBinding)binding;
            if (Validation is not null) return Validation(task, host);
            var issues = new List<BpmnDecisionDiagnostic>();
            if (string.IsNullOrWhiteSpace(host.DecisionId)) issues.Add(new("HOST-DECISION", "Host decision is required."));
            if (string.IsNullOrWhiteSpace(host.Tenant)) issues.Add(new("HOST-TENANT", "Host tenant is required."));
            if (string.IsNullOrWhiteSpace(host.Policy)) issues.Add(new("HOST-POLICY", "Host policy is required."));
            return issues;
        }

        public IReadOnlyList<BpmnEditCommand> CreateCommands(BpmnFlowNode task, BpmnDecisionBinding binding)
        {
            var host = (HostBinding)binding;
            if (Commands is not null) return Commands(task, host);
            var before = (HostBinding)Read(task);
            var commands = new List<BpmnEditCommand>();
            Add("decision", before.DecisionId, host.DecisionId);
            Add("tenant", before.Tenant, host.Tenant);
            Add("policy", before.Policy, host.Policy);
            return commands;

            void Add(string name, string? previous, string? value)
            {
                if (!string.Equals(previous, value, StringComparison.Ordinal))
                {
                    commands.Add(new SetForeignAttributeCommand(task.Id, NamespaceUri, name, value));
                }
            }
        }

        private static string? Attribute(BpmnFlowNode task, string name) =>
            task.Extras.ForeignAttributes.GetValueOrDefault($"{{{NamespaceUri}}}{name}");
    }
}
