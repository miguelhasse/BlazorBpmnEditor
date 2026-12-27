using System.Collections.Immutable;
using System.Text.Json;

using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation.Engine;
using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation;

/// <summary>
/// A deterministic, headless simulation of one BPMN process instance.
/// </summary>
/// <remarks>
/// <para>
/// A session is a timeline of <see cref="SimulationTransition"/>s over immutable
/// <see cref="SimulationSnapshot"/>s. Each command or step appends exactly one transition; every
/// answer obtained from a host service is recorded in it, so the timeline can be replayed
/// without the host and reproduces identical snapshots.
/// </para>
/// <para>
/// All members are safe to call concurrently: commands are serialized in arrival order and each
/// one observes the state left by the previous one. The source <see cref="BpmnDocument"/> is
/// never modified.
/// </para>
/// </remarks>
public sealed class SimulationSession : IAsyncDisposable
{
    private readonly SimulationEngine? _engine;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<SimulationTransition> _timeline = [];
    private readonly SortedDictionary<long, SimulationSnapshot> _checkpoints = [];
    private readonly SimulationSnapshot _initial;
    private SimulationSnapshot _snapshot;
    private volatile bool _paused;
    private volatile bool _disposed;

    private SimulationSession(BpmnDocument document, SimulationOptions options)
    {
        Document = document;
        Options = options;
        Compilation = SimulationCompiler.Compile(document, options.ProcessId);
        if (Compilation.Graph is not null)
        {
            _engine = new SimulationEngine(Compilation, options);
            _initial = _engine.Initial;
        }
        else
        {
            _initial = new SimulationSnapshot
            {
                Transition = 0,
                Status = SimulationStatus.NotStarted,
                Clock = options.StartTime,
                ProcessId = options.ProcessId ?? string.Empty,
            };
        }

        _snapshot = _initial;
        _checkpoints[0] = _initial;
    }

    /// <summary>Gets the simulated document. It is never modified.</summary>
    public BpmnDocument Document { get; }

    /// <summary>Gets the options and host services of the session.</summary>
    public SimulationOptions Options { get; }

    /// <summary>Gets the compilation of the simulated process, with every structural and unsupported-construct diagnostic.</summary>
    public SimulationCompilation Compilation { get; }

    /// <summary>Gets the snapshot at the current <see cref="Position"/>.</summary>
    public SimulationSnapshot Snapshot => _snapshot;

    /// <summary>Gets the number of the transition the session is positioned at; <c>0</c> is the initial state.</summary>
    public long Position => _snapshot.Transition;

    /// <summary>Gets the number of recorded transitions, which may exceed <see cref="Position"/> after a seek.</summary>
    public long Head
    {
        get
        {
            lock (_timeline)
            {
                return _timeline.Count;
            }
        }
    }

    /// <summary>Gets every recorded transition, including those after <see cref="Position"/> after a seek.</summary>
    public ImmutableArray<SimulationTransition> Transitions
    {
        get
        {
            lock (_timeline)
            {
                return [.. _timeline];
            }
        }
    }

    /// <summary>Gets the journal entries of the transitions up to <see cref="Position"/>.</summary>
    public ImmutableArray<SimulationJournalEntry> Journal
    {
        get
        {
            lock (_timeline)
            {
                return [.. _timeline.Take((int)Position).SelectMany(transition => transition.Entries)];
            }
        }
    }

    /// <summary>Gets a value indicating whether <see cref="Pause"/> stopped automatic execution.</summary>
    public bool IsPaused => _paused;

    /// <summary>Creates a session for a process of a document.</summary>
    /// <param name="document">The BPMN document; it is never modified.</param>
    /// <param name="options">Options and host services; <see langword="null"/> uses the deterministic defaults.</param>
    /// <returns>A session positioned before the start of the instance.</returns>
    public static SimulationSession Create(BpmnDocument document, SimulationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new SimulationSession(document, options ?? new SimulationOptions());
    }

    /// <summary>
    /// Rebuilds a session from a recorded timeline without consulting any host service.
    /// </summary>
    /// <param name="document">The document the timeline was recorded against.</param>
    /// <param name="transitions">The recorded transitions, in order.</param>
    /// <param name="options">The options the timeline was recorded with.</param>
    /// <param name="cancellationToken">Cancels the reconstruction.</param>
    /// <returns>A session positioned at the last transition.</returns>
    /// <exception cref="SimulationReplayException">The recording does not match the document.</exception>
    public static async Task<SimulationSession> RestoreAsync(
        BpmnDocument document,
        IEnumerable<SimulationTransition> transitions,
        SimulationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transitions);
        var session = Create(document, options);
        var engine = session._engine ?? throw new SimulationReplayException("The document does not compile.");
        foreach (var transition in transitions)
        {
            if (transition.Number != session._snapshot.Transition + 1)
            {
                throw new SimulationReplayException($"Transition {transition.Number} is out of sequence.");
            }

            session._snapshot = await engine.ReplayAsync(session._snapshot, transition, cancellationToken).ConfigureAwait(false);
            session.Append(transition);
        }

        return session;
    }

    /// <summary>Starts the instance at a start event.</summary>
    /// <param name="startEventId">The start event; <see langword="null"/> uses the single none start event of the process.</param>
    /// <param name="variables">Initial process variables.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command.</returns>
    public Task<SimulationCommandResult> StartAsync(
        string? startEventId = null,
        IReadOnlyDictionary<string, JsonElement>? variables = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(new SimulationInput(SimulationInputKind.Start) { Name = startEventId, Variables = SimulationValue.Freeze(variables) }, cancellationToken);

    /// <summary>
    /// Executes one transition: re-applies the next recorded transition when positioned before
    /// <see cref="Head"/>, otherwise processes the next unit of ready work.
    /// </summary>
    /// <param name="cancellationToken">Cancels the step.</param>
    /// <returns>The outcome of the step; rejected when no work is ready.</returns>
    public async Task<SimulationCommandResult> StepAsync(CancellationToken cancellationToken = default)
    {
        await EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await StepCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Executes transitions until the instance finishes, waits for input, is paused, or the step budget is used.</summary>
    /// <param name="maxSteps">The step budget; <see langword="null"/> runs until another stop reason applies.</param>
    /// <param name="cancellationToken">Cancels the run between transitions.</param>
    /// <returns>Why the run stopped.</returns>
    public async Task<SimulationRunResult> RunAsync(int? maxSteps = null, CancellationToken cancellationToken = default)
    {
        var executed = 0;
        while (true)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_paused)
            {
                return new SimulationRunResult(SimulationStopReason.Paused, _snapshot, executed);
            }

            if (maxSteps is { } budget && executed >= budget)
            {
                return new SimulationRunResult(SimulationStopReason.StepBudgetReached, _snapshot, executed);
            }

            await EnterAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var reason = StopReason();
                if (reason is not null)
                {
                    return new SimulationRunResult(reason.Value, _snapshot, executed);
                }

                await StepCoreAsync(cancellationToken).ConfigureAwait(false);
                executed++;
            }
            finally
            {
                _gate.Release();
            }
        }
    }

    /// <summary>Stops <see cref="RunAsync"/> after its current transition; commands and steps remain possible.</summary>
    public void Pause() => _paused = true;

    /// <summary>Clears <see cref="IsPaused"/> and continues running.</summary>
    /// <param name="maxSteps">The step budget of the continued run.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>Why the run stopped.</returns>
    public Task<SimulationRunResult> ResumeAsync(int? maxSteps = null, CancellationToken cancellationToken = default)
    {
        _paused = false;
        return RunAsync(maxSteps, cancellationToken);
    }

    /// <summary>Chooses the outgoing flows of a token that awaits a gateway or conditional-flow decision.</summary>
    /// <param name="tokenId">The token in <see cref="SimulationTokenState.AwaitingDecision"/>.</param>
    /// <param name="flowIds">The chosen candidate flows; exactly one for an exclusive decision.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command.</returns>
    public Task<SimulationCommandResult> DecideAsync(long tokenId, IEnumerable<string> flowIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(flowIds);
        return ExecuteAsync(new SimulationInput(SimulationInputKind.Decide) { TokenId = tokenId, FlowIds = [.. flowIds] }, cancellationToken);
    }

    /// <summary>Completes a waiting activity, such as a User Task.</summary>
    /// <param name="activityId">The waiting activity instance.</param>
    /// <param name="variables">Variables the activity outputs.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command.</returns>
    public Task<SimulationCommandResult> CompleteActivityAsync(
        long activityId,
        IReadOnlyDictionary<string, JsonElement>? variables = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(new SimulationInput(SimulationInputKind.CompleteActivity) { ActivityId = activityId, Variables = SimulationValue.Freeze(variables) }, cancellationToken);

    /// <summary>Fails a waiting activity with a BPMN error, which error boundary events may catch.</summary>
    /// <param name="activityId">The waiting activity instance.</param>
    /// <param name="errorCode">The error code, matched against error boundary events.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command.</returns>
    public Task<SimulationCommandResult> FailActivityAsync(long activityId, string errorCode, CancellationToken cancellationToken = default) =>
        ExecuteAsync(new SimulationInput(SimulationInputKind.FailActivity) { ActivityId = activityId, Name = errorCode }, cancellationToken);

    /// <summary>Delivers a message to the earliest subscription that waits for it.</summary>
    /// <param name="name">The message id, message name, or catching element id.</param>
    /// <param name="variables">The message payload, written to the receiving scope.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command; rejected when nothing waits for the message.</returns>
    public Task<SimulationCommandResult> PublishMessageAsync(
        string name,
        IReadOnlyDictionary<string, JsonElement>? variables = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(new SimulationInput(SimulationInputKind.PublishMessage) { Name = name, Variables = SimulationValue.Freeze(variables) }, cancellationToken);

    /// <summary>Broadcasts a signal to every subscription that waits for it.</summary>
    /// <param name="name">The signal id, signal name, or catching element id.</param>
    /// <param name="variables">The signal payload.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command.</returns>
    public Task<SimulationCommandResult> BroadcastSignalAsync(
        string name,
        IReadOnlyDictionary<string, JsonElement>? variables = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(new SimulationInput(SimulationInputKind.BroadcastSignal) { Name = name, Variables = SimulationValue.Freeze(variables) }, cancellationToken);

    /// <summary>Advances the virtual clock, firing every timer due on the way in due-time order.</summary>
    /// <param name="until">The new virtual time; it must not precede the current one.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command.</returns>
    public Task<SimulationCommandResult> AdvanceTimeAsync(DateTimeOffset until, CancellationToken cancellationToken = default) =>
        ExecuteAsync(new SimulationInput(SimulationInputKind.AdvanceTime) { Until = until }, cancellationToken);

    /// <summary>Advances the virtual clock by a duration.</summary>
    /// <param name="duration">The non-negative duration.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command.</returns>
    public Task<SimulationCommandResult> AdvanceTimeAsync(TimeSpan duration, CancellationToken cancellationToken = default) =>
        AdvanceTimeAsync(_snapshot.Clock + duration, cancellationToken);

    /// <summary>Sets process variables.</summary>
    /// <param name="variables">The variables to set.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command.</returns>
    public Task<SimulationCommandResult> SetVariablesAsync(IReadOnlyDictionary<string, JsonElement> variables, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(variables);
        return ExecuteAsync(new SimulationInput(SimulationInputKind.SetVariables) { Variables = SimulationValue.Freeze(variables) }, cancellationToken);
    }

    /// <summary>Cancels the instance, cancelling every activity, scope, token and subscription.</summary>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome of the command.</returns>
    public Task<SimulationCommandResult> CancelAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync(new SimulationInput(SimulationInputKind.Cancel), cancellationToken);

    /// <summary>Discards the timeline, returns to the initial state, and resets resettable host services.</summary>
    /// <param name="cancellationToken">Cancels waiting for running commands.</param>
    /// <returns>A task that completes when the session is reset.</returns>
    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        await EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (_timeline)
            {
                _timeline.Clear();
                _checkpoints.Clear();
                _checkpoints[0] = _initial;
            }

            _snapshot = _initial;
            _paused = false;
            foreach (var service in new object[] { Options.ActivityHandler, Options.DecisionProvider, Options.ExpressionEvaluator, Options.ProcessResolver, Options.TimerResolver }.Distinct())
            {
                (service as IResettableSimulationService)?.Reset();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Moves to a recorded transition by reconstructing it from the nearest checkpoint.</summary>
    /// <param name="transition">A transition number between <c>0</c> and <see cref="Head"/>.</param>
    /// <param name="cancellationToken">Cancels the reconstruction.</param>
    /// <returns>The snapshot at <paramref name="transition"/>.</returns>
    public async Task<SimulationSnapshot> SeekAsync(long transition, CancellationToken cancellationToken = default)
    {
        await EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _snapshot = await ReconstructAsync(transition, cancellationToken).ConfigureAwait(false);
            return _snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Reconstructs the snapshot at a recorded transition without moving the session.</summary>
    /// <param name="transition">A transition number between <c>0</c> and <see cref="Head"/>.</param>
    /// <param name="cancellationToken">Cancels the reconstruction.</param>
    /// <returns>The snapshot at <paramref name="transition"/>.</returns>
    public async Task<SimulationSnapshot> GetSnapshotAtAsync(long transition, CancellationToken cancellationToken = default)
    {
        await EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ReconstructAsync(transition, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Replays the timeline up to <see cref="Position"/> from the initial state without any host
    /// service and checks that it reproduces every recorded journal entry and the current snapshot.
    /// </summary>
    /// <param name="cancellationToken">Cancels the replay.</param>
    /// <returns>The replay verdict.</returns>
    public async Task<SimulationReplayResult> ReplayAsync(CancellationToken cancellationToken = default)
    {
        await EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var engine = RequireEngine();
            var snapshot = _initial;
            var recorded = Transitions;
            for (var index = 0; index < Position; index++)
            {
                var transition = recorded[index];
                try
                {
                    snapshot = await engine.ReplayAsync(snapshot, transition, cancellationToken).ConfigureAwait(false);
                }
                catch (SimulationReplayException)
                {
                    return new SimulationReplayResult(false, snapshot, index, transition.Number);
                }
            }

            var equivalent = SameJson(snapshot, _snapshot);
            return new SimulationReplayResult(equivalent, snapshot, Position, equivalent ? null : Position);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _paused = true;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _disposed = true;
            lock (_timeline)
            {
                _timeline.Clear();
                _checkpoints.Clear();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<SimulationCommandResult> ExecuteAsync(SimulationInput input, CancellationToken cancellationToken)
    {
        await EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_engine is null)
            {
                return Reject([.. Compilation.Diagnostics.Where(diagnostic => diagnostic.Severity == SimulationDiagnosticSeverity.Error)]);
            }

            if (_engine.Validate(_snapshot, input) is { } rejection)
            {
                return Reject([rejection]);
            }

            return await ApplyLiveAsync(input, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<SimulationCommandResult> StepCoreAsync(CancellationToken cancellationToken)
    {
        var engine = RequireEngine();
        SimulationTransition? recorded = null;
        lock (_timeline)
        {
            if (Position < _timeline.Count)
            {
                recorded = _timeline[(int)Position];
            }
        }

        if (recorded is not null)
        {
            _snapshot = await engine.ReplayAsync(_snapshot, recorded, cancellationToken).ConfigureAwait(false);
            Checkpoint();
            return new SimulationCommandResult(true, _snapshot, [recorded], []);
        }

        var input = new SimulationInput(SimulationInputKind.Step);
        if (engine.Validate(_snapshot, input) is { } rejection)
        {
            return Reject([rejection]);
        }

        return await ApplyLiveAsync(input, cancellationToken).ConfigureAwait(false);
    }

    private async Task<SimulationCommandResult> ApplyLiveAsync(SimulationInput input, CancellationToken cancellationToken)
    {
        var (after, transition) = await RequireEngine()
            .ApplyAsync(_snapshot, input, new LiveHostGateway(Options), cancellationToken)
            .ConfigureAwait(false);
        lock (_timeline)
        {
            var position = (int)Position;
            if (position < _timeline.Count)
            {
                _timeline.RemoveRange(position, _timeline.Count - position);
                foreach (var stale in _checkpoints.Keys.Where(key => key > position).ToList())
                {
                    _checkpoints.Remove(stale);
                }
            }
        }

        _snapshot = after;
        Append(transition);
        return new SimulationCommandResult(true, after, [transition], []);
    }

    private void Append(SimulationTransition transition)
    {
        lock (_timeline)
        {
            _timeline.Add(transition);
        }

        Checkpoint();
    }

    private void Checkpoint()
    {
        if (Options.CheckpointInterval > 0 && _snapshot.Transition % Options.CheckpointInterval == 0)
        {
            lock (_timeline)
            {
                _checkpoints[_snapshot.Transition] = _snapshot;
            }
        }
    }

    private async Task<SimulationSnapshot> ReconstructAsync(long transition, CancellationToken cancellationToken)
    {
        ImmutableArray<SimulationTransition> recorded;
        KeyValuePair<long, SimulationSnapshot> checkpoint;
        lock (_timeline)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(transition);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(transition, _timeline.Count);
            recorded = [.. _timeline];
            checkpoint = _checkpoints.Last(pair => pair.Key <= transition);
        }

        if (transition == _snapshot.Transition)
        {
            return _snapshot;
        }

        var engine = RequireEngine();
        var snapshot = checkpoint.Value;
        if (_snapshot.Transition < transition && _snapshot.Transition > checkpoint.Key)
        {
            snapshot = _snapshot;
        }

        while (snapshot.Transition < transition)
        {
            snapshot = await engine.ReplayAsync(snapshot, recorded[(int)snapshot.Transition], cancellationToken).ConfigureAwait(false);
        }

        return snapshot;
    }

    private SimulationStopReason? StopReason()
    {
        if (_snapshot.Status == SimulationStatus.NotStarted)
        {
            return SimulationStopReason.NotStarted;
        }

        lock (_timeline)
        {
            if (Position < _timeline.Count)
            {
                return null;
            }
        }

        if (_snapshot.IsFinished)
        {
            return SimulationStopReason.Finished;
        }

        if (_engine!.HasStepWork(_snapshot))
        {
            return null;
        }

        return _snapshot.Status == SimulationStatus.Stalled ? SimulationStopReason.Stalled : SimulationStopReason.Waiting;
    }

    private SimulationCommandResult Reject(ImmutableArray<SimulationDiagnostic> diagnostics) =>
        new(false, _snapshot, [], diagnostics);

    private SimulationEngine RequireEngine() =>
        _engine ?? throw new InvalidOperationException("The document does not contain a process that can be simulated.");

    private async Task EnterAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        if (_disposed)
        {
            _gate.Release();
            throw new ObjectDisposedException(nameof(SimulationSession));
        }
    }

    private static bool SameJson(SimulationSnapshot left, SimulationSnapshot right) =>
        string.Equals(
            JsonSerializer.Serialize(left, SimulationJsonContext.Default.SimulationSnapshot),
            JsonSerializer.Serialize(right, SimulationJsonContext.Default.SimulationSnapshot),
            StringComparison.Ordinal);

    private static bool SameJson(SimulationTransition left, SimulationTransition right) =>
        string.Equals(
            JsonSerializer.Serialize(left, SimulationJsonContext.Default.SimulationTransition),
            JsonSerializer.Serialize(right, SimulationJsonContext.Default.SimulationTransition),
            StringComparison.Ordinal);
}
