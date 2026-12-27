using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Journal;

/// <summary>The recorded cause of one transition, sufficient to apply it again.</summary>
/// <param name="Kind">What caused the transition.</param>
public sealed record SimulationInput(SimulationInputKind Kind)
{
    /// <summary>The token a decision is for.</summary>
    public long? TokenId { get; init; }

    /// <summary>The activity instance completed or failed.</summary>
    public long? ActivityId { get; init; }

    /// <summary>The chosen flows of a decision.</summary>
    public ImmutableArray<string>? FlowIds { get; init; }

    /// <summary>The message or signal name or id, the start event id, or the error code.</summary>
    public string? Name { get; init; }

    /// <summary>Variables supplied with the command.</summary>
    public ImmutableSortedDictionary<string, JsonElement>? Variables { get; init; }

    /// <summary>The virtual time to advance to.</summary>
    public DateTimeOffset? Until { get; init; }
}
