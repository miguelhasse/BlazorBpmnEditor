using System.Globalization;
using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class FluentDecisionAccessibilityTests : BunitContext
{
    public FluentDecisionAccessibilityTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
    }

    [Fact]
    public async Task LocalizedFluentControlsExposeLabelsRequiredStateAndLiveResults()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Services.AddSingleton<IStringLocalizer<FluentBpmnDecisionStrings>>(new TranslatedStrings());
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
        var host = new DecisionTestHost
        {
            Search = (_, _) => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([])),
        };
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), host.Context());
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));

        Assert.Contains("Choisir", scope.Find("[data-decision-action=choose]").TextContent, StringComparison.Ordinal);
        await scope.Find("[data-decision-action=choose]").ClickAsync(new MouseEventArgs());

        var region = scope.Find("section.fluent-bpmn-decision-picker");
        Assert.Equal("region", region.GetAttribute("role"));
        Assert.Equal("Liaison de décision", region.GetAttribute("aria-label"));
        var resultVariable = scope.Find("input[data-decision-field=result-variable]");
        Assert.True(resultVariable.HasAttribute("required"));
        Assert.False(resultVariable.HasAttribute("disabled"));
        Assert.Contains("Variable résultat", resultVariable.ParentElement!.TextContent, StringComparison.Ordinal);
        Assert.Equal(TextInputType.Search, scope.FindComponents<FluentTextInput>()
            .Single(component => component.Instance.Label == "Rechercher des décisions").Instance.TextInputType);
        Assert.Equal("search", scope.Find("[data-decision-field=search]").GetAttribute("type"));
        Assert.NotNull(scope.Find("select[data-decision-field=binding]"));
        var status = scope.Find("[data-decision-search-status]");
        Assert.Equal("status", status.GetAttribute("role"));
        Assert.Equal("polite", status.GetAttribute("aria-live"));
        Assert.Contains("Aucune décision", status.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HostCanLocalizeProfileDiagnostics()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Services.AddSingleton<IStringLocalizer<FluentBpmnDecisionStrings>>(new TranslatedStrings());
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
        var host = new DecisionTestHost();
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));
        await scope.Find("[data-decision-action=choose]").ClickAsync(new MouseEventArgs());

        await scope.Find("[data-decision-action=select]").ClickAsync(new MouseEventArgs());
        await scope.Find("[data-decision-action=apply]").ClickAsync(new MouseEventArgs());

        Assert.Contains("Variable obligatoire", scope.Find("[data-decision-edit-status][role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task HostLocalizesPublicActionsAndRevisionAwareResultNames()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Services.AddSingleton<IStringLocalizer<FluentBpmnDecisionStrings>>(new TranslatedStrings());
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), new DecisionTestHost().Context());
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));

        Assert.Equal("Choisir", scope.Find("[data-decision-action=choose]").TextContent.Trim());
        Assert.Equal("Ouvrir la décision liée", scope.Find("[data-decision-action=open]").TextContent.Trim());
        await scope.Find("[data-decision-action=choose]").ClickAsync(new MouseEventArgs());
        Assert.Equal("Appliquer la liaison", scope.Find("[data-decision-action=apply]").TextContent.Trim());
        Assert.Equal("Shipping cost, décision Shipping, espace urn:decisions, document doc-1, révision dmn-r2",
            scope.Find("[data-decision-action=select]").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task CamundaPolicyMarksRequiredFieldsAndAssociatesDiagnostics()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), new DecisionTestHost().Context());
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));
        await scope.Find("[data-decision-action=choose]").ClickAsync(new MouseEventArgs());
        await scope.Find("select[data-decision-field=binding]").ChangeAsync(new ChangeEventArgs { Value = "version" });
        Assert.True(scope.Find("input[data-decision-field=version]").HasAttribute("required"));
        Assert.False(scope.Find("input[data-decision-field=version-tag]").HasAttribute("required"));
        await scope.Find("[data-decision-action=select]").ClickAsync(new MouseEventArgs());
        await scope.Find("[data-decision-action=apply]").ClickAsync(new MouseEventArgs());

        var field = scope.Find("[data-decision-field=version]");
        var status = scope.Find("[data-decision-edit-status][role=alert]");
        Assert.True(field.GetAttribute("aria-invalid") == "true", field.OuterHtml);
        Assert.Equal(status.Id, field.GetAttribute("aria-describedby"));
        Assert.Equal("input", field.LocalName);

        await scope.Find("select[data-decision-field=binding]").ChangeAsync(new ChangeEventArgs { Value = "versionTag" });
        Assert.False(scope.Find("input[data-decision-field=version]").HasAttribute("required"));
        Assert.True(scope.Find("input[data-decision-field=version-tag]").HasAttribute("required"));
        Assert.Null(scope.Find("[data-decision-field=version]").GetAttribute("aria-invalid"));
        await scope.Find("[data-decision-action=apply]").ClickAsync(new MouseEventArgs());
        Assert.Equal("true", scope.Find("[data-decision-field=version-tag]").GetAttribute("aria-invalid"));
    }

    [Fact]
    public async Task ZeebeVersionTagIsRequiredAndLinkedToItsError()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), new DecisionTestHost().Context());
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));
        await scope.Find("[data-decision-action=choose]").ClickAsync(new MouseEventArgs());
        await scope.Find("input[data-decision-field=result-variable]").InputAsync(new ChangeEventArgs { Value = "result" });
        await scope.Find("select[data-decision-field=binding]").ChangeAsync(new ChangeEventArgs { Value = "versionTag" });
        Assert.True(scope.Find("input[data-decision-field=version-tag]").HasAttribute("required"));

        await scope.Find("[data-decision-action=select]").ClickAsync(new MouseEventArgs());
        await scope.Find("[data-decision-action=apply]").ClickAsync(new MouseEventArgs());

        var field = scope.Find("[data-decision-field=version-tag]");
        Assert.Equal("true", field.GetAttribute("aria-invalid"));
        Assert.Equal(scope.Find("[data-decision-edit-status][role=alert]").Id, field.GetAttribute("aria-describedby"));
    }

    [Fact]
    public async Task CamundaUnknownChoicesRemainVisibleAndCannotBeSilentlyOverwritten()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
        var document = DecisionTestHost.Document(new BpmnElementExtras
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}decisionRef"] = "Shipping",
                [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}decisionRefBinding"] = "vendor-binding",
                [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}mapDecisionResult"] = "vendor-mapper",
            },
        });
        var scope = DecisionTestHost.Render(this, document, new DecisionTestHost().Context());
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));
        await scope.Find("[data-decision-action=choose]").ClickAsync(new MouseEventArgs());

        Assert.Equal("vendor-binding", scope.Find("select[data-decision-field=binding] option[value=vendor-binding]").TextContent);
        Assert.Equal("vendor-mapper", scope.Find("select[data-decision-field=mapper] option[value=vendor-mapper]").TextContent);
        await scope.Find("[data-decision-action=select]").ClickAsync(new MouseEventArgs());
        await scope.Find("[data-decision-action=apply]").ClickAsync(new MouseEventArgs());
        var status = scope.Find("[data-decision-edit-status][role=alert]");
        foreach (var name in new[] { "binding", "mapper" })
        {
            var field = scope.Find($"select[data-decision-field={name}]");
            Assert.Equal("true", field.GetAttribute("aria-invalid"));
            Assert.Equal(status.Id, field.GetAttribute("aria-describedby"));
        }
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);

        await scope.Find("select[data-decision-field=binding]").ChangeAsync(new ChangeEventArgs { Value = "latest" });
        await scope.Find("select[data-decision-field=mapper]").ChangeAsync(new ChangeEventArgs { Value = "singleEntry" });
        await scope.Find("[data-decision-action=apply]").ClickAsync(new MouseEventArgs());
        var binding = Assert.IsType<Camunda7DecisionBinding>(adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal("latest", binding.DecisionRefBinding);
        Assert.Equal("singleEntry", binding.MapDecisionResult);
        Assert.True(scope.Instance.Session.CanUndo);
    }

    private sealed class TranslatedStrings : IStringLocalizer<FluentBpmnDecisionStrings>
    {
        private static readonly Dictionary<string, string> Values = new(StringComparer.Ordinal)
        {
            ["Picker.Choose"] = "Choisir",
            ["Picker.Apply"] = "Appliquer la liaison",
            ["Picker.Title"] = "Liaison de décision",
            ["Picker.SearchLabel"] = "Rechercher des décisions",
            ["Picker.ResultVariable"] = "Variable résultat",
            ["Picker.Missing"] = "Aucune décision",
            ["Picker.ResultItemWithRevision"] = "{0}, décision {1}, espace {2}, document {3}, révision {4}",
            ["Open.Button"] = "Ouvrir la décision liée",
            ["Diagnostic.DMN-ZEEBE-RESULT"] = "Variable obligatoire",
        };

        public LocalizedString this[string name] => Values.TryGetValue(name, out var value)
            ? new(name, value) : new(name, name, resourceNotFound: true);

        public LocalizedString this[string name, params object[] arguments]
        {
            get
            {
                var localized = this[name];
                return localized.ResourceNotFound ? localized
                    : new(name, string.Format(CultureInfo.CurrentCulture, localized.Value, arguments));
            }
        }

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
