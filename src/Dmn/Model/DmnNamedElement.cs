namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A DMN element with a name.</summary>
public abstract record DmnNamedElement : DmnElement
{
    /// <summary>Name as written, including null for an incomplete imported draft.</summary>
    public string? Name { get; init; }
}
