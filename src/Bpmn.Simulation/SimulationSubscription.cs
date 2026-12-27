using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation;

/// <summary>An open event subscription.</summary>
/// <param name="Id">Session-unique identifier, assigned in creation order. Deliveries are ordered by it.</param>
/// <param name="Kind">What happens when it fires.</param>
/// <param name="Trigger">What fires it.</param>
/// <param name="ScopeId">The scope the catching element executes in.</param>
/// <param name="NodeId">The catching flow node.</param>
public sealed record SimulationSubscription(
    long Id,
    SimulationSubscriptionKind Kind,
    SimulationTriggerKind Trigger,
    long ScopeId,
    string NodeId)
{
    /// <summary>The referenced Message or Signal definition id, when declared.</summary>
    public string? EventRef { get; init; }

    /// <summary>The referenced Message or Signal name, when declared.</summary>
    public string? EventName { get; init; }

    /// <summary>When a timer subscription fires on the virtual clock.</summary>
    public DateTimeOffset? DueAt { get; init; }

    /// <summary>The waiting token, for catch events and Event-Based Gateways.</summary>
    public long? TokenId { get; init; }

    /// <summary>The activity instance the subscription belongs to, for boundary, receive and delay subscriptions.</summary>
    public long? ActivityId { get; init; }

    /// <summary>The Event-Based Gateway token whose sibling subscriptions are withdrawn when this one fires.</summary>
    public long? GroupId { get; init; }

    /// <summary>The Sequence Flow from the Event-Based Gateway to the catching node.</summary>
    public string? GatewayFlowId { get; init; }

    /// <summary>Whether a Boundary Event interrupts its host.</summary>
    public bool Interrupting { get; init; }

    /// <summary>Variables applied when the subscription fires, for delayed activity completions.</summary>
    public ImmutableSortedDictionary<string, JsonElement>? Payload { get; init; }
}
