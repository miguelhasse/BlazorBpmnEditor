namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// Resolves Call Activity targets to Processes.
/// </summary>
/// <remarks>
/// Resolution must be deterministic for a given request: the engine caches each answer for the
/// lifetime of the session, so replays and resets reuse it without asking again.
/// </remarks>
public interface ISimulationProcessResolver
{
    /// <summary>Resolves a Call Activity target.</summary>
    /// <param name="request">The target.</param>
    /// <returns>The Process to start, or <see langword="null"/> when it cannot be resolved.</returns>
    public SimulationProcessResolution? Resolve(SimulationProcessRequest request);
}
