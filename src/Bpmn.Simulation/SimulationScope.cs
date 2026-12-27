using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation;

/// <summary>An execution scope: the Process instance, a Sub-Process instance, a called Process or a loop iteration.</summary>
/// <remarks>
/// Gateway synchronization, scope completion and cancellation are all evaluated per scope, so two
/// iterations of one Sub-Process can never satisfy each other's joins.
/// </remarks>
/// <param name="Id">Session-unique identifier, assigned in creation order.</param>
/// <param name="ParentId">The enclosing scope, or <see langword="null"/> for the Process instance.</param>
/// <param name="Kind">What created the scope.</param>
/// <param name="GraphKey">The compiled Process the scope executes.</param>
/// <param name="ContainerId">The Process or Sub-Process element whose flow nodes the scope executes.</param>
/// <param name="OwnerActivityId">The activity instance waiting on this scope, when there is one.</param>
public sealed record SimulationScope(
    long Id,
    long? ParentId,
    SimulationScopeKind Kind,
    string GraphKey,
    string ContainerId,
    long? OwnerActivityId = null)
{
    /// <summary>Variables owned by this scope. Lookups fall back to enclosing scopes.</summary>
    public ImmutableSortedDictionary<string, JsonElement> Variables { get; init; } =
        ImmutableSortedDictionary.Create<string, JsonElement>(StringComparer.Ordinal);

    /// <summary>The zero-based iteration index, for <see cref="SimulationScopeKind.LoopIteration"/> scopes.</summary>
    public int? IterationIndex { get; init; }
}
