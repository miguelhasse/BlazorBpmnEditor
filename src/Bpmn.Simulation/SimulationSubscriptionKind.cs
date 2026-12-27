using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>What happens when an event subscription fires.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationSubscriptionKind>))]
public enum SimulationSubscriptionKind
{
    /// <summary>A token waiting at an Intermediate Catch Event leaves it.</summary>
    CatchEvent,

    /// <summary>The token at an Event-Based Gateway moves to the target that fired; the other targets are withdrawn.</summary>
    EventGatewayTarget,

    /// <summary>A Boundary Event fires, interrupting its host activity or spawning a parallel token.</summary>
    BoundaryEvent,

    /// <summary>A waiting Receive Task completes.</summary>
    ReceiveTask,

    /// <summary>An activity the host delayed by virtual time completes.</summary>
    ActivityDelay,
}
