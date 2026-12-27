using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>The state of a live activity instance.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationActivityState>))]
public enum SimulationActivityState
{
    /// <summary>Executing: its child scope, loop iterations or a delayed completion are in progress.</summary>
    Active,

    /// <summary>Waiting for the host to complete or fail it, or for the message it receives.</summary>
    Waiting,
}
