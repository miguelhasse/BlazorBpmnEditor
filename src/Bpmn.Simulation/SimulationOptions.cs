using Hasseware.Bpmn.Simulation.Hosting;

namespace Hasseware.Bpmn.Simulation;

/// <summary>How a <see cref="SimulationSession"/> executes and which host services it uses.</summary>
/// <remarks>
/// Every default is deterministic and free of side effects: no script runs, no service is called
/// and no wall clock is read.
/// </remarks>
public sealed record SimulationOptions
{
    /// <summary>The Process to simulate. Optional when the document has a single executable or a single Process.</summary>
    public string? ProcessId { get; init; }

    /// <summary>The virtual clock's starting value.</summary>
    public DateTimeOffset StartTime { get; init; } = DateTimeOffset.UnixEpoch;

    /// <summary>Execution limits.</summary>
    public SimulationLimits Limits { get; init; } = SimulationLimits.Default;

    /// <summary>
    /// Whether <see cref="SimulationSession.RunAsync"/> and <see cref="SimulationSession.StepAsync"/>
    /// advance the virtual clock to the next due timer when nothing else can progress.
    /// </summary>
    public bool AdvanceTimeAutomatically { get; init; }

    /// <summary>Whether a start is refused when the Process contains any unsupported construct, reachable or not.</summary>
    public bool RejectUnsupportedConstructs { get; init; }

    /// <summary>How many transitions apart the session keeps snapshots for seek. Must be positive.</summary>
    public int CheckpointInterval { get; init; } = 64;

    /// <summary>Decides how Task-type activities proceed.</summary>
    public ISimulationActivityHandler ActivityHandler { get; init; } = DefaultSimulationActivityHandler.Instance;

    /// <summary>Chooses flows before conditions are evaluated. Defers by default.</summary>
    public ISimulationDecisionProvider DecisionProvider { get; init; } = new ScriptedSimulationDecisionProvider();

    /// <summary>Evaluates conditions and loop expressions.</summary>
    public ISimulationExpressionEvaluator ExpressionEvaluator { get; init; } = BasicSimulationExpressionEvaluator.Instance;

    /// <summary>Resolves Call Activity targets.</summary>
    public ISimulationProcessResolver ProcessResolver { get; init; } = DocumentSimulationProcessResolver.CallingDocumentOnly;

    /// <summary>Resolves timer due times on the virtual clock.</summary>
    public ISimulationTimerResolver TimerResolver { get; init; } = Iso8601SimulationTimerResolver.Instance;
}
