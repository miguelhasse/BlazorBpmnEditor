namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// A deterministic activity handler that returns queued outcomes per activity element.
/// </summary>
/// <remarks>
/// Each activation of an element takes the next queued outcome for it. Once an element's queue is
/// exhausted its last outcome repeats when <see cref="RepeatLastOutcome"/> is set; otherwise the
/// fallback handler decides. Use it for mocked Service Task responses and scripted User Task
/// outcomes. Session reset rewinds every queue.
/// </remarks>
/// <param name="fallback">Decides for elements with no queued outcome. Defaults to <see cref="DefaultSimulationActivityHandler"/>.</param>
public sealed class MockSimulationActivityHandler(ISimulationActivityHandler? fallback = null)
    : ISimulationActivityHandler, IResettableSimulationService
{
    private readonly ISimulationActivityHandler _fallback = fallback ?? DefaultSimulationActivityHandler.Instance;
    private readonly ElementScript<SimulationActivityOutcome> _outcomes = new();

    /// <summary>Whether an element whose queue is exhausted keeps returning its last outcome.</summary>
    public bool RepeatLastOutcome { get; init; }

    /// <summary>Queues an outcome for the next activation of an element.</summary>
    /// <param name="elementId">The activity element id.</param>
    /// <param name="outcome">The outcome.</param>
    /// <returns>This handler.</returns>
    public MockSimulationActivityHandler Enqueue(string elementId, SimulationActivityOutcome outcome)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(elementId);
        ArgumentNullException.ThrowIfNull(outcome);
        _outcomes.Add(elementId, outcome);
        return this;
    }

    /// <inheritdoc />
    public ValueTask<SimulationActivityOutcome> HandleAsync(SimulationActivityContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _outcomes.Next(context.Element.Id, RepeatLastOutcome) is { } outcome
            ? ValueTask.FromResult(outcome)
            : _fallback.HandleAsync(context, cancellationToken);
    }

    /// <inheritdoc />
    public void Reset()
    {
        _outcomes.Reset();
        (_fallback as IResettableSimulationService)?.Reset();
    }
}
