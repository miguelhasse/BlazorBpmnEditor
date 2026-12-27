using System.Collections.Immutable;

using Hasseware.Bpmn.Simulation.Engine;

namespace Hasseware.Bpmn.Simulation;

/// <summary>The result of compiling a Process for simulation.</summary>
public sealed class SimulationCompilation
{
    internal SimulationCompilation(ExecutionGraph? graph, IEnumerable<SimulationDiagnostic> diagnostics)
    {
        Graph = graph;
        Diagnostics = [.. diagnostics];
    }

    /// <summary>The compiled Process, or <see langword="null"/> when none could be selected.</summary>
    public string? ProcessId => Graph?.Process.Id;

    /// <summary>Structural errors, unsupported constructs and deliberately ignored semantics, in discovery order.</summary>
    public ImmutableArray<SimulationDiagnostic> Diagnostics { get; }

    /// <summary>Whether a structural error prevents the Process from starting.</summary>
    public bool HasErrors => Graph is null || Diagnostics.Any(diagnostic => diagnostic.Severity == SimulationDiagnosticSeverity.Error);

    /// <summary>Whether the Process contains a construct the engine refuses to execute.</summary>
    public bool HasUnsupportedConstructs => Diagnostics.Any(diagnostic => diagnostic.Severity == SimulationDiagnosticSeverity.Warning);

    internal ExecutionGraph? Graph { get; }
}
