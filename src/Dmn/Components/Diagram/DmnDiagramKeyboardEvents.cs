using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Hasseware.AspNetCore.Components.Dmn.DiagramEvents;

/// <summary>Registers DMN's narrowly scoped keyboard events.</summary>
[EventHandler("ondmndiagramkeydown", typeof(KeyboardEventArgs))]
[EventHandler("ondmndiagramhistory", typeof(DmnHistoryShortcutEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
public static class EventHandlers
{
}
