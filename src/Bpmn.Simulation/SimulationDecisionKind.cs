using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>Which rule produced a pending gateway decision.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationDecisionKind>))]
public enum SimulationDecisionKind
{
    /// <summary>Exactly one candidate flow must be chosen.</summary>
    Exclusive,

    /// <summary>One or more candidate flows must be chosen.</summary>
    Inclusive,
}
