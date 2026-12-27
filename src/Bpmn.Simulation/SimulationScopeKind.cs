using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>What created an execution scope.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationScopeKind>))]
public enum SimulationScopeKind
{
    /// <summary>The simulated Process instance itself. Owns the instance variables.</summary>
    Process,

    /// <summary>An embedded Sub-Process instance. Shares the variables of its enclosing scope.</summary>
    SubProcess,

    /// <summary>A Process instance started by a Call Activity. Owns a copy of the caller's variables.</summary>
    CalledProcess,

    /// <summary>One iteration of a multi-instance or standard-loop activity. Owns its loop variables.</summary>
    LoopIteration,
}
