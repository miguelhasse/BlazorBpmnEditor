namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>One localized canvas menu command.</summary>
public sealed record DmnMenuEntry
{
    /// <summary>The canvas action identifier.</summary>
    public string Command { get; init; } = string.Empty;

    /// <summary>The localized action label.</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>Whether the action is unavailable.</summary>
    public bool Disabled { get; init; }
}
