using Bunit;
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class FluentDecisionPickerTests : BunitContext
{
    public FluentDecisionPickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
    }

    [Fact]
    public async Task RegistrationIsKitSpecificAndExplicitHostEditorWins()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), host.Context());
        await SelectAsync(scope);
        var options = new BpmnOptions().UseDecisionProfile(adapter);
        var entry = new BpmnPropertyEntry("decision", "Decision", BpmnPropertyEntryKind.Text)
        {
            EditorKey = BpmnDecisionPropertyGroupBuilder.PickerEditorKey,
        };

        Assert.Equal(typeof(FluentBpmnDecisionPicker),
            scope.Instance.Session.Editors.Resolve(entry));
        Assert.Equal(typeof(BpmnReadOnlyEntry),
            options.Properties.Editors.WithKitDefaults(FluentBpmnDefaults.Kit.Editors).Resolve(entry));
        options.Properties.Editors.AddEditor<CustomEditor>(BpmnDecisionPropertyGroupBuilder.PickerEditorKey);
        var hostOverride = DecisionTestHost.Render(this, DecisionTestHost.Document(), host.Context(), options: options);
        await SelectAsync(hostOverride);
        Assert.Equal(typeof(CustomEditor), hostOverride.Instance.Session.Editors.Resolve(entry));
        Assert.Single(hostOverride.FindComponents<CustomEditor>());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PickerRegistrationIsIsolatedBetweenServiceProviders(bool optInFirst, bool overrideOptions)
    {
        using var optedIn = new BunitContext();
        using var profileOnly = new BunitContext();
        optedIn.JSInterop.Mode = JSRuntimeMode.Loose;
        profileOnly.JSInterop.Mode = JSRuntimeMode.Loose;
        optedIn.Services.AddFluentUIComponents();
        profileOnly.Services.AddFluentUIComponents();

        void ConfigureOptedIn()
        {
            optedIn.Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(new Camunda7DecisionBindingAdapter()));
            optedIn.Services.AddFluentBpmnDecisionIntegration();
        }

        void ConfigureProfileOnly() =>
            profileOnly.Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(new Camunda7DecisionBindingAdapter()));

        var optedOptions = overrideOptions ? new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter()) : null;
        var profileOptions = overrideOptions ? new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter()) : null;
        var host = new DecisionTestHost();
        var document = DecisionTestHost.Document();
        IRenderedComponent<BpmnEditorScope> first;
        IRenderedComponent<BpmnEditorScope> second;
        if (optInFirst)
        {
            ConfigureOptedIn();
            first = DecisionTestHost.Render(optedIn, document, host.Context(), options: optedOptions);
            ConfigureProfileOnly();
            second = DecisionTestHost.Render(profileOnly, document, host.Context(), options: profileOptions);
        }
        else
        {
            ConfigureProfileOnly();
            second = DecisionTestHost.Render(profileOnly, document, host.Context(), options: profileOptions);
            ConfigureOptedIn();
            first = DecisionTestHost.Render(optedIn, document, host.Context(), options: optedOptions);
        }
        await SelectAsync(first);
        await SelectAsync(second);

        var entry = new BpmnPropertyEntry("decision", "Decision", BpmnPropertyEntryKind.Text)
        {
            EditorKey = BpmnDecisionPropertyGroupBuilder.PickerEditorKey,
        };
        Assert.Equal(typeof(FluentBpmnDecisionPicker), first.Instance.Session.Editors.Resolve(entry));
        Assert.Single(first.FindComponents<FluentBpmnDecisionPicker>());
        Assert.Equal(typeof(BpmnReadOnlyEntry), second.Instance.Session.Editors.Resolve(entry));
        Assert.Contains(second.FindComponents<BpmnReadOnlyEntry>(),
            component => component.Instance.Context.Entry.Id == "dmn:reference");
        Assert.Empty(second.FindComponents<FluentBpmnDecisionPicker>());
        Assert.Empty(second.FindAll("[data-bpmn-decision-picker], [data-bpmn-decision-open]"));
    }

    [Fact]
    public async Task ZeebeSelectionRequiresResultVariableAndCreatesOneUndoStep()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);

        Assert.Single(scope.FindComponents<FluentBpmnDecisionPicker>());
        await ClickAsync(scope, "choose");
        Assert.Contains("Shipping cost", scope.Markup, StringComparison.Ordinal);
        Assert.Contains("doc-1", scope.Markup, StringComparison.Ordinal);
        Assert.Contains("urn:decisions", scope.Markup, StringComparison.Ordinal);
        Assert.Single(scope.FindAll("select[data-decision-field=binding]"));

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");
        Assert.Contains("result variable is required", scope.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.False(scope.Instance.Session.CanUndo);
        Assert.Same(document, scope.Instance.Session.EditedDocument);

        await ChangeTextAsync(scope, "result-variable", "shippingResult");
        await ClickAsync(scope, "apply");
        var session = scope.Instance.Session;
        var binding = Assert.IsType<ZeebeDecisionBinding>(adapter.Read(session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal("Shipping", binding.DecisionId);
        Assert.Equal("shippingResult", binding.ResultVariable);
        Assert.Null(binding.BindingType);
        Assert.True(session.CanUndo);

        await scope.InvokeAsync(session.UndoAsync);
        Assert.Same(document, session.EditedDocument);
        Assert.False(session.CanUndo);
        Assert.True(session.CanRedo);
    }

    [Fact]
    public async Task ResultSelectionIsStagedAndAccessibleUntilExplicitApply()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var document = DecisionTestHost.Document();
        var second = new BpmnDecisionReference("doc-1", "urn:decisions", "Shipping", "Shipping cost", "dmn-r3");
        var resolutions = 0;
        var host = new DecisionTestHost
        {
            Search = (_, _) => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([DecisionTestHost.Decision, second])),
            Resolve = (_, _) =>
            {
                resolutions++;
                return Task.FromResult(BpmnDecisionResolution.FromCandidates([DecisionTestHost.Decision]));
            },
        };
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        var results = scope.FindAll("[data-decision-results] [data-decision-action=select]");
        Assert.Equal(2, results.Count);
        Assert.Equal("Shipping cost, decision Shipping, namespace urn:decisions, document doc-1, authoring revision dmn-r2",
            results[0].GetAttribute("aria-label"));
        Assert.Equal("false", results[0].GetAttribute("aria-pressed"));

        await results[0].ClickAsync(new MouseEventArgs());
        Assert.Equal("true", scope.FindAll("[data-decision-action=select]")[0].GetAttribute("aria-pressed"));
        Assert.Contains("dmn-r2", scope.Find("[data-decision-selected]").TextContent, StringComparison.Ordinal);
        await scope.FindAll("[data-decision-action=select]")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal("false", scope.FindAll("[data-decision-action=select]")[0].GetAttribute("aria-pressed"));
        Assert.Equal("true", scope.FindAll("[data-decision-action=select]")[1].GetAttribute("aria-pressed"));
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
        Assert.Equal(0, resolutions);

        await scope.FindAll("[data-decision-action=select]")[0].ClickAsync(new MouseEventArgs());
        await ClickAsync(scope, "apply");

        Assert.Equal(1, resolutions);
        Assert.Equal("Shipping", Assert.IsType<Camunda7DecisionBinding>(
            adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!)).DecisionRef);
        Assert.True(scope.Instance.Session.CanUndo);
        await scope.InvokeAsync(scope.Instance.Session.UndoAsync);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task EditingManualReferenceClearsStagedSelection()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        await ClickAsync(scope, "select");

        await ChangeTextAsync(scope, "reference", "${manualDecision}");
        Assert.Empty(scope.FindAll("[data-decision-selected]"));
        Assert.Equal("false", scope.Find("[data-decision-action=select]").GetAttribute("aria-pressed"));
        await ClickAsync(scope, "apply");

        var binding = Assert.IsType<Camunda7DecisionBinding>(adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal("${manualDecision}", binding.DecisionRef);
        Assert.True(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task NewSearchTextClearsStagedSelectionWithoutApplyingIt()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, new DecisionTestHost().Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        await ClickAsync(scope, "select");

        await ChangeSearchAsync(scope, "another");
        Assert.Empty(scope.FindAll("[data-decision-selected]"));
        Assert.Empty(scope.FindAll("[data-decision-action=select]"));
        await ClickAsync(scope, "apply");

        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task CamundaDraftSupportsExpressionsAndProfileFieldsWithoutInventedDefaults()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        await ChangeTextAsync(scope, "reference", "${decisionKey}");
        await ChangeTextAsync(scope, "version-tag", "${release}");
        await ChangeTextAsync(scope, "result-variable", "output");
        await ChangeTextAsync(scope, "tenant", "${tenant}");
        await ChangeSelectAsync(scope, "binding", "versionTag");
        await ChangeSelectAsync(scope, "mapper", "singleEntry");
        Assert.Contains("saved without resolving", scope.Markup, StringComparison.Ordinal);
        await ClickAsync(scope, "apply");

        var session = scope.Instance.Session;
        var binding = Assert.IsType<Camunda7DecisionBinding>(adapter.Read(session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal("${decisionKey}", binding.DecisionRef);
        Assert.Equal("versionTag", binding.DecisionRefBinding);
        Assert.Equal("${release}", binding.DecisionRefVersionTag);
        Assert.Equal("singleEntry", binding.MapDecisionResult);
        Assert.Equal("output", binding.ResultVariable);
        Assert.Equal("${tenant}", binding.DecisionRefTenantId);
        Assert.Null(binding.DecisionRefVersion);
        await scope.InvokeAsync(session.UndoAsync);
        Assert.Same(document, session.EditedDocument);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public async Task ConflictingImplementationIsReportedWithoutOverwritingIt()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var worker = new BpmnExtensionElement(BpmnExtensionSchemas.ZeebeNamespace, "taskDefinition",
            new Dictionary<string, string> { ["type"] = "worker" }, [], null);
        var document = DecisionTestHost.Document(new BpmnElementExtras { Extensions = [worker] });
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        await ChangeTextAsync(scope, "result-variable", "result");
        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        Assert.Contains("worker", scope.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
        Assert.Same(worker, Assert.Single(document.FindFlowNode("Task")!.Extras.Extensions));
    }

    [Theory]
    [InlineData(BpmnDecisionLookupStatus.Missing, "No decisions found")]
    [InlineData(BpmnDecisionLookupStatus.Forbidden, "forbidden")]
    [InlineData(BpmnDecisionLookupStatus.Unavailable, "unavailable")]
    public async Task SearchShowsExplicitCatalogOutcomes(BpmnDecisionLookupStatus status, string message)
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost
        {
            Search = (_, _) => Task.FromResult(status == BpmnDecisionLookupStatus.Missing
                ? BpmnDecisionCatalogResult.FromDecisions([])
                : BpmnDecisionCatalogResult.Failure(status, "host detail")),
        };
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), host.Context());
        await SelectAsync(scope);

        await ClickAsync(scope, "choose");

        Assert.Contains(message, scope.Find("[data-decision-search-status]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(scope.FindAll("[data-decision-action=select]"));
    }

    [Fact]
    public async Task CatalogExceptionIsVisible()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost
        {
            Search = (_, _) => Task.FromException<BpmnDecisionCatalogResult>(new InvalidOperationException("catalog failed")),
        };
        var scope = DecisionTestHost.Render(this, DecisionTestHost.Document(), host.Context());
        await SelectAsync(scope);

        await ClickAsync(scope, "choose");

        Assert.Contains("catalog failed", scope.Find("[data-decision-search-status][role=alert]").TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(BpmnDecisionLookupStatus.Missing, "No decisions found")]
    [InlineData(BpmnDecisionLookupStatus.Ambiguous, "ambiguous")]
    [InlineData(BpmnDecisionLookupStatus.Forbidden, "forbidden")]
    [InlineData(BpmnDecisionLookupStatus.Unavailable, "unavailable")]
    public async Task SelectionRequiresAnAuthorizedUniqueResolution(BpmnDecisionLookupStatus status, string message)
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        BpmnDecisionLookup? lookup = null;
        var host = new DecisionTestHost
        {
            Resolve = (value, _) =>
            {
                lookup = value;
                return Task.FromResult(BpmnDecisionResolution.Failure(status));
            },
        };
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        Assert.Contains(message, scope.Find("[data-decision-edit-status]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Null(lookup!.DocumentId);
        Assert.Null(lookup.ModelNamespace);
        Assert.Equal("Shipping", lookup.DecisionId);
        Assert.IsType<Camunda7DecisionBinding>(lookup.Binding);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData("different-doc", "urn:decisions", "Shipping", "dmn-r2")]
    [InlineData("doc-1", "urn:other", "Shipping", "dmn-r2")]
    [InlineData("doc-1", "urn:decisions", "Other", "dmn-r2")]
    [InlineData("doc-1", "urn:decisions", "Shipping", "dmn-r3")]
    [InlineData("doc-1", "urn:decisions", "Shipping", null)]
    public async Task SelectionRejectsChangedSourceIdentityOrRevision(
        string documentId, string modelNamespace, string decisionId, string? revision)
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var resolved = new BpmnDecisionReference(documentId, modelNamespace, decisionId, authoringRevision: revision);
        var host = new DecisionTestHost
        {
            Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.FromCandidates([resolved])),
        };
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        Assert.Contains("no longer matches", scope.Find("[data-decision-edit-status]").TextContent, StringComparison.Ordinal);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task ManuallyEnteredStaticReferenceRequiresUniqueResolution()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost
        {
            Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.Failure(BpmnDecisionLookupStatus.Ambiguous)),
        };
        var document = DecisionTestHost.Document();
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");
        await ChangeTextAsync(scope, "reference", "Shipping");

        await ClickAsync(scope, "apply");

        Assert.Contains("ambiguous", scope.Find("[data-decision-edit-status]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
        Assert.False(scope.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task SuccessfulSelectionReportsWarningsAndPreservesInactiveFields()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var document = DecisionTestHost.Document(new BpmnElementExtras
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}decisionRefVersion"] = "5",
            },
        });
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        var binding = Assert.IsType<Camunda7DecisionBinding>(
            adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!));
        Assert.Equal("5", binding.DecisionRefVersion);
        Assert.Contains("version is retained", scope.Find("[data-decision-edit-status]").TextContent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ZeebeSelectionPreservesUnrelatedExtensionContent()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Configure(adapter);
        var host = new DecisionTestHost();
        var child = new BpmnExtensionElement("urn:vendor", "note", new Dictionary<string, string>(), [], "keep");
        var calledDecision = new BpmnExtensionElement(BpmnExtensionSchemas.ZeebeNamespace, "calledDecision",
            new Dictionary<string, string>
            {
                ["decisionId"] = "Old",
                ["resultVariable"] = "existingResult",
                ["{urn:vendor}flag"] = "keep",
            }, [child], null);
        var sibling = new BpmnExtensionElement("urn:vendor", "other", new Dictionary<string, string>(), [], "opaque");
        var document = DecisionTestHost.Document(new BpmnElementExtras { Extensions = [calledDecision, sibling] });
        var scope = DecisionTestHost.Render(this, document, host.Context());
        await SelectAsync(scope);
        await ClickAsync(scope, "choose");

        await ClickAsync(scope, "select");
        await ClickAsync(scope, "apply");

        var extensions = scope.Instance.Session.EditedDocument!.FindFlowNode("Task")!.Extras.Extensions;
        var edited = Assert.Single(extensions, extension => extension.LocalName == "calledDecision");
        Assert.Equal("Shipping", edited.Attributes["decisionId"]);
        Assert.Equal("existingResult", edited.Attributes["resultVariable"]);
        Assert.Equal("keep", edited.Attributes["{urn:vendor}flag"]);
        Assert.Equal(child, Assert.Single(edited.Children));
        Assert.Equal(sibling, Assert.Single(extensions, extension => extension.LocalName == "other"));
    }

    private void Configure(IBpmnDecisionBindingAdapter adapter)
    {
        Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
        Services.AddFluentBpmnDecisionIntegration();
    }

    private static Task SelectAsync(IRenderedComponent<BpmnEditorScope> scope) =>
        scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(["Task"]));

    private static Task ClickAsync(IRenderedComponent<BpmnEditorScope> scope, string action) =>
        scope.Find($"[data-decision-action={action}]").ClickAsync(new MouseEventArgs());

    private static Task ChangeSearchAsync(IRenderedComponent<BpmnEditorScope> scope, string value)
    {
        var input = scope.FindComponents<FluentTextInput>().Single(component => component.Instance.Label == "Search decisions");
        return input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync(value));
    }

    private static Task ChangeTextAsync(IRenderedComponent<BpmnEditorScope> scope, string field, string value) =>
        scope.Find($"input[data-decision-field={field}]").InputAsync(new ChangeEventArgs { Value = value });

    private static Task ChangeSelectAsync(IRenderedComponent<BpmnEditorScope> scope, string field, string value) =>
        scope.Find($"select[data-decision-field={field}]").ChangeAsync(new ChangeEventArgs { Value = value });

    public sealed class CustomEditor : ComponentBase
    {
        [Parameter]
        public BpmnPropertyEntryContext Context { get; set; } = default!;
    }
}
