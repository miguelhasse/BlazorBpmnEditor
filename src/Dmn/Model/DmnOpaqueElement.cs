namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>Read-only source content outside the supported authoring subset.</summary>
public sealed record DmnOpaqueElement : DmnNode
{
    /// <summary>The namespace URI of the element.</summary>
    public required string NamespaceUri { get; init; }

    /// <summary>The local element name.</summary>
    public required string LocalName { get; init; }

    /// <summary>Original element XML, which can depend on namespace declarations on its ancestors.</summary>
    public required string SourceXml { get; init; }
}
