using Bunit;
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Interop;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using StandardBpmnEditor = Hasseware.AspNetCore.Components.Bpmn.BpmnEditor;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class DecisionRegistrationIsolationTests : BunitContext
{
    public DecisionRegistrationIsolationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var module = JSInterop.SetupModule(BpmnInteropContract.ModulePath);
        module.Mode = JSRuntimeMode.Loose;
        var canvas = module.SetupModule("initialize", _ => true);
        canvas.Mode = JSRuntimeMode.Loose;
        canvas.Setup<CanvasInitResult>("getInitResult", _ => true)
            .SetResult(new("instance-1", BpmnInteropContract.Version, 1, true, null));
        Services.AddFluentUIComponents();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothKitsResolveTheirOwnPickerInOneProvider(bool fluentFirst)
    {
        var host = new DecisionTestHost();
        Services.AddSingleton<IBpmnDecisionCatalog>(host);
        Services.AddSingleton<IBpmnDecisionResolver>(host);
        Services.AddSingleton<IBpmnDecisionNavigator>(host);
        if (fluentFirst)
        {
            RegisterFluent();
            RegisterStandard();
        }
        else
        {
            RegisterStandard();
            RegisterFluent();
        }
        RegisterStandard();
        RegisterFluent();

        var standardOptions = new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter());
        var fluentOptions = new BpmnOptions().UseDecisionProfile(new Camunda7DecisionBindingAdapter());
        var standard = Render<StandardBpmnEditor>(parameters => parameters
            .Add(component => component.Document, DecisionTestHost.Document())
            .Add(component => component.Options, standardOptions));
        var fluent = Render<FluentBpmnEditor>(parameters => parameters
            .Add(component => component.Document, DecisionTestHost.Document())
            .Add(component => component.Options, fluentOptions));
        var standardScope = standard.FindComponent<BpmnEditorScope>();
        var fluentScope = fluent.FindComponent<BpmnEditorScope>();
        await SelectAsync(standardScope);
        await SelectAsync(fluentScope);

        Assert.Single(standard.FindComponents<BpmnDecisionPicker>());
        Assert.Empty(standard.FindComponents<FluentBpmnDecisionPicker>());
        Assert.Single(fluent.FindComponents<FluentBpmnDecisionPicker>());
        Assert.Empty(fluent.FindComponents<BpmnDecisionPicker>());
        Assert.Contains("zeebe", standard.Find("[data-decision-profile]").TextContent, StringComparison.Ordinal);
        Assert.Contains("camunda7", fluent.Find("[data-decision-profile]").TextContent, StringComparison.Ordinal);
        Assert.Equal(2, Services.GetServices<IBpmnKitPropertyEditorRegistration>().Count());

        await standard.Find("[data-decision-action=choose]").ClickAsync(new MouseEventArgs());
        await standard.Find("[data-decision-action=select]").ClickAsync(new MouseEventArgs());
        standard.Find("[data-bpmn-decision-picker] input[id$='-result']").Input("result");
        await standard.Find("[data-decision-action=apply]").ClickAsync(new MouseEventArgs());
        await fluent.Find("[data-decision-action=choose]").ClickAsync(new MouseEventArgs());
        await fluent.Find("[data-decision-action=select]").ClickAsync(new MouseEventArgs());
        await fluent.Find("[data-decision-action=apply]").ClickAsync(new MouseEventArgs());

        var standardTask = standardScope.Instance.Session.EditedDocument!.FindFlowNode("Task")!;
        var fluentTask = fluentScope.Instance.Session.EditedDocument!.FindFlowNode("Task")!;
        var zeebeBinding = Assert.IsType<ZeebeDecisionBinding>(new ZeebeDecisionBindingAdapter().Read(standardTask));
        var camundaBinding = Assert.IsType<Camunda7DecisionBinding>(new Camunda7DecisionBindingAdapter().Read(fluentTask));
        Assert.Equal("Shipping", zeebeBinding.DecisionId);
        Assert.Equal("result", zeebeBinding.ResultVariable);
        Assert.Equal("Shipping", camundaBinding.DecisionRef);
        Assert.True(standardScope.Instance.Session.CanUndo);
        Assert.True(fluentScope.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OptingInOneKitDoesNotInstallTheOtherKitsPicker(bool standardIntegration)
    {
        Services.AddBpmnEditor();
        Services.AddFluentBpmnEditor();
        if (standardIntegration) Services.AddBpmnEditorDmn();
        else Services.AddFluentBpmnDecisionIntegration();

        var standardOptions = new BpmnOptions().UseDecisionProfile(new Camunda7DecisionBindingAdapter());
        var fluentOptions = new BpmnOptions().UseDecisionProfile(new Camunda7DecisionBindingAdapter());
        var standard = Render<StandardBpmnEditor>(parameters => parameters
            .Add(component => component.Document, DecisionTestHost.Document())
            .Add(component => component.Options, standardOptions));
        var fluent = Render<FluentBpmnEditor>(parameters => parameters
            .Add(component => component.Document, DecisionTestHost.Document())
            .Add(component => component.Options, fluentOptions));
        var standardScope = standard.FindComponent<BpmnEditorScope>();
        var fluentScope = fluent.FindComponent<BpmnEditorScope>();
        await SelectAsync(standardScope);
        await SelectAsync(fluentScope);

        var entry = new BpmnPropertyEntry("decision", "Decision", BpmnPropertyEntryKind.Text)
        {
            EditorKey = BpmnDecisionPropertyGroupBuilder.PickerEditorKey,
        };
        Assert.Equal(standardIntegration ? typeof(BpmnDecisionPicker) : typeof(BpmnReadOnlyEntry),
            standardScope.Instance.Session.Editors.Resolve(entry));
        Assert.Equal(standardIntegration ? typeof(BpmnReadOnlyEntry) : typeof(FluentBpmnDecisionPicker),
            fluentScope.Instance.Session.Editors.Resolve(entry));
        Assert.Equal(standardIntegration ? 1 : 0, standard.FindComponents<BpmnDecisionPicker>().Count);
        Assert.Equal(standardIntegration ? 0 : 1, fluent.FindComponents<FluentBpmnDecisionPicker>().Count);
    }

    private void RegisterStandard() => Services.AddBpmnEditorDmn();

    private void RegisterFluent()
    {
        Services.AddFluentBpmnEditor();
        Services.AddFluentBpmnDecisionIntegration();
    }

    private static Task SelectAsync(IRenderedComponent<BpmnEditorScope> scope) =>
        scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));
}
