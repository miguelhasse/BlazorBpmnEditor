using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>What a token is doing at its current node.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationTokenState>))]
public enum SimulationTokenState
{
    /// <summary>Scheduled on the agenda: it will arrive at or leave its node on a later step.</summary>
    Ready,

    /// <summary>Held by an activity instance until that activity completes or is cancelled.</summary>
    InActivity,

    /// <summary>Waiting at a catch event or Event-Based Gateway for an event subscription to fire.</summary>
    WaitingForEvent,

    /// <summary>Waiting at a joining gateway for its synchronization condition.</summary>
    WaitingAtJoin,

    /// <summary>Waiting for the host to choose outgoing Sequence Flows.</summary>
    AwaitingDecision,
}
