namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// Decides how a Task-type activity proceeds when a token reaches it.
/// </summary>
/// <remarks>
/// Called once per activation, under the session's serialization, and its outcome is recorded so a
/// replay never calls it again. Implementations must not mutate the document. Sub-Processes and
/// Call Activities are executed by the engine and never reach a handler.
/// </remarks>
public interface ISimulationActivityHandler
{
    /// <summary>Decides the outcome of one activity instance.</summary>
    /// <param name="context">The activity instance.</param>
    /// <param name="cancellationToken">Cancels the decision.</param>
    /// <returns>The outcome.</returns>
    public ValueTask<SimulationActivityOutcome> HandleAsync(SimulationActivityContext context, CancellationToken cancellationToken);
}
