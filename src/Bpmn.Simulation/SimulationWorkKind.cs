using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>What a scheduled token does on its next step.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationWorkKind>))]
public enum SimulationWorkKind
{
    /// <summary>The token enters its node and the node's entry semantics run.</summary>
    Arrive,

    /// <summary>The token leaves its node along the outgoing Sequence Flows the node selects.</summary>
    Leave,
}
