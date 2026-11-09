namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>The common optional properties of a DMN semantic element.</summary>
public abstract record DmnElement : DmnNode
{
    /// <summary>XML id as written, or null when absent.</summary>
    public string? Id { get; init; }

    /// <summary>Optional DMN label.</summary>
    public string? Label { get; init; }

    /// <summary>Optional description; null distinguishes absence from empty text.</summary>
    public string? Description { get; init; }
}
