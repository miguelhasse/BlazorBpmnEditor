using Bunit;
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Interop;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class FluentDecisionCompositionTests : BunitContext
{
    public FluentDecisionCompositionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
    }

    [Fact]
    public async Task EditorsInOneProviderUseTheirOwnProfilesForSelectionAndNavigation()
    {
        var camunda = new Camunda7DecisionBindingAdapter();
        var zeebe = new ZeebeDecisionBindingAdapter();
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(camunda));
        Services.AddFluentBpmnDecisionIntegration();
        var zeebeOptions = new BpmnOptions().UseDecisionProfile(zeebe);
        var host = new DecisionTestHost();
        var lookups = new List<BpmnDecisionLookup>();
        host.Resolve = (lookup, _) =>
        {
            lookups.Add(lookup);
            return Task.FromResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        };
        var context = host.Context();
        var camundaScope = DecisionTestHost.Render(this, DecisionTestHost.Document(), context);
        var zeebeScope = DecisionTestHost.Render(this, DecisionTestHost.Document(), context, options: zeebeOptions);
        await SelectAsync(camundaScope);
        await SelectAsync(zeebeScope);

        Assert.Contains("camunda7", camundaScope.Find("[data-decision-profile]").TextContent, StringComparison.Ordinal);
        Assert.Contains("zeebe", zeebeScope.Find("[data-decision-profile]").TextContent, StringComparison.Ordinal);
        await ClickAsync(camundaScope, "choose");
        await ClickAsync(camundaScope, "select");
        await ClickAsync(camundaScope, "apply");
        await ClickAsync(zeebeScope, "choose");
        await ChangeTextAsync(zeebeScope, "result-variable", "result");
        await ClickAsync(zeebeScope, "select");
        await ClickAsync(zeebeScope, "apply");

        var camundaTask = camundaScope.Instance.Session.EditedDocument!.FindFlowNode("Task")!;
        var zeebeTask = zeebeScope.Instance.Session.EditedDocument!.FindFlowNode("Task")!;
        Assert.Equal("Shipping", Assert.IsType<Camunda7DecisionBinding>(camunda.Read(camundaTask)).DecisionRef);
        var zeebeBinding = Assert.IsType<ZeebeDecisionBinding>(zeebe.Read(zeebeTask));
        Assert.Equal("Shipping", zeebeBinding.DecisionId);
        Assert.Equal("result", zeebeBinding.ResultVariable);
        Assert.DoesNotContain(camundaTask.Extras.Extensions,
            extension => extension.Namespace == BpmnExtensionSchemas.ZeebeNamespace);
        Assert.DoesNotContain(zeebeTask.Extras.ForeignAttributes.Keys,
            name => name.StartsWith($"{{{BpmnExtensionSchemas.Camunda7Namespace}}}", StringComparison.Ordinal));

        await ClickAsync(camundaScope, "open");
        await ClickAsync(zeebeScope, "open");
        Assert.Equal(2, host.Opened.Count);
        Assert.Collection(lookups,
            lookup => Assert.IsType<Camunda7DecisionBinding>(lookup.Binding),
            lookup => Assert.IsType<ZeebeDecisionBinding>(lookup.Binding),
            lookup => Assert.IsType<Camunda7DecisionBinding>(lookup.Binding),
            lookup => Assert.IsType<ZeebeDecisionBinding>(lookup.Binding));
        Assert.True(camundaScope.Instance.Session.CanUndo);
        Assert.True(zeebeScope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task SameProfileIdUsesEachSessionsExactConfiguredAdapter()
    {
        var firstAdapter = new VariantAdapter("first");
        var secondAdapter = new VariantAdapter("second");
        Services.AddFluentBpmnEditor(options => ConfigureProfile(options, firstAdapter));
        Services.AddFluentBpmnDecisionIntegration();
        var secondOptions = ConfigureProfile(new BpmnOptions(), secondAdapter);
        var host = new DecisionTestHost();
        var lookups = new List<string>();
        host.Resolve = (lookup, _) =>
        {
            lookups.Add(lookup.DecisionId);
            return Task.FromResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
        };
        var context = host.Context();
        var first = DecisionTestHost.Render(this, DecisionTestHost.Document(), context);
        var second = DecisionTestHost.Render(this, DecisionTestHost.Document(), context, options: secondOptions);
        await SelectAsync(first);
        await SelectAsync(second);

        await ClickAsync(first, "choose");
        await ClickAsync(first, "select");
        await ClickAsync(first, "apply");
        await ClickAsync(second, "choose");
        await ClickAsync(second, "select");
        await ClickAsync(second, "apply");

        Assert.Equal(["first:Shipping", "second:Shipping"], lookups);
        Assert.Equal(1, firstAdapter.Conversions);
        Assert.Equal(1, secondAdapter.Conversions);
        Assert.Equal("first:Shipping", firstAdapter.Read(first.Instance.Session.EditedDocument!.FindFlowNode("Task")!).DecisionReference);
        Assert.Equal("second:Shipping", secondAdapter.Read(second.Instance.Session.EditedDocument!.FindFlowNode("Task")!).DecisionReference);
        Assert.True(first.Instance.Session.CanUndo);
        Assert.True(second.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task FluentCompositeForwardsItsOwnOptionsToDecisionPicker()
    {
        var module = JSInterop.SetupModule(BpmnInteropContract.ModulePath);
        module.Mode = JSRuntimeMode.Loose;
        var canvas = module.SetupModule("initialize", _ => true);
        canvas.Mode = JSRuntimeMode.Loose;
        canvas.Setup<CanvasInitResult>("getInitResult", _ => true)
            .SetResult(new("instance-1", BpmnInteropContract.Version, 1, true, null));
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(new Camunda7DecisionBindingAdapter()));
        Services.AddFluentBpmnDecisionIntegration();
        var zeebeOptions = new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter());
        var document = DecisionTestHost.Document();
        var host = new DecisionTestHost();
        var root = Render<CascadingValue<FluentBpmnDecisionContext>>(parameters => parameters
            .Add(component => component.Value, host.Context())
            .Add(component => component.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<FluentBpmnEditor>(0);
                builder.AddComponentParameter(1, nameof(FluentBpmnEditor.Options), zeebeOptions);
                builder.AddComponentParameter(2, nameof(FluentBpmnEditor.Document), document);
                builder.CloseComponent();
            })));
        var scope = root.FindComponent<BpmnEditorScope>();
        await SelectAsync(scope);

        Assert.Contains("zeebe", root.Find("[data-decision-profile]").TextContent, StringComparison.Ordinal);
        await root.Find("[data-decision-action=choose]").ClickAsync(new MouseEventArgs());
        Assert.Contains("Result variable", root.Markup, StringComparison.Ordinal);
    }

    private static BpmnOptions ConfigureProfile(BpmnOptions options, IBpmnDecisionBindingAdapter adapter)
    {
        options.Extensions.AddSchema(BpmnExtensionSchemas.Camunda7);
        return options.UseDecisionProfile(adapter);
    }

    private static Task SelectAsync(IRenderedComponent<BpmnEditorScope> scope) =>
        scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));

    private static Task ClickAsync(IRenderedComponent<BpmnEditorScope> scope, string action) =>
        scope.Find($"[data-decision-action={action}]").ClickAsync(new MouseEventArgs());

    private static Task ChangeTextAsync(IRenderedComponent<BpmnEditorScope> scope, string field, string value) =>
        scope.Find($"input[data-decision-field={field}]").InputAsync(new ChangeEventArgs { Value = value });

    private sealed record VariantBinding(string? Reference) : BpmnDecisionBinding
    {
        public override string ProfileId => VariantAdapter.Id;
        public override string? DecisionReference => Reference;
        public override bool IsDynamicReference => false;
    }

    private sealed class VariantAdapter(string prefix) : IBpmnDecisionBindingAdapter
    {
        public const string Id = "variant";
        private const string NamespaceUri = "urn:variant";

        public int Conversions { get; private set; }
        public string ProfileId => Id;
        public BpmnExtensionSchema? ExtensionSchema => null;

        public BpmnDecisionBinding Read(BpmnFlowNode task) =>
            new VariantBinding(task.Extras.ForeignAttributes.GetValueOrDefault($"{{{NamespaceUri}}}decision"));

        public BpmnDecisionBinding WithDecision(BpmnDecisionBinding binding, BpmnDecisionReference decision)
        {
            Conversions++;
            return ((VariantBinding)binding) with { Reference = $"{prefix}:{decision.DecisionId}" };
        }

        public IReadOnlyList<BpmnDecisionDiagnostic> Validate(BpmnFlowNode task, BpmnDecisionBinding binding) =>
            string.IsNullOrWhiteSpace(binding.DecisionReference)
                ? [new("VARIANT-REFERENCE", "A reference is required.")] : [];

        public IReadOnlyList<BpmnEditCommand> CreateCommands(BpmnFlowNode task, BpmnDecisionBinding binding) =>
            [new SetForeignAttributeCommand(task.Id, NamespaceUri, "decision", binding.DecisionReference)];
    }
}
