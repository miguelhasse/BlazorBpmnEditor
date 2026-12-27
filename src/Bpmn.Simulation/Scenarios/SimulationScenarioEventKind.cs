using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation.Scenarios;

/// <summary>The kind of an external stimulus in a <see cref="SimulationScenario"/>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationScenarioEventKind>))]
public enum SimulationScenarioEventKind
{
    /// <summary>Publishes a message to the earliest subscription waiting for it.</summary>
    Message,

    /// <summary>Broadcasts a signal.</summary>
    Signal,

    /// <summary>Advances virtual time by <see cref="SimulationScenarioEvent.Duration"/> or to <see cref="SimulationScenarioEvent.Until"/>.</summary>
    AdvanceTime,

    /// <summary>Sets process variables.</summary>
    SetVariables,

    /// <summary>Completes the earliest waiting instance of the activity named by <see cref="SimulationScenarioEvent.Name"/>.</summary>
    CompleteActivity,

    /// <summary>Cancels the instance.</summary>
    Cancel,
}
