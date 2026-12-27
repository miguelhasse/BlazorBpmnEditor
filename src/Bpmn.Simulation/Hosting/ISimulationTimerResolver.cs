namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// Resolves timer event definitions to virtual due times.
/// </summary>
/// <remarks>
/// The engine never reads a wall clock: every due time comes from here, relative to the virtual
/// clock, and is recorded so replay never asks again.
/// </remarks>
public interface ISimulationTimerResolver
{
    /// <summary>Resolves when a timer fires.</summary>
    /// <param name="context">The timer.</param>
    /// <returns>The virtual due time, or <see langword="null"/> when the timer cannot be resolved.</returns>
    public DateTimeOffset? Resolve(SimulationTimerContext context);
}
