using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation;

/// <summary>
/// An immutable picture of a simulated Process instance after one transition.
/// </summary>
/// <remarks>
/// Every transition produces a new snapshot; none is ever modified, so a host may keep any number
/// of them, compare them, or hand them to another thread. Collections are keyed by
/// session-unique, creation-ordered identifiers, which is the order the engine visits them in.
/// </remarks>
public sealed record SimulationSnapshot
{
    /// <summary>The transition that produced this snapshot. Zero before the instance starts.</summary>
    public required long Transition { get; init; }

    /// <summary>The instance lifecycle state.</summary>
    public required SimulationStatus Status { get; init; }

    /// <summary>The virtual clock.</summary>
    public required DateTimeOffset Clock { get; init; }

    /// <summary>The id of the simulated Process.</summary>
    public required string ProcessId { get; init; }

    /// <summary>The Process instance scope, once started.</summary>
    public long? RootScopeId { get; init; }

    /// <summary>Live tokens.</summary>
    public ImmutableSortedDictionary<long, SimulationToken> Tokens { get; init; } = ImmutableSortedDictionary<long, SimulationToken>.Empty;

    /// <summary>Live execution scopes.</summary>
    public ImmutableSortedDictionary<long, SimulationScope> Scopes { get; init; } = ImmutableSortedDictionary<long, SimulationScope>.Empty;

    /// <summary>Live activity instances.</summary>
    public ImmutableSortedDictionary<long, SimulationActivityInstance> Activities { get; init; } = ImmutableSortedDictionary<long, SimulationActivityInstance>.Empty;

    /// <summary>Open event subscriptions.</summary>
    public ImmutableSortedDictionary<long, SimulationSubscription> Subscriptions { get; init; } = ImmutableSortedDictionary<long, SimulationSubscription>.Empty;

    /// <summary>Scheduled work, in execution order.</summary>
    public ImmutableArray<SimulationWorkItem> Agenda { get; init; } = [];

    /// <summary>How many times each Sequence Flow has carried a token.</summary>
    public ImmutableSortedDictionary<string, int> FlowTraversals { get; init; } = ImmutableSortedDictionary.Create<string, int>(StringComparer.Ordinal);

    /// <summary>How many times each flow node has been entered.</summary>
    public ImmutableSortedDictionary<string, int> NodeActivations { get; init; } = ImmutableSortedDictionary.Create<string, int>(StringComparer.Ordinal);

    /// <summary>Runtime faults and refusals raised against this instance.</summary>
    public ImmutableArray<SimulationDiagnostic> Incidents { get; init; } = [];

    /// <summary>The next identifier the engine will assign.</summary>
    public long NextId { get; init; } = 1;

    /// <summary>How many journal entries the instance has recorded; the next entry's sequence is one more.</summary>
    public long JournalLength { get; init; }

    /// <summary>Whether the instance can no longer change except by reset, replay or seek.</summary>
    public bool IsFinished => Status is SimulationStatus.Completed or SimulationStatus.Terminated
        or SimulationStatus.Faulted or SimulationStatus.Cancelled;

    /// <summary>The Process instance variables.</summary>
    public ImmutableSortedDictionary<string, JsonElement> Variables =>
        RootScopeId is { } root && Scopes.TryGetValue(root, out var scope)
            ? scope.Variables
            : ImmutableSortedDictionary.Create<string, JsonElement>(StringComparer.Ordinal);

    /// <summary>
    /// The variables visible from a scope: its own, overlaid on every enclosing scope's up to the
    /// nearest Process or called-Process scope.
    /// </summary>
    /// <param name="scopeId">The scope to look from.</param>
    /// <returns>The visible variables; empty when the scope does not exist.</returns>
    public ImmutableSortedDictionary<string, JsonElement> GetVisibleVariables(long scopeId)
    {
        var chain = new List<SimulationScope>();
        for (long? current = scopeId; current is { } id && Scopes.TryGetValue(id, out var scope); current = scope.ParentId)
        {
            chain.Add(scope);
            if (scope.Kind is SimulationScopeKind.Process or SimulationScopeKind.CalledProcess)
            {
                break;
            }
        }

        var builder = ImmutableSortedDictionary.CreateBuilder<string, JsonElement>(StringComparer.Ordinal);
        for (var index = chain.Count - 1; index >= 0; index--)
        {
            foreach (var (name, value) in chain[index].Variables)
            {
                builder[name] = value;
            }
        }

        return builder.ToImmutable();
    }
}
