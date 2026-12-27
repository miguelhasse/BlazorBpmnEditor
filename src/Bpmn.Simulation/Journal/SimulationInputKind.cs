using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation.Journal;

/// <summary>What caused a transition.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationInputKind>))]
public enum SimulationInputKind
{
    /// <summary>The host started the instance.</summary>
    Start,

    /// <summary>The engine performed the next agenda item, fired a join, or auto-advanced time.</summary>
    Step,

    /// <summary>The host chose flows for a pending decision.</summary>
    Decide,

    /// <summary>The host completed a waiting activity.</summary>
    CompleteActivity,

    /// <summary>The host failed an activity with an error code.</summary>
    FailActivity,

    /// <summary>The host published a message.</summary>
    PublishMessage,

    /// <summary>The host broadcast a signal.</summary>
    BroadcastSignal,

    /// <summary>The host advanced the virtual clock.</summary>
    AdvanceTime,

    /// <summary>The host wrote Process instance variables.</summary>
    SetVariables,

    /// <summary>The host cancelled the instance.</summary>
    Cancel,
}
