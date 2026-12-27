namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// A deterministic decision provider that returns queued flow choices per element.
/// </summary>
/// <remarks>
/// Each arrival at an element takes its next queued choice, so a loop that revisits a gateway can be
/// scripted iteration by iteration. With nothing queued it defers. Session reset rewinds every queue.
/// </remarks>
public sealed class ScriptedSimulationDecisionProvider : ISimulationDecisionProvider, IResettableSimulationService
{
    private readonly ElementScript<string[]> _choices = new();

    /// <summary>Whether an element whose queue is exhausted keeps returning its last choice.</summary>
    public bool RepeatLastDecision { get; init; }

    /// <summary>Queues the flows to choose on the next arrival at an element.</summary>
    /// <param name="elementId">The gateway or activity id.</param>
    /// <param name="flowIds">The flows to take.</param>
    /// <returns>This provider.</returns>
    public ScriptedSimulationDecisionProvider Enqueue(string elementId, params IEnumerable<string> flowIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(elementId);
        ArgumentNullException.ThrowIfNull(flowIds);
        _choices.Add(elementId, [.. flowIds]);
        return this;
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>?> DecideAsync(SimulationDecisionContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        IReadOnlyList<string>? choice = _choices.Next(context.Element.Id, RepeatLastDecision) is { } flows ? flows : null;
        return ValueTask.FromResult(choice);
    }

    /// <inheritdoc />
    public void Reset() => _choices.Reset();
}
