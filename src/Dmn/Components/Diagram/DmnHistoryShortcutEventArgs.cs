using Microsoft.AspNetCore.Components.Web;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Keyboard data identifying the DMN history scope that raised the event.</summary>
public sealed class DmnHistoryShortcutEventArgs : KeyboardEventArgs
{
    /// <summary>The transient identifier of the originating shortcut scope.</summary>
    public string ScopeId { get; set; } = string.Empty;
}
