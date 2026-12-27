using Hasseware.Bpmn.Simulation;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>An event the simulation is waiting for.</summary>
/// <param name="SubscriptionId">The engine's subscription id, which the trigger command addresses.</param>
/// <param name="ElementId">The catching node.</param>
/// <param name="ElementName">That node's name, when it has one.</param>
/// <param name="Trigger">What kind of event it waits for.</param>
/// <param name="Kind">How the node waits: an intermediate catch, an event-based gateway target, a boundary and so on.</param>
/// <param name="EventName">The message or signal name a trigger publishes, when the event has one.</param>
/// <param name="DueAt">When a timer is due, in virtual time.</param>
/// <param name="IsInterrupting">Whether a boundary event cancels the activity it is attached to.</param>
public sealed record BpmnSimulationEventView(
    long SubscriptionId,
    string ElementId,
    string? ElementName,
    SimulationTriggerKind Trigger,
    SimulationSubscriptionKind Kind,
    string? EventName,
    DateTimeOffset? DueAt,
    bool IsInterrupting);
