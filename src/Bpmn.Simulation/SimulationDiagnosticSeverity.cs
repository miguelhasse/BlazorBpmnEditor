using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation;

/// <summary>How much a simulation diagnostic matters.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationDiagnosticSeverity>))]
public enum SimulationDiagnosticSeverity
{
    /// <summary>Something the simulation deliberately does not model, such as an unevaluated data association.</summary>
    Info,

    /// <summary>A construct the engine cannot execute. It faults the session only when a token reaches it.</summary>
    Warning,

    /// <summary>A defect that prevents the simulation from starting or continuing.</summary>
    Error,
}
