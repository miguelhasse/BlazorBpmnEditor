using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>What fires an event subscription.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationTriggerKind>))]
public enum SimulationTriggerKind
{
    /// <summary>A message published by the host.</summary>
    Message,

    /// <summary>A signal broadcast by the host or thrown inside the simulation.</summary>
    Signal,

    /// <summary>The virtual clock reaching a due time.</summary>
    Timer,
}
