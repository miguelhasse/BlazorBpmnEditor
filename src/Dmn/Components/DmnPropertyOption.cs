namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>One permitted value of a semantic property selector.</summary>
/// <param name="Value">The command value, distinct from its localized display label.</param>
/// <param name="Label">The localized display label.</param>
public sealed record DmnPropertyOption(string Value, string Label);
