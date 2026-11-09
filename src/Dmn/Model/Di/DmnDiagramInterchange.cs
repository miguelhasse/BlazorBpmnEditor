using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>The optional DMNDI container and its diagrams and read-only shared styles.</summary>
public sealed record DmnDiagramInterchange : DmnNode
{
    /// <summary>Diagrams in source order.</summary>
    public ImmutableArray<DmnDiagram> Diagrams { get; init; } = [];

    /// <summary>Shared styles retained read-only.</summary>
    public ImmutableArray<DmnOpaqueElement> Styles { get; init; } = [];
}
