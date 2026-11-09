using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>An immutable DMN semantic model and its separate, optional diagram interchange.</summary>
public sealed record DmnDocument
{
    /// <summary>Document metadata.</summary>
    public required DmnDefinitions Definitions { get; init; }

    /// <summary>Imports in source order; import locations are never resolved by the reader.</summary>
    public ImmutableArray<DmnImport> Imports { get; init; } = [];

    /// <summary>Supported decision requirements graph elements in source order.</summary>
    public ImmutableArray<DmnDrgElement> DrgElements { get; init; } = [];

    /// <summary>Supported artifacts in source order.</summary>
    public ImmutableArray<DmnArtifact> Artifacts { get; init; } = [];

    /// <summary>Other root elements, retained as read-only source XML.</summary>
    public ImmutableArray<DmnOpaqueElement> PreservedElements { get; init; } = [];

    /// <summary>Optional DMNDI container, distinct from semantic data.</summary>
    public DmnDiagramInterchange? DiagramInterchange { get; init; }

    /// <summary>The immutable original source, or null for a newly authored document.</summary>
    [JsonIgnore]
    public DmnSourceDocument? Source { get; internal init; }
}
