using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Bpmn.Tests.Components;

public sealed class BpmnKitEditorRegistrationTests
{
    private const string OptionalKey = "optional";
    private const string BuiltInKey = "built-in";

    [Fact]
    public void ContributionsStayInTheirProviderAndMatchingKitWithoutMutatingInputs()
    {
        var kit = new BpmnKitDefaults();
        var otherKit = new BpmnKitDefaults();
        kit.Editors.UseDefaultEditor<KitEditor>(BuiltInKey);
        var options = new BpmnOptions();
        options.Properties.Editors.UseDefaultEditor<FallbackEditor>(OptionalKey);
        options.Properties.Editors.UseDefaultEditor<FallbackEditor>(BuiltInKey);
        var registration = new TestRegistration(kit);
        using var optedIn = new ServiceCollection()
            .AddSingleton<IBpmnKitPropertyEditorRegistration>(registration)
            .BuildServiceProvider();
        using var profileOnly = new ServiceCollection().BuildServiceProvider();
        var first = new BpmnEditorSession(options, optedIn) { KitDefaults = kit };
        var second = new BpmnEditorSession(options, profileOnly) { KitDefaults = kit };
        var optional = Entry(OptionalKey);
        var builtIn = Entry(BuiltInKey);

        Assert.Equal(typeof(ContributedEditor), first.Editors.Resolve(optional));
        Assert.Equal(typeof(KitEditor), first.Editors.Resolve(builtIn));
        Assert.Equal(typeof(FallbackEditor), second.Editors.Resolve(optional));
        Assert.Equal(typeof(FallbackEditor), options.Properties.Editors.Resolve(optional));
        Assert.Equal(typeof(BpmnReadOnlyEntry), kit.Editors.Resolve(optional));
        Assert.Same(first.Editors, first.Editors);
        Assert.Equal(1, registration.Calls);

        first.KitDefaults = otherKit;
        Assert.Equal(typeof(FallbackEditor), first.Editors.Resolve(optional));
        first.KitDefaults = kit;
        Assert.Equal(typeof(ContributedEditor), first.Editors.Resolve(optional));
        Assert.Equal(2, registration.Calls);
        first.KitDefaults = null;
        Assert.Equal(typeof(FallbackEditor), first.Editors.Resolve(optional));
    }

    [Fact]
    public void ExplicitHostEditorsOutrankKitAndProviderDefaults()
    {
        var kit = new BpmnKitDefaults();
        var options = new BpmnOptions();
        options.Properties.Editors.AddEditor<HostEditor>(OptionalKey);
        using var services = new ServiceCollection()
            .AddSingleton<IBpmnKitPropertyEditorRegistration>(new TestRegistration(kit))
            .BuildServiceProvider();
        var session = new BpmnEditorSession(options, services) { KitDefaults = kit };

        Assert.Equal(typeof(HostEditor), session.Editors.Resolve(Entry(OptionalKey)));
    }

    private static BpmnPropertyEntry Entry(string key) =>
        new(key, key, BpmnPropertyEntryKind.Text) { EditorKey = key };

    private sealed class TestRegistration(BpmnKitDefaults kit) : IBpmnKitPropertyEditorRegistration
    {
        public BpmnKitDefaults KitDefaults => kit;

        public int Calls { get; private set; }

        public void RegisterDefaults(BpmnPropertyEditorRegistry editors)
        {
            Calls++;
            editors.UseDefaultEditor<ContributedEditor>(OptionalKey);
            editors.UseDefaultEditor<ContributedEditor>(BuiltInKey);
        }
    }

    private sealed class FallbackEditor : ComponentBase;
    private sealed class KitEditor : ComponentBase;
    private sealed class ContributedEditor : ComponentBase;
    private sealed class HostEditor : ComponentBase;
}
