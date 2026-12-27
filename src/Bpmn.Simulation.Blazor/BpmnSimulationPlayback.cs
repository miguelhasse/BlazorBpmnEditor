namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>Whether a simulation is advancing on its own.</summary>
public enum BpmnSimulationPlayback
{
    /// <summary>Nothing is advancing; the simulation moves only when asked.</summary>
    Stopped,

    /// <summary>Steps are being taken one after another at the playback speed.</summary>
    Playing,

    /// <summary>Playback was interrupted and can be resumed.</summary>
    Paused,
}
