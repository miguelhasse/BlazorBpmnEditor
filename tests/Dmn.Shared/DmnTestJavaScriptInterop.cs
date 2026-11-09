using Bunit;

namespace Hasseware.AspNetCore.Components.Dmn.Tests;

internal static class DmnTestJavaScriptInterop
{
    private const string ModulePath = "./_content/Hasseware.AspNetCore.Components.Dmn/Hasseware.AspNetCore.Components.Dmn.lib.module.js";

    internal static void SetupDmnComponents(this BunitJSInterop jsInterop)
    {
        var module = jsInterop.SetupModule(ModulePath);
        module.SetupVoid("setDmnHistoryShortcutScope", _ => true).SetVoidResult();
        module.SetupVoid("mountDmnJointDiagram", _ => true).SetVoidResult();
        module.SetupVoid("updateDmnJointDiagram", _ => true).SetVoidResult();
        module.Setup<bool>("patchDmnJointDiagram", _ => true).SetResult(true);
        module.SetupVoid("showDmnCanvasConfirmation", _ => true).SetVoidResult();
        module.SetupVoid("executeDmnViewportCommand", _ => true).SetVoidResult();
        module.Setup<bool>("executeDmnAppendAction", _ => true).SetResult(true);
        module.Setup<bool>("focusDmnJointDiagram", _ => true).SetResult(true);
        module.SetupVoid("disposeDmnJointDiagram", _ => true).SetVoidResult();
    }
}
