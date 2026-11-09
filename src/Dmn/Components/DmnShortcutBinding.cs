namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// A canvas command and exact DOM key combination. Primary accepts Ctrl or Cmd; Alt is reserved
/// for the host. A supplied bindings array replaces the defaults.
/// </summary>
public sealed record DmnShortcutBinding(string Command, string Key, bool Primary = false, bool Shift = false);
