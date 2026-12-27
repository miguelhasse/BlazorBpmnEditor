using System.Collections.Immutable;
using System.Text.Json;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation;
using Hasseware.Bpmn.Simulation.Journal;
using Microsoft.JSInterop;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>
/// Drives one editor's simulation: owns its engine session, dispatches commands to it, plays it,
/// and keeps the editor's mode and execution overlay in step with it.
/// </summary>
/// <remarks>
/// <para>
/// One controller per editor, created by whoever shows the simulation controls and disposed with
/// them. There is no shared or static simulation state: two editors on one page simulate
/// independently, each with its own engine session and host services.
/// </para>
/// <para>
/// Every command is serialized. Commands that change the position interrupt playback first, and
/// every result is checked against the <see cref="BpmnSimulationViewState.Generation"/> it was
/// started under: anything computed for a session that has since been stopped, replaced because
/// the document changed, or disposed is dropped rather than drawn.
/// </para>
/// <para>
/// Execution semantics live entirely in the engine. The controller only forwards commands and
/// projects the engine's snapshot onto the canvas through the editor session, which owns the
/// canvas; it holds no JavaScript references of its own.
/// </para>
/// </remarks>
public sealed class BpmnSimulationController : IAsyncDisposable
{
    private readonly BpmnEditorSession _editor;
    private readonly BpmnSimulationOptions _options;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private SimulationSession? _session;
    private BpmnDocument? _document;
    private CancellationTokenSource? _activation;
    private CancellationTokenSource? _playback;
    private Task _playbackTask = Task.CompletedTask;
    private long _generation;
    private bool _transitioning;
    private bool _disposed;
    private ImmutableArray<SimulationDiagnostic> _commandDiagnostics = [];
    private SimulationReplayResult? _lastReplay;
    private BpmnSimulationPlayback _playbackState;
    private double _speed = 1;
    private long? _playbackLimit;

    /// <summary>Creates a controller for one editor.</summary>
    /// <param name="editor">The editor session to simulate in; its current document is what is simulated.</param>
    /// <param name="options">Simulation options; <see langword="null"/> uses <see cref="BpmnSimulationOptions.Default"/>.</param>
    /// <param name="timeProvider">The clock playback waits on; <see langword="null"/> uses the system clock.</param>
    public BpmnSimulationController(BpmnEditorSession editor, BpmnSimulationOptions? options = null, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(editor);
        _editor = editor;
        _options = options ?? BpmnSimulationOptions.Default;
        _time = timeProvider ?? TimeProvider.System;
        _editor.StateChanged += HandleEditorStateChanged;
    }

    /// <summary>The latest immutable simulation state.</summary>
    public BpmnSimulationViewState State { get; private set; } = BpmnSimulationViewState.Inactive;

    /// <summary>The options in force.</summary>
    public BpmnSimulationOptions Options => _options;

    /// <summary>The live engine session, for hosts that need more than the controller offers; null when inactive.</summary>
    public SimulationSession? Session => _session;

    /// <summary>The editor this controller simulates in.</summary>
    public BpmnEditorSession Editor => _editor;

    /// <summary>Raised after <see cref="State"/> changes. May be raised from a playback continuation.</summary>
    public event EventHandler? StateChanged;

    /// <summary>
    /// Enters Simulation mode: the editor becomes read-only and an engine session is created for
    /// the document as it is now.
    /// </summary>
    /// <param name="cancellationToken">Cancels entering.</param>
    /// <exception cref="InvalidOperationException">The editor has no document.</exception>
    public async Task EnterAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (_session is not null) return;

        var document = _editor.EditedDocument ?? throw new InvalidOperationException("There is no document open to simulate.");
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            if (_session is not null) return;
            _transitioning = true;
            try
            {
                CreateSession(document);
                await _editor.SetModeAsync(BpmnEditorMode.Simulation).ConfigureAwait(true);
            }
            finally
            {
                _transitioning = false;
            }

            await PublishAsync(_generation, latest: null).ConfigureAwait(true);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Leaves Simulation mode: playback stops, the engine session is disposed, the overlay is
    /// cleared and the editor returns to Modeling with its document untouched.
    /// </summary>
    public async Task ExitAsync()
    {
        if (_disposed) return;
        Invalidate();
        await StopPlaybackAsync().ConfigureAwait(true);
        await _gate.WaitAsync().ConfigureAwait(true);
        try
        {
            await ReleaseSessionAsync().ConfigureAwait(true);
            _transitioning = true;
            try
            {
                await _editor.ClearExecutionStateAsync().ConfigureAwait(true);
                await _editor.SetModeAsync(BpmnEditorMode.Modeling).ConfigureAwait(true);
            }
            finally
            {
                _transitioning = false;
            }

            SetState(BpmnSimulationViewState.Inactive with { Generation = _generation, Speed = _speed });
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Starts the instance at its start event.</summary>
    /// <param name="variables">Initial process variables.</param>
    /// <param name="startEventId">The start event to use when the process has several.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public Task StartAsync(
        IReadOnlyDictionary<string, JsonElement>? variables = null,
        string? startEventId = null,
        CancellationToken cancellationToken = default) =>
        DispatchAsync((session, token) => AsNullableAsync(session.StartAsync(startEventId, variables, token)), cancellationToken);

    /// <summary>Takes one step, starting the instance first if it has not started.</summary>
    /// <remarks>Positioned before the end of the recording, a step re-applies the next recorded transition.</remarks>
    /// <param name="cancellationToken">Cancels the step.</param>
    public Task StepAsync(CancellationToken cancellationToken = default) =>
        DispatchAsync(StepOrStartAsync, cancellationToken);

    /// <summary>Moves back one recorded transition.</summary>
    /// <param name="cancellationToken">Cancels the move.</param>
    public Task StepBackAsync(CancellationToken cancellationToken = default) =>
        SeekCoreAsync(position => Math.Max(0, position - 1), cancellationToken);

    /// <summary>Moves to a recorded transition, reconstructing it from the journal.</summary>
    /// <param name="transition">A number between 0 and <see cref="BpmnSimulationViewState.Head"/>.</param>
    /// <param name="cancellationToken">Cancels the move.</param>
    public Task SeekAsync(long transition, CancellationToken cancellationToken = default) =>
        SeekCoreAsync(_ => transition, cancellationToken);

    /// <summary>
    /// Plays: takes steps one after another at the playback speed until the instance waits,
    /// finishes, is paused, or <see cref="BpmnSimulationOptions.MaxPlaybackSteps"/> is reached.
    /// </summary>
    /// <remarks>Returns once playback has started; observe <see cref="State"/> for its progress.</remarks>
    public Task PlayAsync()
    {
        ThrowIfDisposed();
        if (_session is null) throw new InvalidOperationException("Simulation mode is not active.");
        if (_playback is not null) return Task.CompletedTask;

        var playback = CancellationTokenSource.CreateLinkedTokenSource(_activation!.Token);
        _playback = playback;
        _playbackState = BpmnSimulationPlayback.Playing;
        SetState(State with { Playback = _playbackState });
        _playbackTask = PlayLoopAsync(playback, _generation);
        return Task.CompletedTask;
    }

    /// <summary>Pauses playback after the step in progress, if any.</summary>
    public async Task PauseAsync()
    {
        if (_playback is null) return;
        await StopPlaybackAsync().ConfigureAwait(true);
        if (_session is not null) SetState(State with { Playback = _playbackState });
    }

    /// <summary>Stops: playback ends and the instance returns to its initial, unstarted state.</summary>
    /// <param name="cancellationToken">Cancels the reset.</param>
    public Task StopAsync(CancellationToken cancellationToken = default) =>
        DispatchAsync(async (session, token) =>
        {
            await session.ResetAsync(token).ConfigureAwait(true);
            _lastReplay = null;
            return null;
        }, cancellationToken, stopped: true);

    /// <summary>Restarts: resets the instance and starts it again.</summary>
    /// <param name="cancellationToken">Cancels the restart.</param>
    public Task RestartAsync(CancellationToken cancellationToken = default) =>
        DispatchAsync(async (session, token) =>
        {
            await session.ResetAsync(token).ConfigureAwait(true);
            _lastReplay = null;
            return await session.StartAsync(cancellationToken: token).ConfigureAwait(true);
        }, cancellationToken, stopped: true);

    /// <summary>
    /// Replays the recording: verifies that it reproduces deterministically, rewinds to the start
    /// and plays every recorded transition again.
    /// </summary>
    /// <param name="cancellationToken">Cancels the verification.</param>
    public async Task ReplayAsync(CancellationToken cancellationToken = default)
    {
        await DispatchAsync(async (session, token) =>
        {
            var head = session.Head;
            await session.SeekAsync(head, token).ConfigureAwait(true);
            _lastReplay = await session.ReplayAsync(token).ConfigureAwait(true);
            await session.SeekAsync(0, token).ConfigureAwait(true);
            return null;
        }, cancellationToken).ConfigureAwait(true);

        if (_session is not { } replaying || replaying.Head == 0) return;
        _playbackLimit = replaying.Head;
        await PlayAsync().ConfigureAwait(true);
    }

    /// <summary>Chooses the branches of a gateway waiting for a decision.</summary>
    /// <param name="tokenId">The waiting token, from <see cref="BpmnSimulationDecisionView.TokenId"/>.</param>
    /// <param name="flowIds">The chosen Sequence Flows.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public Task DecideAsync(long tokenId, IEnumerable<string> flowIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(flowIds);
        var chosen = flowIds.ToImmutableArray();
        return DispatchAsync((session, token) => AsNullableAsync(session.DecideAsync(tokenId, chosen, token)), cancellationToken);
    }

    /// <summary>Completes a waiting activity, such as a User Task.</summary>
    /// <param name="activityId">The activity instance, from <see cref="BpmnSimulationActivityView.Id"/>.</param>
    /// <param name="variables">Variables the completion writes.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public Task CompleteActivityAsync(long activityId, IReadOnlyDictionary<string, JsonElement>? variables = null, CancellationToken cancellationToken = default) =>
        DispatchAsync((session, token) => AsNullableAsync(session.CompleteActivityAsync(activityId, variables, token)), cancellationToken);

    /// <summary>Fails a waiting activity with a BPMN error code.</summary>
    /// <param name="activityId">The activity instance.</param>
    /// <param name="errorCode">The error code boundary events match on.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public Task FailActivityAsync(long activityId, string errorCode, CancellationToken cancellationToken = default) =>
        DispatchAsync((session, token) => AsNullableAsync(session.FailActivityAsync(activityId, errorCode, token)), cancellationToken);

    /// <summary>
    /// Delivers the event a subscription waits for: publishes its message, broadcasts its signal,
    /// or advances virtual time to its timer.
    /// </summary>
    /// <param name="subscriptionId">The subscription, from <see cref="BpmnSimulationEventView.SubscriptionId"/>.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public Task TriggerEventAsync(long subscriptionId, CancellationToken cancellationToken = default) =>
        DispatchAsync((session, token) =>
        {
            if (!session.Snapshot.Subscriptions.TryGetValue(subscriptionId, out var subscription))
            {
                return Task.FromResult<SimulationCommandResult?>(Rejected(session, $"No event subscription {subscriptionId} is open."));
            }

            var name = subscription.EventRef ?? subscription.EventName ?? string.Empty;
            return subscription.Trigger switch
            {
                SimulationTriggerKind.Message => AsNullableAsync(session.PublishMessageAsync(name, cancellationToken: token)),
                SimulationTriggerKind.Signal => AsNullableAsync(session.BroadcastSignalAsync(name, cancellationToken: token)),
                SimulationTriggerKind.Timer when subscription.DueAt is { } due => AsNullableAsync(session.AdvanceTimeAsync(due, token)),
                _ => Task.FromResult<SimulationCommandResult?>(Rejected(session, $"Event subscription {subscriptionId} cannot be triggered by hand.")),
            };
        }, cancellationToken);

    /// <summary>Advances the virtual clock, firing any timers that fall due.</summary>
    /// <param name="duration">How far to advance; <see langword="null"/> uses <see cref="BpmnSimulationOptions.TimeAdvanceStep"/>.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public Task AdvanceTimeAsync(TimeSpan? duration = null, CancellationToken cancellationToken = default)
    {
        var by = duration ?? _options.TimeAdvanceStep;
        return DispatchAsync((session, token) => AsNullableAsync(session.AdvanceTimeAsync(by, token)), cancellationToken);
    }

    /// <summary>Sets the playback speed. Presentation only: the engine takes the same transitions at any speed.</summary>
    /// <param name="speed">A positive multiplier of <see cref="BpmnSimulationOptions.StepInterval"/>.</param>
    public void SetSpeed(double speed)
    {
        if (!double.IsFinite(speed) || speed <= 0) throw new ArgumentOutOfRangeException(nameof(speed), speed, "The playback speed must be a positive number.");
        if (_speed.Equals(speed)) return;
        _speed = speed;
        SetState(State with { Speed = speed });
    }

    /// <summary>Selects an element on the canvas for inspection, which Simulation mode allows.</summary>
    /// <param name="elementId">The element to select.</param>
    public Task InspectAsync(string elementId)
    {
        ArgumentException.ThrowIfNullOrEmpty(elementId);
        return _editor.SetSelectionAsync([elementId]);
    }

    /// <summary>Stops playback, disposes the engine session and returns the editor to Modeling.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _editor.StateChanged -= HandleEditorStateChanged;
        Invalidate();
        await StopPlaybackAsync().ConfigureAwait(true);
        await _gate.WaitAsync().ConfigureAwait(true);
        try
        {
            var wasActive = _session is not null;
            await ReleaseSessionAsync().ConfigureAwait(true);
            if (wasActive) await RestoreEditorAsync().ConfigureAwait(true);
        }
        finally
        {
            _gate.Release();
        }

        StateChanged = null;
    }

    // --- dispatch -------------------------------------------------------------------

    private async Task DispatchAsync(
        Func<SimulationSession, CancellationToken, Task<SimulationCommandResult?>> command,
        CancellationToken cancellationToken,
        bool stopped = false)
    {
        ThrowIfDisposed();
        if (_session is null) throw new InvalidOperationException("Simulation mode is not active.");

        await StopPlaybackAsync().ConfigureAwait(true);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            if (_session is not { } session || _activation is null) return;
            var generation = _generation;
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _activation.Token);

            SimulationCommandResult? result;
            try
            {
                result = await command(session, linked.Token).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (generation != _generation)
            {
                return;
            }
            catch (ObjectDisposedException) when (generation != _generation)
            {
                return;
            }

            if (generation != _generation) return;
            if (stopped) _playbackState = BpmnSimulationPlayback.Stopped;
            _commandDiagnostics = result is { Accepted: false } ? result.Diagnostics : [];
            await PublishAsync(generation, LatestOf(session, result)).ConfigureAwait(true);
        }
        finally
        {
            _gate.Release();
        }
    }

    private Task SeekCoreAsync(Func<long, long> target, CancellationToken cancellationToken) =>
        DispatchAsync(async (session, token) =>
        {
            var position = Math.Clamp(target(session.Position), 0, session.Head);
            await session.SeekAsync(position, token).ConfigureAwait(true);
            return null;
        }, cancellationToken);

    private static async Task<SimulationCommandResult?> StepOrStartAsync(SimulationSession session, CancellationToken cancellationToken) =>
        session.Position == 0 && session.Head == 0 && session.Snapshot.Status == SimulationStatus.NotStarted
            ? await session.StartAsync(cancellationToken: cancellationToken).ConfigureAwait(true)
            : await session.StepAsync(cancellationToken).ConfigureAwait(true);

    private static async Task<SimulationCommandResult?> AsNullableAsync(Task<SimulationCommandResult> task) =>
        await task.ConfigureAwait(true);

    private static SimulationCommandResult Rejected(SimulationSession session, string message) =>
        new(false, session.Snapshot, [], [new SimulationDiagnostic("SIM-UI-001", SimulationDiagnosticSeverity.Error, message)]);

    /// <summary>The transition that produced the current position: the command's last one, or the recorded one before the position.</summary>
    private static SimulationTransition? LatestOf(SimulationSession session, SimulationCommandResult? result)
    {
        if (result is { Transitions.IsDefaultOrEmpty: false } && result.Transitions[^1].Number == session.Position)
        {
            return result.Transitions[^1];
        }

        var position = session.Position;
        if (position <= 0) return null;
        var transitions = session.Transitions;
        return position <= transitions.Length ? transitions[(int)position - 1] : null;
    }

    // --- playback -------------------------------------------------------------------

    private async Task PlayLoopAsync(CancellationTokenSource playback, long generation)
    {
        var cancellationToken = playback.Token;
        var steps = 0;
        try
        {
            // Yield first so PlayAsync returns before the first step is taken.
            await Task.Yield();
            while (!cancellationToken.IsCancellationRequested && steps < _options.MaxPlaybackSteps)
            {
                bool advanced;
                await _gate.WaitAsync(cancellationToken).ConfigureAwait(true);
                try
                {
                    if (_session is not { } session || generation != _generation) return;
                    if (_playbackLimit is { } limit && session.Position >= limit) break;
                    var result = await StepOrStartAsync(session, cancellationToken).ConfigureAwait(true);
                    if (generation != _generation) return;
                    advanced = result is { Accepted: true, Transitions.IsDefaultOrEmpty: false };
                    _commandDiagnostics = [];
                    if (advanced)
                    {
                        steps++;
                        await PublishAsync(generation, LatestOf(session, result)).ConfigureAwait(true);
                    }
                }
                finally
                {
                    _gate.Release();
                }

                if (!advanced) break;
                await Task.Delay(StepDelay(), _time, cancellationToken).ConfigureAwait(true);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (ObjectDisposedException) when (_disposed || generation != _generation)
        {
        }
        catch (Exception exception) when (exception is SimulationReplayException or InvalidOperationException)
        {
            _commandDiagnostics = [new SimulationDiagnostic("SIM-UI-002", SimulationDiagnosticSeverity.Error, exception.Message)];
        }
        finally
        {
            if (ReferenceEquals(_playback, playback))
            {
                _playback = null;
                _playbackLimit = null;
                // Interrupted by a command or by Pause: resumable. Ran out of work: nothing to resume.
                _playbackState = cancellationToken.IsCancellationRequested ? BpmnSimulationPlayback.Paused : BpmnSimulationPlayback.Stopped;
                if (!_disposed && _session is not null && generation == _generation) SetState(State with { Playback = _playbackState, CommandDiagnostics = _commandDiagnostics });
            }

            playback.Dispose();
        }
    }

    private async Task StopPlaybackAsync()
    {
        if (_playback is not { } playback) return;
        await playback.CancelAsync().ConfigureAwait(true);
        try
        {
            await _playbackTask.ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private TimeSpan StepDelay() => _options.StepInterval / _speed;

    private int TokenAnimationMilliseconds() => (int)Math.Round(Math.Max(0, StepDelay().TotalMilliseconds * 0.85));

    // --- lifecycle ------------------------------------------------------------------

    private void CreateSession(BpmnDocument document)
    {
        _activation = new CancellationTokenSource();
        _document = document;
        _session = SimulationSession.Create(document, _options.CreateSessionOptions(document));
        _commandDiagnostics = [];
        _lastReplay = null;
        _playbackState = BpmnSimulationPlayback.Stopped;
    }

    /// <summary>Makes every in-flight command and playback step stale; called before the session is replaced.</summary>
    private void Invalidate()
    {
        _generation++;
        _activation?.Cancel();
    }

    private async Task ReleaseSessionAsync()
    {
        var session = _session;
        _session = null;
        _document = null;
        _activation?.Dispose();
        _activation = null;
        _playbackState = BpmnSimulationPlayback.Stopped;
        if (session is not null) await session.DisposeAsync().ConfigureAwait(true);
    }

    /// <summary>Puts the editor back as it was, tolerating an editor or circuit that is already gone.</summary>
    private async Task RestoreEditorAsync()
    {
        _transitioning = true;
        try
        {
            await _editor.ClearExecutionStateAsync().ConfigureAwait(true);
            await _editor.SetModeAsync(BpmnEditorMode.Modeling).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or JSDisconnectedException or InvalidOperationException)
        {
        }
        finally
        {
            _transitioning = false;
        }
    }

    /// <summary>
    /// Follows the editor: leaving Simulation mode by any route ends the simulation, and a new
    /// document replaces the engine session so nothing drawn belongs to the old one.
    /// </summary>
    private void HandleEditorStateChanged(object? sender, EventArgs args)
    {
        if (_transitioning || _disposed || _session is null) return;

        if (_editor.Mode != BpmnEditorMode.Simulation)
        {
            _ = ObserveAsync(ExitAsync());
        }
        else if (!ReferenceEquals(_editor.EditedDocument, _document))
        {
            _ = ObserveAsync(ReloadAsync());
        }
    }

    private async Task ReloadAsync()
    {
        Invalidate();
        await StopPlaybackAsync().ConfigureAwait(true);
        await _gate.WaitAsync().ConfigureAwait(true);
        try
        {
            if (_disposed || _session is null) return;
            await ReleaseSessionAsync().ConfigureAwait(true);
            if (_editor.EditedDocument is not { } document)
            {
                await RestoreEditorAsync().ConfigureAwait(true);
                SetState(BpmnSimulationViewState.Inactive with { Generation = _generation, Speed = _speed });
                return;
            }

            CreateSession(document);
            await PublishAsync(_generation, latest: null).ConfigureAwait(true);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ObserveAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or OperationCanceledException or JSDisconnectedException or InvalidOperationException)
        {
            if (_disposed) return;
            _commandDiagnostics = [new SimulationDiagnostic("SIM-UI-002", SimulationDiagnosticSeverity.Error, exception.Message)];
            SetState(State with { CommandDiagnostics = _commandDiagnostics });
        }
    }

    // --- projection -----------------------------------------------------------------

    private async Task PublishAsync(long generation, SimulationTransition? latest)
    {
        if (_session is not { } session || generation != _generation) return;

        var snapshot = session.Snapshot;
        var journal = session.Journal;
        SetState(BuildState(session, snapshot, journal));

        var overlay = BpmnSimulationProjection.ToExecutionState(snapshot, journal, latest, TokenAnimationMilliseconds());
        if (overlay.IsEmpty) await _editor.ClearExecutionStateAsync().ConfigureAwait(true);
        else await _editor.SetExecutionStateAsync(overlay).ConfigureAwait(true);
    }

    private BpmnSimulationViewState BuildState(SimulationSession session, SimulationSnapshot snapshot, ImmutableArray<SimulationJournalEntry> journal)
    {
        var document = session.Document;
        return new BpmnSimulationViewState
        {
            IsActive = true,
            Generation = _generation,
            ProcessId = session.Compilation.ProcessId,
            Status = snapshot.Status,
            Playback = _playbackState,
            Speed = _speed,
            Position = session.Position,
            Head = session.Head,
            Clock = snapshot.Clock,
            Tokens = [.. snapshot.Tokens.Values.Select(token => new BpmnSimulationTokenView(token.Id, token.NodeId, NameOf(document, token.NodeId), token.State, token.ScopeId))],
            Activities = [.. snapshot.Activities.Values.Select(activity => new BpmnSimulationActivityView(
                activity.Id, activity.NodeId, NameOf(document, activity.NodeId), document.FindFlowNode(activity.NodeId)?.Type, activity.State, activity.ScopeId))],
            Decisions = [.. snapshot.Tokens.Values.Where(token => token.PendingDecision is not null).Select(token => Decision(document, token))],
            Events = [.. snapshot.Subscriptions.Values.Select(subscription => new BpmnSimulationEventView(
                subscription.Id, subscription.NodeId, NameOf(document, subscription.NodeId), subscription.Trigger, subscription.Kind,
                subscription.EventName ?? subscription.EventRef, subscription.DueAt, subscription.Interrupting))],
            Scopes = [.. snapshot.Scopes.Values],
            Variables = snapshot.Variables,
            Journal = journal,
            Timeline = [.. session.Transitions.Select(transition => new BpmnSimulationTimelineEntry(
                transition.Number,
                transition.Input.Kind,
                transition.Entries.FirstOrDefault(entry => entry.ElementId is not null)?.ElementId,
                transition.Status,
                transition.Entries.Length))],
            CompilationDiagnostics = session.Compilation.Diagnostics,
            Incidents = snapshot.Incidents,
            CommandDiagnostics = _commandDiagnostics,
            LastReplay = _lastReplay,
            Snapshot = snapshot,
        };
    }

    private static BpmnSimulationDecisionView Decision(BpmnDocument document, SimulationToken token)
    {
        var pending = token.PendingDecision!;
        var branches = pending.AlwaysTakenFlowIds.Select(id => Branch(document, id, alwaysTaken: true))
            .Concat(pending.CandidateFlowIds.Select(id => Branch(document, id, alwaysTaken: false)));
        return new BpmnSimulationDecisionView(token.Id, token.NodeId, NameOf(document, token.NodeId), pending.Kind, [.. branches]);
    }

    private static BpmnSimulationBranchView Branch(BpmnDocument document, string flowId, bool alwaysTaken)
    {
        var flow = document.Find(flowId) as BpmnSequenceFlow;
        var target = flow?.TargetRef ?? string.Empty;
        return new BpmnSimulationBranchView(flowId, flow?.Name, target, NameOf(document, target), alwaysTaken);
    }

    private static string? NameOf(BpmnDocument document, string elementId) =>
        string.IsNullOrEmpty(elementId) ? null : document.FindFlowNode(elementId)?.Name;

    private void SetState(BpmnSimulationViewState state)
    {
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
