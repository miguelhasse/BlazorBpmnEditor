using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>How an activity handler wants an activity to proceed.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationActivityOutcomeKind>))]
public enum SimulationActivityOutcomeKind
{
    /// <summary>Complete now, writing the outcome variables.</summary>
    Complete,

    /// <summary>Wait until the host completes or fails the activity.</summary>
    Wait,

    /// <summary>Fail with an error code that Boundary Error Events may catch.</summary>
    Fail,

    /// <summary>Complete after the virtual clock advances by the outcome delay.</summary>
    Delay,
}
