using Bunit;
namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnHistoryShortcutScopeTests : BunitContext
{
    private const string ModulePath = "./_content/Hasseware.AspNetCore.Components.Dmn/Hasseware.AspNetCore.Components.Dmn.lib.module.js";

    [Theory]
    [InlineData("z", true, false, false, DmnHistoryAction.Undo)]
    [InlineData("Z", true, false, true, DmnHistoryAction.Redo)]
    [InlineData("z", false, true, false, DmnHistoryAction.Undo)]
    [InlineData("Z", false, true, true, DmnHistoryAction.Redo)]
    [InlineData("y", true, false, false, DmnHistoryAction.Redo)]
    public void MatchingHistoryEventRequestsTypedAction(
        string key,
        bool control,
        bool meta,
        bool shift,
        DmnHistoryAction expected)
    {
        SetupModule();
        var requests = new List<DmnHistoryAction>();
        var scope = Render<DmnHistoryShortcutScope>(parameters => parameters
            .Add(component => component.HistoryRequested, requests.Add));

        var element = scope.Find("[data-dmn-history-scope]");
        element.TriggerEvent("ondmndiagramhistory", new DmnHistoryShortcutEventArgs
        {
            ScopeId = element.GetAttribute("data-dmn-history-scope")!,
            Key = key,
            CtrlKey = control,
            MetaKey = meta,
            ShiftKey = shift,
        });

        Assert.Equal(expected, Assert.Single(requests));
    }

    [Theory]
    [InlineData("z", true, true, false, false)]
    [InlineData("z", true, false, false, true)]
    [InlineData("y", false, true, false, false)]
    [InlineData("y", true, false, true, false)]
    [InlineData("x", true, false, false, false)]
    [InlineData("z", false, false, false, false)]
    public void UnrelatedModifiersDoNotRequestHistory(
        string key,
        bool control,
        bool meta,
        bool shift,
        bool alt)
    {
        SetupModule();
        var requests = new List<DmnHistoryAction>();
        var scope = Render<DmnHistoryShortcutScope>(parameters => parameters
            .Add(component => component.HistoryRequested, requests.Add));

        var element = scope.Find("[data-dmn-history-scope]");
        element.TriggerEvent("ondmndiagramhistory", new DmnHistoryShortcutEventArgs
        {
            ScopeId = element.GetAttribute("data-dmn-history-scope")!,
            Key = key,
            CtrlKey = control,
            MetaKey = meta,
            ShiftKey = shift,
            AltKey = alt,
        });

        Assert.Empty(requests);
    }

    [Fact]
    public async Task EnablingDisablingAndDisposalManageOnlyTheScopeListener()
    {
        var module = SetupModule();
        var requests = new List<DmnHistoryAction>();
        var scope = Render<DmnHistoryShortcutScope>(parameters => parameters
            .Add(component => component.Enabled, false)
            .Add(component => component.HistoryRequested, requests.Add));
        Assert.Empty(JSInterop.Invocations["import"]);

        scope.Render(parameters => parameters.Add(component => component.Enabled, true));
        scope.WaitForAssertion(() => Assert.Single(module.Invocations["setDmnHistoryShortcutScope"]));
        Assert.Equal(true, module.Invocations["setDmnHistoryShortcutScope"][0].Arguments[1]);

        scope.Render(parameters => parameters.Add(component => component.Enabled, false));
        scope.WaitForAssertion(() => Assert.Equal(2, module.Invocations["setDmnHistoryShortcutScope"].Count));
        Assert.Equal(false, module.Invocations["setDmnHistoryShortcutScope"][1].Arguments[1]);

        var element = scope.Find("[data-dmn-history-scope]");
        element.TriggerEvent("ondmndiagramhistory", new DmnHistoryShortcutEventArgs
        {
            ScopeId = element.GetAttribute("data-dmn-history-scope")!,
            Key = "z",
            CtrlKey = true,
        });
        Assert.Empty(requests);
        await scope.Instance.DisposeAsync();
        await scope.Instance.DisposeAsync();
        Assert.Equal(2, module.Invocations["setDmnHistoryShortcutScope"].Count);
    }

    [Fact]
    public async Task DisposalRemovesAnEnabledListener()
    {
        var module = SetupModule();
        var scope = Render<DmnHistoryShortcutScope>(parameters => parameters
            .Add(component => component.HistoryRequested, static (DmnHistoryAction _) => { }));

        await scope.Instance.DisposeAsync();

        Assert.Equal(2, module.Invocations["setDmnHistoryShortcutScope"].Count);
        Assert.Equal(false, module.Invocations["setDmnHistoryShortcutScope"][1].Arguments[1]);
    }

    [Fact]
    public void EventFromAnotherScopeDoesNotRequestHistory()
    {
        SetupModule();
        var requests = new List<DmnHistoryAction>();
        var scope = Render<DmnHistoryShortcutScope>(parameters => parameters
            .Add(component => component.HistoryRequested, requests.Add));

        scope.Find("[data-dmn-history-scope]").TriggerEvent("ondmndiagramhistory", new DmnHistoryShortcutEventArgs
        {
            ScopeId = "another-scope",
            Key = "z",
            CtrlKey = true,
        });

        Assert.Empty(requests);
    }

    private BunitJSModuleInterop SetupModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("setDmnHistoryShortcutScope", _ => true).SetVoidResult();
        return module;
    }
}
