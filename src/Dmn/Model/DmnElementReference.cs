namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A DMN element reference retaining its URI exactly.</summary>
public sealed record DmnElementReference : DmnNode
{
    /// <summary>The href, including any document URI and fragment, or null in an incomplete draft.</summary>
    public string? Href { get; init; }
}
