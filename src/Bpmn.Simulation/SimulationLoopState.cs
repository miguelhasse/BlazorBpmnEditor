using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation;

/// <summary>Bookkeeping for a multi-instance or standard-loop activity body.</summary>
/// <param name="IsSequential">Whether iterations run one after another.</param>
/// <param name="Total">The planned iteration count, or <see langword="null"/> for a standard loop.</param>
/// <param name="Started">How many iterations have been started.</param>
/// <param name="Completed">How many iterations have completed.</param>
public sealed record SimulationLoopState(bool IsSequential, int? Total, int Started, int Completed)
{
    /// <summary>The input collection items, for a collection-driven multi-instance activity.</summary>
    public ImmutableArray<JsonElement> InputItems { get; init; } = [];

    /// <summary>The output data item of each completed iteration, by iteration index.</summary>
    public ImmutableSortedDictionary<int, JsonElement> Outputs { get; init; } = ImmutableSortedDictionary<int, JsonElement>.Empty;

    /// <summary>How many iterations are running now.</summary>
    public int Active => Started - Completed;
}
