using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>Why <see cref="SimulationSession.RunAsync"/> returned.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationStopReason>))]
public enum SimulationStopReason
{
    /// <summary>The instance has not been started.</summary>
    NotStarted,

    /// <summary>The instance completed, terminated, faulted or was cancelled.</summary>
    Finished,

    /// <summary>The instance waits for the host.</summary>
    Waiting,

    /// <summary>The instance can never progress.</summary>
    Stalled,

    /// <summary><see cref="SimulationSession.Pause"/> was requested.</summary>
    Paused,

    /// <summary>The run reached the step budget the caller gave it.</summary>
    StepBudgetReached,
}
