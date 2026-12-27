namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>Aborts a transition with a fault the session records instead of the transition's partial work.</summary>
internal sealed class SimulationFaultException(SimulationDiagnostic diagnostic) : Exception(diagnostic.Message)
{
    public SimulationDiagnostic Diagnostic { get; } = diagnostic;
}
