namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A DMN import declaration; resolution is the host's responsibility.</summary>
public sealed record DmnImport : DmnNamedElement
{
    /// <summary>Imported namespace as written.</summary>
    public string? Namespace { get; init; }

    /// <summary>Optional location hint; it is not automatically opened.</summary>
    public string? LocationUri { get; init; }

    /// <summary>Declared import type.</summary>
    public string? ImportType { get; init; }
}
