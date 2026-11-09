using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Dmn.Resources;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Interop;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class DecisionPickerTests : DecisionUiTestContext
{
    [Fact]
    public async Task KitDefaultUsesNativeHtmlAndPreservesHostOverrides()
    {
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter());
        var picker = editor.FindComponent<BpmnDecisionPicker>();
        var root = picker.Find("[data-bpmn-decision-picker]");
        var entry = new BpmnPropertyEntry("decision", "Decision", BpmnPropertyEntryKind.Text)
        {
            EditorKey = BpmnDecisionPropertyGroupBuilder.PickerEditorKey,
        };
        var options = new BpmnOptions();
        options.UseDecisionProfile(new Camunda7DecisionBindingAdapter());

        Assert.Equal(typeof(BpmnDecisionPicker), editor.Instance.Session.Editors.Resolve(entry));
        Assert.Equal(typeof(BpmnReadOnlyEntry), options.Properties.Editors.WithKitDefaults(BpmnStandardDefaults.Kit.Editors).Resolve(entry));
        options.Properties.Editors.AddEditor<CustomEntry>(BpmnDecisionPropertyGroupBuilder.PickerEditorKey);
        var hostOverride = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, Document())
            .Add(component => component.Options, options)
            .Add(component => component.KitDefaults, BpmnStandardDefaults.Kit)
            .AddChildContent<BpmnPropertyPanel>());
        await hostOverride.InvokeAsync(() => hostOverride.Instance.Session.SetSelectionAsync([TaskId]));
        Assert.Equal(typeof(CustomEntry), hostOverride.Instance.Session.Editors.Resolve(entry));
        Assert.Single(hostOverride.FindComponents<CustomEntry>());
        Assert.Equal("input", root.QuerySelector("input")?.LocalName);
        Assert.NotNull(root.QuerySelector("input[readonly]"));
        Assert.NotNull(root.QuerySelector("label[for]"));
        Assert.NotNull(Button(editor, "Choose decision"));
        Assert.Empty(root.QuerySelectorAll("fluent-button,fluent-text-field"));
    }

    [Fact]
    public async Task OptInWorksInTheCompleteStandardEditorComposition()
    {
        ConfigureCanvas();
        var adapter = new Camunda7DecisionBindingAdapter();
        ConfigureServices(adapter);
        var document = Document();
        var integration = Render<BpmnDecisionIntegrationScope>(parameters => parameters
            .Add(component => component.SourceRevision, "bpmn-v1")
            .AddChildContent<BpmnEditor>(editor => editor.Add(component => component.Document, document)));
        var scope = integration.FindComponent<BpmnEditorScope>();
        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync([TaskId]));

        await ChooseAsync(scope);
        await Button(scope, "Apply decision binding").ClickAsync(new());
        await Button(scope, "Open linked decision").ClickAsync(new());

        Assert.Equal("Approve",
            Assert.IsType<Camunda7DecisionBinding>(adapter.Read(scope.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!)).DecisionRef);
        Assert.Equal("bpmn-v1", Assert.Single(Host.Opened).Context.SourceRevision);
        await scope.InvokeAsync(scope.Instance.Session.UndoAsync);
        Assert.Same(document, scope.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task PerEditorOptionsSelectIndependentProfilesWithoutChangingGlobalDefaults()
    {
        ConfigureCanvas();
        var camunda = new Camunda7DecisionBindingAdapter();
        var zeebe = new ZeebeDecisionBindingAdapter();
        ConfigureServices(camunda);
        var zeebeOptions = new BpmnOptions();
        zeebeOptions.UseDecisionProfile(zeebe);
        var camundaDocument = Document();
        var zeebeDocument = Document();
        var defaultEditor = Render<BpmnEditor>(parameters => parameters
            .Add(component => component.Document, camundaDocument));
        var overriddenEditor = Render<BpmnEditor>(parameters => parameters
            .Add(component => component.Document, zeebeDocument)
            .Add(component => component.Options, zeebeOptions));
        var defaultScope = defaultEditor.FindComponent<BpmnEditorScope>();
        var overriddenScope = overriddenEditor.FindComponent<BpmnEditorScope>();
        await defaultScope.InvokeAsync(() => defaultScope.Instance.Session.SetSelectionAsync([TaskId]));
        await overriddenScope.InvokeAsync(() => overriddenScope.Instance.Session.SetSelectionAsync([TaskId]));

        Assert.Contains("camunda7", defaultScope.Find("[data-bpmn-decision-picker]").TextContent, StringComparison.Ordinal);
        Assert.Contains("zeebe", overriddenScope.Find("[data-bpmn-decision-picker]").TextContent, StringComparison.Ordinal);
        await ChooseAsync(defaultScope);
        await Button(defaultScope, "Apply decision binding").ClickAsync(new());
        await ChooseAsync(overriddenScope);
        overriddenScope.Find("[data-bpmn-decision-picker] input[id$='-result']").Input("result");
        await Button(overriddenScope, "Apply decision binding").ClickAsync(new());
        await Button(defaultScope, "Open linked decision").ClickAsync(new());
        overriddenEditor.Render(parameters => parameters.Add(component => component.IsReadOnly, true));
        Assert.DoesNotContain(overriddenScope.FindAll("[data-bpmn-decision-picker] button"),
            button => button.TextContent.Contains("Choose", StringComparison.Ordinal));
        var editedZeebeDocument = overriddenScope.Instance.Session.EditedDocument;
        await Button(overriddenScope, "Open linked decision").ClickAsync(new());
        Assert.True(Host.Opened[1].IsBpmnReadOnly);
        Assert.Same(editedZeebeDocument, overriddenScope.Instance.Session.EditedDocument);

        Assert.Equal("Approve", Assert.IsType<Camunda7DecisionBinding>(
            camunda.Read(defaultScope.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!)).DecisionRef);
        var zeebeBinding = Assert.IsType<ZeebeDecisionBinding>(
            zeebe.Read(overriddenScope.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("Approve", zeebeBinding.DecisionId);
        Assert.Equal("result", zeebeBinding.ResultVariable);
        Assert.Equal(
            [Camunda7DecisionBinding.Id, ZeebeDecisionBinding.Id, Camunda7DecisionBinding.Id, ZeebeDecisionBinding.Id],
            Host.Lookups.Select(lookup => lookup.ProfileId).ToArray());
        Assert.Equal(2, Host.Opened.Count);
        await defaultScope.InvokeAsync(defaultScope.Instance.Session.UndoAsync);
        overriddenEditor.Render(parameters => parameters.Add(component => component.IsReadOnly, false));
        await overriddenScope.InvokeAsync(overriddenScope.Instance.Session.UndoAsync);
        Assert.Same(camundaDocument, defaultScope.Instance.Session.EditedDocument);
        Assert.Same(zeebeDocument, overriddenScope.Instance.Session.EditedDocument);
    }

    [Theory]
    [InlineData(BpmnDecisionLookupStatus.Missing, "No matching decision")]
    [InlineData(BpmnDecisionLookupStatus.Forbidden, "forbidden")]
    [InlineData(BpmnDecisionLookupStatus.Unavailable, "unavailable")]
    public async Task SearchShowsExplicitCatalogOutcomes(BpmnDecisionLookupStatus status, string message)
    {
        Host.Search = (_, _) => Task.FromResult(status == BpmnDecisionLookupStatus.Missing
            ? BpmnDecisionCatalogResult.FromDecisions([])
            : BpmnDecisionCatalogResult.Failure(status, "Host detail"));
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter());

        await Button(editor, "Choose decision").ClickAsync(new());

        Assert.Contains(message, editor.Find("[data-bpmn-decision-picker]").TextContent, StringComparison.OrdinalIgnoreCase);
        if (status != BpmnDecisionLookupStatus.Missing)
        {
            Assert.Contains("Host detail", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task HostFailureIsVisibleAndDoesNotMutate()
    {
        Host.Search = (_, _) => throw new InvalidOperationException("private host detail");
        var document = Document();
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document);

        await Button(editor, "Choose decision").ClickAsync(new());

        var alert = editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent;
        Assert.Contains("failed", alert, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private host detail", alert, StringComparison.Ordinal);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Theory]
    [InlineData(BpmnDecisionLookupStatus.Missing, "No matching decision")]
    [InlineData(BpmnDecisionLookupStatus.Forbidden, "forbidden")]
    [InlineData(BpmnDecisionLookupStatus.Unavailable, "unavailable")]
    public async Task UnresolvableSearchSelectionIsNotApplied(BpmnDecisionLookupStatus status, string message)
    {
        Host.Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.Failure(status));
        var document = Document();
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document);
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains(message, editor.Find("[data-bpmn-decision-picker]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task AmbiguousEngineReferenceDoesNotSelectFirstCatalogMatch()
    {
        var other = new BpmnDecisionReference("document-b", "urn:other", "Approve", "Another approval", "dmn-v2");
        Host.Search = (_, _) => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([Decision, other]));
        Host.Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.FromCandidates([Decision, other]));
        var document = Document();
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document);
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains("ambiguous", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
        var lookup = Assert.Single(Host.Lookups);
        Assert.Null(lookup.DocumentId);
        Assert.Null(lookup.ModelNamespace);
        Assert.Equal("Approve", lookup.DecisionId);
        Assert.IsType<Camunda7DecisionBinding>(lookup.Binding);
    }

    [Theory]
    [InlineData("dmn-v2")]
    [InlineData(null)]
    public async Task ResolutionMustMatchTheSelectedSourceAndAuthoringRevision(string? resolvedRevision)
    {
        Host.Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.FromCandidates(
            [new("document-a", "urn:decisions", "Approve", "Approve order", resolvedRevision)]));
        var document = Document();
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document);
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains("no longer matches", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }

    [Theory]
    [InlineData("document-b", "urn:decisions", "Approve")]
    [InlineData("document-a", "urn:other", "Approve")]
    [InlineData("document-a", "urn:decisions", "Reject")]
    public async Task ResolutionMustMatchTheSelectedSourceIdentity(string documentId, string modelNamespace, string decisionId)
    {
        Host.Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.FromCandidates(
            [new(documentId, modelNamespace, decisionId, "Other source", "dmn-v1")]));
        var document = Document();
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document);
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains("no longer matches", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task ZeebeRequiresResultVariableAndCreatesOneUndoStep()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        var document = Document();
        var editor = await RenderPanelAsync(adapter, document);
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());
        var alert = editor.Find("[data-bpmn-decision-picker] [role=alert]");
        Assert.Contains("DMN-ZEEBE-RESULT", alert.TextContent, StringComparison.Ordinal);
        var resultInput = editor.Find("[data-bpmn-decision-picker] input[id$='-result']");
        Assert.Equal("true", resultInput.GetAttribute("aria-invalid"));
        Assert.Equal(alert.Id, resultInput.GetAttribute("aria-describedby"));
        Assert.False(editor.Instance.Session.CanUndo);

        editor.Find("[data-bpmn-decision-picker] input[id$='-result']").Input("approvalResult");
        editor.Find("[data-bpmn-decision-picker] input[id$='-binding']").Input("versionTag");
        editor.Find("[data-bpmn-decision-picker] input[id$='-tag']").Input("release-1");
        await Button(editor, "Apply decision binding").ClickAsync(new());

        var binding = Assert.IsType<ZeebeDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("Approve", binding.DecisionId);
        Assert.Equal("approvalResult", binding.ResultVariable);
        Assert.Equal("versionTag", binding.BindingType);
        Assert.Equal("release-1", binding.VersionTag);
        Assert.True(editor.Instance.Session.CanUndo);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task WorkerConflictIsReportedWithoutOverwritingImplementation()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        var document = Document(ZeebeWorker());
        var editor = await RenderPanelAsync(adapter, document);
        await ChooseAsync(editor);
        editor.Find("[data-bpmn-decision-picker] input[id$='-result']").Input("result");

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains("DMN-ZEEBE-WORKER", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
        Assert.Equal("worker", Assert.Single(document.FindFlowNode(TaskId)!.Extras.Extensions).Attributes["type"]);
    }

    [Fact]
    public async Task CamundaDraftRetainsUnchangedAttributesAndUndoRestoresOriginal()
    {
        var extras = CamundaBinding("Old") with
        {
            ForeignAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}decisionRef"] = "Old",
                [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}decisionRefBinding"] = "versionTag",
                [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}decisionRefVersionTag"] = "stable",
                [$"{{{BpmnExtensionSchemas.Camunda7Namespace}}}resultVariable"] = "answer",
                ["{urn:vendor}opaque"] = "keep",
            },
        };
        var document = Document(extras);
        var adapter = new Camunda7DecisionBindingAdapter();
        var editor = await RenderPanelAsync(adapter, document);
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());

        var task = editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!;
        var binding = Assert.IsType<Camunda7DecisionBinding>(adapter.Read(task));
        Assert.Equal("Approve", binding.DecisionRef);
        Assert.Equal("versionTag", binding.DecisionRefBinding);
        Assert.Equal("stable", binding.DecisionRefVersionTag);
        Assert.Equal("answer", binding.ResultVariable);
        Assert.Equal("keep", task.Extras.ForeignAttributes["{urn:vendor}opaque"]);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task LocalizedLabelsComeFromHostLocalizer()
    {
        Services.AddSingleton<IStringLocalizer<BpmnDecisionEditorStrings>>(new TestLocalizer());
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter());

        Assert.NotNull(Button(editor, "translated:Decision.Choose"));
        Assert.Equal("translated:camunda7:profile", editor.Find("[data-decision-profile]").TextContent.Trim());
        await Button(editor, "translated:Decision.Choose").ClickAsync(new());
        Assert.Equal("translated:Decision.ResultItemWithRevision",
            editor.Find("[data-decision-action=select]").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task HostCanLocalizeProfileDiagnosticsByCode()
    {
        Services.AddSingleton<IStringLocalizer<BpmnDecisionEditorStrings>>(provider =>
            new DiagnosticLocalizer(provider.GetRequiredService<IStringLocalizerFactory>()
                .Create(typeof(BpmnDecisionEditorStrings))));
        var editor = await RenderPanelAsync(new ZeebeDecisionBindingAdapter());
        await ChooseAsync(editor);

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains("translated result is required",
            editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingResolverIsExplicitlyUnavailable()
    {
        Services.AddSingleton<IBpmnDecisionCatalog>(Host);
        Services.AddBpmnEditorDmn();
        Services.AddBpmnEditor(options => options.UseDecisionProfile(new Camunda7DecisionBindingAdapter()));
        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, Document())
            .Add(component => component.KitDefaults, BpmnStandardDefaults.Kit)
            .AddChildContent<BpmnPropertyPanel>());
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));

        await Button(editor, "Choose decision").ClickAsync(new());

        Assert.Contains("unavailable", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.False(editor.Instance.Session.CanUndo);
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

        void ConfigureOptedIn()
        {
            optedIn.Services.AddBpmnEditorDmn();
            optedIn.Services.AddBpmnEditor(options => options.UseDecisionProfile(new Camunda7DecisionBindingAdapter()));
        }

        void ConfigureProfileOnly() =>
            profileOnly.Services.AddBpmnEditor(options => options.UseDecisionProfile(new Camunda7DecisionBindingAdapter()));

        var optedOptions = overrideOptions ? new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter()) : null;
        var profileOptions = overrideOptions ? new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter()) : null;
        var document = Document(CamundaBinding());
        IRenderedComponent<BpmnEditorScope> RenderEditor(BunitContext context, BpmnOptions? options) =>
            context.Render<BpmnEditorScope>(parameters => parameters
                .Add(component => component.Document, document)
                .Add(component => component.Options, options)
                .Add(component => component.KitDefaults, BpmnStandardDefaults.Kit)
                .AddChildContent<BpmnPropertyPanel>());

        IRenderedComponent<BpmnEditorScope> first;
        IRenderedComponent<BpmnEditorScope> second;
        if (optInFirst)
        {
            ConfigureOptedIn();
            first = RenderEditor(optedIn, optedOptions);
            ConfigureProfileOnly();
            second = RenderEditor(profileOnly, profileOptions);
        }
        else
        {
            ConfigureProfileOnly();
            second = RenderEditor(profileOnly, profileOptions);
            ConfigureOptedIn();
            first = RenderEditor(optedIn, optedOptions);
        }
        await first.InvokeAsync(() => first.Instance.Session.SetSelectionAsync([TaskId]));
        await second.InvokeAsync(() => second.Instance.Session.SetSelectionAsync([TaskId]));

        var entry = new BpmnPropertyEntry("decision", "Decision", BpmnPropertyEntryKind.Text)
        {
            EditorKey = BpmnDecisionPropertyGroupBuilder.PickerEditorKey,
        };
        Assert.Equal(typeof(BpmnDecisionPicker), first.Instance.Session.Editors.Resolve(entry));
        Assert.Single(first.FindComponents<BpmnDecisionPicker>());
        Assert.Equal(typeof(BpmnReadOnlyEntry), second.Instance.Session.Editors.Resolve(entry));
        Assert.Contains(second.FindComponents<BpmnReadOnlyEntry>(),
            component => component.Instance.Context.Entry.Id == "dmn:reference");
        Assert.Empty(second.FindComponents<BpmnDecisionPicker>());
        Assert.Empty(second.FindAll("[data-bpmn-decision-picker], [data-bpmn-decision-open]"));
    }

    private void ConfigureCanvas()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var module = JSInterop.SetupModule(BpmnInteropContract.ModulePath);
        module.Mode = JSRuntimeMode.Loose;
        var canvas = module.SetupModule("initialize", _ => true);
        canvas.Mode = JSRuntimeMode.Loose;
        canvas.Setup<CanvasInitResult>("getInitResult", _ => true)
            .SetResult(new("instance-1", BpmnInteropContract.Version, 1, true, null));
    }

    private sealed class TestLocalizer : IStringLocalizer<BpmnDecisionEditorStrings>
    {
        public LocalizedString this[string name] => new(name, "translated:" + name);

        public LocalizedString this[string name, params object[] arguments] => name == "Decision.Profile"
            ? new(name, $"translated:{arguments[0]}:profile")
            : new(name, "translated:" + name);

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }

    private sealed class DiagnosticLocalizer(IStringLocalizer inner) : IStringLocalizer<BpmnDecisionEditorStrings>
    {
        public LocalizedString this[string name] => name == "Diagnostic.DMN-ZEEBE-RESULT"
            ? new(name, "translated result is required")
            : inner[name];

        public LocalizedString this[string name, params object[] arguments] => inner[name, arguments];

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
            inner.GetAllStrings(includeParentCultures);
    }

    public sealed class CustomEntry : ComponentBase
    {
        [Parameter]
        public BpmnPropertyEntryContext Context { get; set; } = default!;
    }
}
