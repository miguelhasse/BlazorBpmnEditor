namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A knowledge source node.</summary>
public sealed record DmnKnowledgeSource : DmnDrgElement
{
    /// <summary>Optional source type.</summary>
    public string? Type { get; init; }

    /// <summary>Optional owner reference.</summary>
    public DmnElementReference? Owner { get; init; }

    /// <summary>Location hint; it is never resolved automatically.</summary>
    public string? LocationUri { get; init; }
}
