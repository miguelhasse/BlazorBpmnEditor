using Hasseware.AspNetCore.Components.Dmn.Editing;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>One editable or read-only semantic property, shared by both kits' forms and property panels.</summary>
/// <param name="Key">A stable identifier of the element and property, for <c>@key</c> and <c>data-dmn-field</c>.</param>
/// <param name="Label">The localized property name.</param>
/// <param name="Value">The current value, with null kept separate from an empty string.</param>
/// <param name="Command">Creates the Core command that sets a new value; null for a read-only fact.</param>
/// <param name="CanClear">Whether the value is optional and may be removed.</param>
/// <param name="Multiline">Whether the value is long text.</param>
public sealed record DmnPropertyField(
    string Key,
    string Label,
    string? Value,
    Func<string?, IDmnEditCommand>? Command,
    bool CanClear = true,
    bool Multiline = false)
{
    /// <summary>Allowed values when this field uses a selector rather than free text.</summary>
    public IReadOnlyList<DmnPropertyOption>? Options { get; init; }

    /// <summary>Localized explanation of a source-preservation restriction.</summary>
    public string? ReadOnlyReason { get; init; }

    /// <summary>Whether the property can only be read.</summary>
    public bool IsReadOnly => Command is null;
}
