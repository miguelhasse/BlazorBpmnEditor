using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation.Engine;

namespace Hasseware.Bpmn.Simulation;

/// <summary>Compiles BPMN Processes into execution graphs and reports what can and cannot be simulated.</summary>
public static class SimulationCompiler
{
    /// <summary>Compiles one Process of a document.</summary>
    /// <param name="document">The document. It is read and never modified.</param>
    /// <param name="processId">The Process to compile, or <see langword="null"/> to select the single executable or single Process.</param>
    /// <returns>The compilation and its diagnostics.</returns>
    public static SimulationCompilation Compile(BpmnDocument document, string? processId = null)
    {
        var (graph, diagnostics) = ExecutionGraphBuilder.Build(document, processId, "0");
        return new SimulationCompilation(graph, diagnostics);
    }
}
