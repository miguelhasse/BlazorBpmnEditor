using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>The lifecycle state of a simulated process instance.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationStatus>))]
public enum SimulationStatus
{
    /// <summary>The session exists but has not been started.</summary>
    NotStarted,

    /// <summary>The agenda holds work the engine can perform without outside input.</summary>
    Running,

    /// <summary>Nothing can progress until the host completes a task, decides a gateway, delivers an event or advances time.</summary>
    Waiting,

    /// <summary>Tokens remain, but no work, decision, event or timer can ever move them, typically at an unsatisfied join.</summary>
    Stalled,

    /// <summary>Every token reached an end.</summary>
    Completed,

    /// <summary>A Terminate End Event ended the instance.</summary>
    Terminated,

    /// <summary>An unsupported construct, an uncaught error, a host failure or an execution limit stopped the instance.</summary>
    Faulted,

    /// <summary>The host cancelled the instance.</summary>
    Cancelled,
}
