namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>An unsupported standard or extension expression retained read-only.</summary>
public sealed record DmnOpaqueExpression : DmnExpression
{
    /// <summary>Original namespace URI.</summary>
    public required string NamespaceUri { get; init; }

    /// <summary>Original local name.</summary>
    public required string LocalName { get; init; }

    /// <summary>Original element XML, possibly using namespace declarations on ancestors.</summary>
    public required string SourceXml { get; init; }
}
