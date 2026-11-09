using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>A DMNDI diagram, independent of semantic node identity.</summary>
public sealed record DmnDiagram : DmnNode
{
    /// <summary>Optional diagram id.</summary>
    public string? Id { get; init; }

    /// <summary>Optional diagram name.</summary>
    public string? Name { get; init; }

    /// <summary>Optional documentation attribute.</summary>
    public string? Documentation { get; init; }

    /// <summary>Optional resolution in user units per inch.</summary>
    public double? Resolution { get; init; }

    /// <summary>Optional shared style id reference.</summary>
    public string? SharedStyle { get; init; }

    /// <summary>Explicit alternative input-data rendering flag.</summary>
    public bool? UseAlternativeInputDataShape { get; init; }

    /// <summary>Optional diagram size.</summary>
    public DmnSize? Size { get; init; }

    /// <summary>Shapes and edges in source order.</summary>
    public ImmutableArray<DmnDiagramElement> Elements { get; init; } = [];
}
