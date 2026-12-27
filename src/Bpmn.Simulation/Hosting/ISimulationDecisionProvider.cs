namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// Chooses outgoing Sequence Flows at gateways and conditional activities.
/// </summary>
/// <remarks>
/// Consulted before conditions are evaluated, so an explicit decision always wins. Returning
/// <see langword="null"/> defers to condition evaluation and, when that cannot decide, leaves the
/// token waiting for <see cref="SimulationSession.DecideAsync"/>. The answer is recorded so replay
/// never consults the provider again.
/// </remarks>
public interface ISimulationDecisionProvider
{
    /// <summary>Chooses flows for a pending decision.</summary>
    /// <param name="context">The pending decision.</param>
    /// <param name="cancellationToken">Cancels the decision.</param>
    /// <returns>The chosen flow ids, or <see langword="null"/> to defer.</returns>
    public ValueTask<IReadOnlyList<string>?> DecideAsync(SimulationDecisionContext context, CancellationToken cancellationToken);
}
