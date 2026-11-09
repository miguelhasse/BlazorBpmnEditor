using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A standard decision requirements graph node.</summary>
public abstract record DmnDrgElement : DmnNamedElement
{
    /// <summary>Requirements owned by this node, in source order.</summary>
    public ImmutableArray<DmnRequirement> Requirements { get; init; } = [];
}
