using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Execution;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Di;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Templates;
using Hasseware.AspNetCore.Components.Bpmn.Validation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hasseware.AspNetCore.Components.Bpmn.Tests.Components;

public sealed class BpmnPerEditorOptionsTests : BunitContext
{
    public BpmnPerEditorOptionsTests() => Services.AddBpmnComponents();

    [Fact]
    public void ScopeUsesInjectedOrPerEditorOptionsForConfigurationAndExtensionOrdering()
    {
        Services.Configure<BpmnOptions>(options => options.Grid = options.Grid with { IsVisible = false });
        var injected = Services.GetRequiredService<IOptions<BpmnOptions>>().Value;
        var local = new BpmnOptions
        {
            Grid = GridOptions.Default with { IsVisible = true },
            Execution = ExecutionOptions.Default with { Animation = BpmnExecutionAnimation.Enabled },
        };
        local.Extensions.AddZeebe();

        var defaultScope = Render<BpmnEditorScope>();
        var localScope = Render<BpmnEditorScope>(parameters => parameters.Add(scope => scope.Options, local));
        var explicitConfigScope = Render<BpmnEditorScope>(parameters => parameters
            .Add(scope => scope.Options, local)
            .Add(scope => scope.Configuration, EditorConfig.CreateDefault()));

        Assert.Same(injected.Extensions, defaultScope.Instance.Session.Extensions);
        Assert.Same(local.Extensions, localScope.Instance.Session.Extensions);
        Assert.Same(local.Templates, localScope.Instance.Session.Templates);
        Assert.False(defaultScope.Instance.Session.State.Configuration.Grid.IsVisible);
        Assert.True(localScope.Instance.Session.State.Configuration.Grid.IsVisible);
        Assert.Null(defaultScope.Instance.Session.AnimationAttribute);
        Assert.Equal("tokens", localScope.Instance.Session.AnimationAttribute);
        Assert.Null(defaultScope.Instance.Session.State.Configuration.Editing.ExtensionChildOrder);
        Assert.IsType<BpmnSchemaChildOrder>(localScope.Instance.Session.State.Configuration.Editing.ExtensionChildOrder);
        Assert.IsType<BpmnSchemaChildOrder>(explicitConfigScope.Instance.Session.State.Configuration.Editing.ExtensionChildOrder);
    }

    [Fact]
    public async Task HistoryUsesEachEditorsEditingOptions()
    {
        var local = new BpmnOptions { Editing = EditingOptions.Default with { HistoryDepth = 1 } };
        var document = new BpmnDocumentBuilder()
            .Node("Task_1", BpmnFlowNodeType.Task, new Bounds(100, 100, 100, 80), "Original")
            .Build();
        var globalScope = Render<BpmnEditorScope>(parameters => parameters.Add(scope => scope.Document, document));
        var localScope = Render<BpmnEditorScope>(parameters => parameters
            .Add(scope => scope.Options, local)
            .Add(scope => scope.Document, document));

        foreach (var scope in new[] { globalScope, localScope })
        {
            await scope.InvokeAsync(async () =>
            {
                var session = scope.Instance.Session;
                Assert.True((await session.ApplyAsync(new UpdatePropertiesCommand("Task_1", "name", "First"))).IsApplied);
                Assert.True((await session.ApplyAsync(new UpdatePropertiesCommand("Task_1", "name", "Second"))).IsApplied);
                await session.UndoAsync();
            });
        }

        Assert.True(globalScope.Instance.Session.CanUndo);
        Assert.False(localScope.Instance.Session.CanUndo);
        Assert.Equal("First", localScope.Instance.Session.EditedDocument!.FindFlowNode("Task_1")!.Name);
    }

    [Fact]
    public void ScopeRejectsReplacementBeforeChangingSessionParameters()
    {
        var options = new BpmnOptions();
        var scope = Render<BpmnEditorScope>(parameters => parameters.Add(component => component.Options, options));
        scope.Render(parameters => parameters
            .Add(component => component.Options, options)
            .Add(component => component.IsReadOnly, true));

        var session = scope.Instance.Session;
        var error = Assert.Throws<InvalidOperationException>(() => scope.Render(parameters => parameters
            .Add(component => component.Options, new BpmnOptions())
            .Add(component => component.IsReadOnly, false)));

        Assert.Contains("options cannot change after initialization", error.Message, StringComparison.Ordinal);
        Assert.True(session.State.IsReadOnly);
        Assert.Same(options.Extensions, session.Extensions);
    }

    [Fact]
    public void SwitchingBetweenNullAndTheSameInjectedInstanceIsAllowed()
    {
        var injected = Services.GetRequiredService<IOptions<BpmnOptions>>().Value;
        var scope = Render<BpmnEditorScope>();

        scope.Render(parameters => parameters.Add(component => component.Options, injected));
        scope.Render(parameters => parameters.Add(component => component.Options, null));

        Assert.Same(injected.Extensions, scope.Instance.Session.Extensions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SwitchingBetweenInjectedAndDifferentOptionsIsRejected(bool startWithOverride)
    {
        var local = new BpmnOptions();
        var initial = startWithOverride ? local : null;
        var replacement = startWithOverride ? null : local;
        var scope = Render<BpmnEditorScope>(parameters => parameters.Add(component => component.Options, initial));

        var error = Assert.Throws<InvalidOperationException>(() =>
            scope.Render(parameters => parameters.Add(component => component.Options, replacement)));

        Assert.Contains("options cannot change after initialization", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PropertyProvidersAndBindingFactoriesComeFromEachSession()
    {
        var injected = Services.GetRequiredService<IOptions<BpmnOptions>>().Value;
        injected.Properties.Providers.Add(new ProfileProvider("global"));
        injected.Properties.BindingCommandFactories.Add(new ProfileCommandFactory("global"));
        var local = new BpmnOptions();
        local.Properties.Providers.Add(new ProfileProvider("local"));
        local.Properties.BindingCommandFactories.Add(new ProfileCommandFactory("local"));

        var globalScope = Render<BpmnEditorScope>(parameters => parameters.AddChildContent<PanelProbe>());
        var localScope = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Options, local)
            .AddChildContent<PanelProbe>());
        var globalPanel = globalScope.FindComponent<PanelProbe>();
        var localPanel = localScope.FindComponent<PanelProbe>();
        var globalSession = globalScope.Instance.Session;
        var localSession = localScope.Instance.Session;
        globalSession.DescribeOverride = _ => Snapshot();
        localSession.DescribeOverride = _ => Snapshot();
        BpmnEditCommand? globalCommand = null;
        BpmnEditCommand? localCommand = null;
        globalSession.PropertyCommandOverride = command =>
        {
            globalCommand = command;
            return Task.FromResult<BpmnEditResult?>(null);
        };
        localSession.PropertyCommandOverride = command =>
        {
            localCommand = command;
            return Task.FromResult<BpmnEditResult?>(null);
        };

        await globalScope.InvokeAsync(() => globalSession.SetSelectionAsync(["Task_1"]));
        await localScope.InvokeAsync(() => localSession.SetSelectionAsync(["Task_1"]));
        globalPanel.WaitForAssertion(() => Assert.Contains(globalPanel.Instance.CurrentGroups, group => group.Id == "global"));
        localPanel.WaitForAssertion(() => Assert.Contains(localPanel.Instance.CurrentGroups, group => group.Id == "local"));
        Assert.DoesNotContain(globalPanel.Instance.CurrentGroups, group => group.Id == "local");
        Assert.DoesNotContain(localPanel.Instance.CurrentGroups, group => group.Id == "global");

        await globalPanel.InvokeAsync(() => globalPanel.Instance.Context("global").OnValueChanged.InvokeAsync("changed"));
        await localPanel.InvokeAsync(() => localPanel.Instance.Context("local").OnValueChanged.InvokeAsync("changed"));

        Assert.Equal("global:changed", Assert.Single(Assert.IsType<UpdatePropertiesCommand>(globalCommand).Values).Value);
        Assert.Equal("local:changed", Assert.Single(Assert.IsType<UpdatePropertiesCommand>(localCommand).Values).Value);
    }

    [Fact]
    public async Task TemplateValidationUsesTheSessionRegistryWithoutReplacingOtherProfiles()
    {
        var marker = new MarkerProfile();
        Services.AddSingleton<IBpmnProfileValidator>(marker);
        var template = new BpmnElementTemplate
        {
            Id = "local-template",
            Name = "Local template",
            Version = 1,
            AppliesTo = ["bpmn:BusinessRuleTask"],
        };
        var local = new BpmnOptions();
        local.Templates.Registry.Add(template);
        var document = new BpmnDocumentBuilder()
            .Node("Task_1", BpmnFlowNodeType.BusinessRuleTask, new Bounds(100, 100, 100, 80))
            .Build();
        var applied = BpmnDocumentEditor.Apply(document, new ApplyElementTemplateCommand("Task_1", template));
        Assert.True(applied.IsApplied);

        var globalScope = Render<BpmnEditorScope>(parameters => parameters.Add(scope => scope.Document, applied.Document));
        var localScope = Render<BpmnEditorScope>(parameters => parameters
            .Add(scope => scope.Options, local)
            .Add(scope => scope.Document, applied.Document));
        var registeredTemplateProfile = Services.GetServices<IBpmnProfileValidator>()
            .OfType<BpmnElementTemplateValidator>().Single();
        var globalReport = await globalScope.InvokeAsync(() => globalScope.Instance.Session.ValidateAsync());
        var localReport = await localScope.InvokeAsync(() => localScope.Instance.Session.ValidateAsync());

        Assert.Contains(globalReport.Diagnostics, diagnostic => diagnostic.RuleId == "PROF-103");
        Assert.DoesNotContain(localReport.Diagnostics, diagnostic => diagnostic.RuleId == "PROF-103");
        Assert.Contains(globalScope.Instance.Session.Profiles, profile => ReferenceEquals(profile, registeredTemplateProfile));
        Assert.DoesNotContain(localScope.Instance.Session.Profiles, profile => ReferenceEquals(profile, registeredTemplateProfile));
        Assert.Contains(localScope.Instance.Session.Profiles, profile => ReferenceEquals(profile, marker));
    }

    private static BpmnElementSnapshot Snapshot() => new()
    {
        ElementId = "Task_1",
        ElementType = "businessRuleTask",
        Category = BpmnElementCategory.Activity,
    };

    private sealed class ProfileProvider(string id) : IBpmnPropertiesProvider
    {
        public IReadOnlyList<BpmnPropertyGroup> GetGroups(BpmnElementSnapshot element, IReadOnlyList<BpmnPropertyGroup> groups) =>
        [
            .. groups,
            new(id, id, [new BpmnPropertyEntry("profile", "Profile", BpmnPropertyEntryKind.Text)
            {
                Binding = new("test-profile", new Dictionary<string, string>()),
            }]),
        ];
    }

    private sealed class ProfileCommandFactory(string marker) : IBpmnBindingCommandFactory
    {
        public string BindingType => "test-profile";

        public BpmnEditCommand Create(string elementId, BpmnPropertyEntry entry, string? value,
            IReadOnlyList<IReadOnlyDictionary<string, string?>>? rows) =>
            new UpdatePropertiesCommand(elementId, "name", $"{marker}:{value}");
    }

    private sealed class MarkerProfile : IBpmnProfileValidator
    {
        public string Name => "marker";
        public IEnumerable<BpmnProfileDiagnostic> Validate(BpmnDocument document) => [];
    }

    public sealed class PanelProbe : BpmnPropertyPanelBase
    {
        public IReadOnlyList<BpmnPropertyGroup> CurrentGroups => Groups;
        public BpmnPropertyEntryContext Context(string groupId) =>
            BuildEntryContext(CurrentGroups.Single(group => group.Id == groupId).Entries.Single());
    }
}
