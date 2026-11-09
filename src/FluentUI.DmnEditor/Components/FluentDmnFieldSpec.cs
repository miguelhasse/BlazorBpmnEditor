using Hasseware.AspNetCore.Components.Dmn.Editing;

namespace Hasseware.FluentUI.AspNetCore.Components.Dmn;

internal sealed record FluentDmnFieldSpec(
    string Key,
    string Label,
    string? Value,
    Func<string?, IDmnEditCommand> Command,
    bool CanClear = true,
    bool Multiline = false,
    bool IsReadOnly = false);
