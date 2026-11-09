using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>DMN definitions metadata; absence is never replaced with an invented id.</summary>
public sealed record DmnDefinitions : DmnNamedElement
{
    /// <summary>The document's model namespace, distinct from the DMN XML namespace.</summary>
    public string? Namespace { get; init; }

    /// <summary>Explicit default expression language, or null when omitted.</summary>
    public string? ExpressionLanguage { get; init; }

    /// <summary>Explicit default type language, or null when omitted.</summary>
    public string? TypeLanguage { get; init; }

    /// <summary>Exporter name, if declared.</summary>
    public string? Exporter { get; init; }

    /// <summary>Exporter version, if declared.</summary>
    public string? ExporterVersion { get; init; }

    /// <summary>
    /// Namespace declarations on the definitions element, keyed by prefix; the empty key is the
    /// default namespace. Imported declarations are read-only during fidelity export.
    /// </summary>
    public ImmutableDictionary<string, string> NamespaceDeclarations { get; init; } =
        ImmutableDictionary<string, string>.Empty.WithComparers(StringComparer.Ordinal);
}
