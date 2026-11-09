using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Interop;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Di;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hasseware.AspNetCore.Components.Bpmn.Tests.Components;

public sealed class BpmnEditorOptionsParityTests : BunitContext
{
    private const string PickerKey = "test:decision-picker";

    public BpmnEditorOptionsParityTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        KitFixture.Register(Services);
        var module = JSInterop.SetupModule(BpmnInteropContract.ModulePath);
        var canvas = module.SetupModule("initialize", _ => true);
        canvas.Setup<CanvasInitResult>("getInitResult", _ => true)
            .SetResult(new("editor-options", BpmnInteropContract.Version, 1, true, null));
        canvas.Setup<DocumentLoaded?>("loadDocument", _ => true).SetResult(new("Diagram_1", 1, 0, []));
    }

    [Fact]
    public async Task EditorOptionsIsolateProfilesProvidersAndRegisteredComponents()
    {
        Services.Configure<BpmnOptions>(options =>
        {
            options.Grid = options.Grid with { IsVisible = false };
            options.Extensions.AddCamunda7();
            options.Components.Use<GlobalToolbar>(BpmnEditorPart.Toolbar);
            options.Components.Remove(BpmnEditorPart.Stencil);
            options.Properties.Providers.Add(new ProfileProvider("global"));
            options.Properties.Editors.AddEditor<GlobalPicker>(PickerKey);
        });
        var local = new BpmnOptions();
        local.Extensions.AddZeebe();
        local.Components.Use<LocalMenu>(BpmnEditorPart.ContextMenu);
        local.Properties.Providers.Add(new ProfileProvider("local"));
        local.Properties.Editors.AddEditor<LocalPicker>(PickerKey);
        var injected = Services.GetRequiredService<IOptions<BpmnOptions>>().Value;
        var document = Document();

        var globalEditor = Editor(document);
        var localEditor = Editor(document, local);
        var globalSession = Session(globalEditor);
        var localSession = Session(localEditor);

        Assert.Same(injected.Extensions, globalSession.Extensions);
        Assert.Same(local.Extensions, localSession.Extensions);
        Assert.False(globalSession.State.Configuration.Grid.IsVisible);
        Assert.True(localSession.State.Configuration.Grid.IsVisible);
        Assert.Single(globalEditor.FindComponents<GlobalToolbar>());
        Assert.Empty(localEditor.FindComponents<GlobalToolbar>());
        Assert.Equal(KitFixture.Assembly, Assert.Single(localEditor.FindComponents<BpmnToolbarBase>()).Instance.GetType().Assembly);
        Assert.Empty(globalEditor.FindComponents<LocalMenu>());
        Assert.Single(localEditor.FindComponents<LocalMenu>());
        Assert.Empty(globalEditor.FindAll(".bpmn-editor__stencil"));
        Assert.Single(localEditor.FindAll(".bpmn-editor__stencil"));
        Assert.Single(globalEditor.FindComponents<BpmnPropertyPanelBase>());
        Assert.Single(localEditor.FindComponents<BpmnPropertyPanelBase>());
        var textEntry = new BpmnPropertyEntry("plain", "Plain", BpmnPropertyEntryKind.Text);
        Assert.Equal(localSession.KitDefaults!.Editors.Resolve(textEntry), localSession.Editors.Resolve(textEntry));

        await globalEditor.InvokeAsync(() => globalSession.SetSelectionAsync(["Task_1"]));
        await localEditor.InvokeAsync(() => localSession.SetSelectionAsync(["Task_1"]));

        globalEditor.WaitForAssertion(() => Assert.Single(globalEditor.FindComponents<GlobalPicker>()));
        localEditor.WaitForAssertion(() => Assert.Single(localEditor.FindComponents<LocalPicker>()));
        Assert.Empty(globalEditor.FindComponents<LocalPicker>());
        Assert.Empty(localEditor.FindComponents<GlobalPicker>());
        Assert.Single(globalEditor.FindAll("[data-group-id='profile-global']"));
        Assert.Empty(globalEditor.FindAll("[data-group-id='profile-local']"));
        Assert.Single(localEditor.FindAll("[data-group-id='profile-local']"));
        Assert.Empty(localEditor.FindAll("[data-group-id='profile-global']"));
    }

    [Fact]
    public void MissingOptionsKeepKitDefaultsAndRemovedPartsStayLocal()
    {
        var local = new BpmnOptions();
        local.Components.Remove(BpmnEditorPart.Toolbar)
            .Remove(BpmnEditorPart.PropertyPanel)
            .Remove(BpmnEditorPart.Stencil);
        var document = Document();

        var normal = Editor(document);
        var customized = Editor(document, local);

        Assert.Single(normal.FindAll(".bpmn-editor__toolbar"));
        Assert.Single(normal.FindAll(".bpmn-editor__panel"));
        Assert.Single(normal.FindAll(".bpmn-editor__stencil"));
        Assert.Empty(customized.FindAll(".bpmn-editor__toolbar"));
        Assert.Empty(customized.FindAll(".bpmn-editor__panel"));
        Assert.Empty(customized.FindAll(".bpmn-editor__stencil"));
        Assert.Same(Services.GetRequiredService<IOptions<BpmnOptions>>().Value.Extensions, Session(normal).Extensions);
    }

    [Fact]
    public void EntryViewWithoutPropertyScopeUsesSessionRegistry()
    {
        Services.Configure<BpmnOptions>(options => options.Properties.Editors.AddEditor<GlobalPicker>(PickerKey));
        var local = new BpmnOptions();
        local.Properties.Editors.AddEditor<LocalPicker>(PickerKey);
        var entry = new BpmnPropertyEntry("decision", "Decision", BpmnPropertyEntryKind.Text) { EditorKey = PickerKey };
        var context = new BpmnPropertyEntryContext(entry, default, default, false, 0);
        var entryView = KitFixture.Assembly.GetTypes().Single(type => type.Name.EndsWith("BpmnPropertyEntryView", StringComparison.Ordinal));
        RenderFragment footer = builder =>
        {
            builder.OpenComponent(0, entryView);
            builder.AddAttribute(1, "Context", context);
            builder.CloseComponent();
        };

        var globalEditor = Editor(Document(), footer: footer);
        var localEditor = Editor(Document(), local, footer);

        Assert.Single(globalEditor.FindComponents<GlobalPicker>());
        Assert.Empty(globalEditor.FindComponents<LocalPicker>());
        Assert.Single(localEditor.FindComponents<LocalPicker>());
        Assert.Empty(localEditor.FindComponents<GlobalPicker>());
    }

    [Fact]
    public void CompositionRejectsAReplacementOptionsInstance()
    {
        var options = new BpmnOptions();
        var parameters = Parameters(Document(), options);
        var editor = Render<DynamicComponent>(builder => builder
            .Add(component => component.Type, KitFixture.Composition)
            .Add(component => component.Parameters, parameters));
        editor.Render(builder => builder
            .Add(component => component.Type, KitFixture.Composition)
            .Add(component => component.Parameters, parameters));
        parameters = Parameters(Document(), new BpmnOptions());

        var error = Assert.Throws<InvalidOperationException>(() => editor.Render(builder => builder
            .Add(component => component.Type, KitFixture.Composition)
            .Add(component => component.Parameters, parameters)));

        Assert.Contains("options cannot change after initialization", error.Message, StringComparison.Ordinal);
    }

    private IRenderedComponent<DynamicComponent> Editor(BpmnDocument document, BpmnOptions? options = null, RenderFragment? footer = null) =>
        Render<DynamicComponent>(builder => builder
            .Add(component => component.Type, KitFixture.Composition)
            .Add(component => component.Parameters, Parameters(document, options, footer)));

    private static Dictionary<string, object> Parameters(BpmnDocument document, BpmnOptions? options, RenderFragment? footer = null)
    {
        var parameters = new Dictionary<string, object> { ["Document"] = document, ["ShowStencil"] = true };
        if (options is not null) parameters["Options"] = options;
        if (footer is not null) parameters["Footer"] = footer;
        return parameters;
    }

    private static BpmnEditorSession Session(IRenderedComponent<DynamicComponent> editor) =>
        editor.FindComponent<BpmnEditorScope>().Instance.Session;

    private static BpmnDocument Document() => new BpmnDocumentBuilder()
        .Node("Task_1", BpmnFlowNodeType.BusinessRuleTask, new Bounds(100, 100, 100, 80), "Decide")
        .Build();

    private sealed class ProfileProvider(string profile) : IBpmnPropertiesProvider
    {
        public IReadOnlyList<BpmnPropertyGroup> GetGroups(BpmnElementSnapshot element, IReadOnlyList<BpmnPropertyGroup> groups) =>
        [
            .. groups,
            new($"profile-{profile}", $"Profile {profile}",
                [new BpmnPropertyEntry("decision", "Decision", BpmnPropertyEntryKind.Text) { EditorKey = PickerKey }]),
        ];
    }

    public sealed class GlobalToolbar : BpmnToolbarBase;
    public sealed class LocalMenu : BpmnContextMenuBase
    {
        protected override bool FocusOnOpen => false;
    }

    public sealed class GlobalPicker : ComponentBase
    {
        [Parameter] public BpmnPropertyEntryContext Context { get; set; } = default!;
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "Global picker");
    }

    public sealed class LocalPicker : ComponentBase
    {
        [Parameter] public BpmnPropertyEntryContext Context { get; set; } = default!;
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "Local picker");
    }
}
