using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>Why the engine needs an expression's value.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationExpressionPurpose>))]
public enum SimulationExpressionPurpose
{
    /// <summary>A Sequence Flow condition; a boolean is expected.</summary>
    Condition,

    /// <summary>A multi-instance loop cardinality; a non-negative integer is expected.</summary>
    LoopCardinality,

    /// <summary>A multi-instance completion condition; a boolean is expected.</summary>
    CompletionCondition,

    /// <summary>A standard-loop condition; a boolean is expected.</summary>
    LoopCondition,
}
