using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A decision service and its ordered references.</summary>
public sealed record DmnDecisionService : DmnDrgElement
{
    /// <summary>Optional service variable.</summary>
    public DmnInformationItem? Variable { get; init; }

    /// <summary>Output decisions.</summary>
    public ImmutableArray<DmnElementReference> OutputDecisions { get; init; } = [];

    /// <summary>Encapsulated decisions.</summary>
    public ImmutableArray<DmnElementReference> EncapsulatedDecisions { get; init; } = [];

    /// <summary>Input decisions.</summary>
    public ImmutableArray<DmnElementReference> InputDecisions { get; init; } = [];

    /// <summary>Input-data references.</summary>
    public ImmutableArray<DmnElementReference> InputData { get; init; } = [];
}
