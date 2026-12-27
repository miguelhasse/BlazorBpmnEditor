using System.Globalization;
using System.Text.Json;
using Hasseware.AspNetCore.Components.Bpmn.Simulation.Resources;
using Hasseware.Bpmn.Simulation;
using Hasseware.Bpmn.Simulation.Journal;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>
/// The logic-only base of a simulation panel: controls, timeline and inspector for one editor.
/// </summary>
/// <remarks>
/// <para>
/// A UI kit derives from this and supplies markup and styling only. Every command, every enabled
/// state and every piece of displayed text comes from here, so the Standard and Fluent panels
/// cannot drift apart in behaviour, and neither contains any simulation logic of its own.
/// </para>
/// <para>
/// Rendered inside an editor, the panel creates a <see cref="BpmnSimulationController"/> for that
/// editor's session and disposes it with itself. A host that wants the controls and the inspector
/// in different places creates one controller and passes it to both through
/// <see cref="Controller"/>; a supplied controller is never disposed by the panel.
/// </para>
/// </remarks>
public abstract class BpmnSimulationPanelBase : BpmnEditorComponentBase, IAsyncDisposable
{
    private readonly Dictionary<long, HashSet<string>> _inclusiveChoices = [];
    private readonly string _idPrefix = $"bpmn-sim-{Guid.NewGuid():N}"[..17];
    private BpmnSimulationController? _controller;
    private bool _ownsController;
    private bool _disposed;

    /// <summary>A controller shared with other components; when omitted the panel creates and owns one.</summary>
    [Parameter]
    public BpmnSimulationController? Controller { get; set; }

    /// <summary>Content shown while the editor is in Modeling mode, under the enter button (a property panel, say).</summary>
    [Parameter]
    public RenderFragment? ModelingContent { get; set; }

    /// <summary>Whether the panel offers its own Simulate button while in Modeling mode. Defaults to <see langword="true"/>.</summary>
    [Parameter]
    public bool ShowEnterButton { get; set; } = true;

    /// <summary>The localizer for the simulation strings shared by every kit.</summary>
    [Inject]
    protected IStringLocalizer<BpmnSimulationStrings> SimulationStrings { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    /// <summary>The controller this panel drives.</summary>
    public BpmnSimulationController Simulation => _controller ?? throw new InvalidOperationException("The simulation panel has not been initialized.");

    /// <summary>The current simulation state.</summary>
    protected BpmnSimulationViewState View => Simulation.State;

    /// <summary>Whether the editor is simulating.</summary>
    protected bool IsActive => View.IsActive;

    /// <summary>The last error a command raised, shown until the next command.</summary>
    protected string? Error { get; private set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (Controller is { } supplied)
        {
            if (ReferenceEquals(supplied, _controller)) return;
            var replaced = _ownsController ? _controller : null;
            Attach(supplied, owned: false);
            if (replaced is not null) _ = replaced.DisposeAsync().AsTask();
            return;
        }

        if (_controller is not null && _ownsController) return;
        Attach(new BpmnSimulationController(
            Session,
            Services.GetService<BpmnSimulationOptions>(),
            Services.GetService<TimeProvider>()), owned: true);
    }

    private void Attach(BpmnSimulationController controller, bool owned)
    {
        Detach();
        _controller = controller;
        _ownsController = owned;
        controller.StateChanged += HandleSimulationChanged;
    }

    // --- availability ---------------------------------------------------------------

    /// <summary>Whether the editor has a document to simulate.</summary>
    protected bool CanEnter => !IsActive && State.Document is not null;

    /// <summary>Whether the instance can be started.</summary>
    protected bool CanStart => IsActive && !View.IsStarted && !View.HasCompilationErrors;

    /// <summary>Whether Play is available.</summary>
    protected bool CanPlay => IsActive && !View.HasCompilationErrors && View.Playback != BpmnSimulationPlayback.Playing
        && (View.IsReviewing || !View.IsFinished);

    /// <summary>Whether playback is running.</summary>
    protected bool IsPlaying => View.Playback == BpmnSimulationPlayback.Playing;

    /// <summary>Whether a single step forward is available.</summary>
    protected bool CanStep => IsActive && !View.HasCompilationErrors && (View.IsReviewing || !View.IsFinished);

    /// <summary>Whether a step back is available.</summary>
    protected bool CanStepBack => IsActive && View.Position > 0;

    /// <summary>Whether Restart is available.</summary>
    protected bool CanRestart => IsActive && View.IsStarted && !View.HasCompilationErrors;

    /// <summary>Whether Stop is available.</summary>
    protected bool CanStop => IsActive && (View.IsStarted || View.Head > 0);

    /// <summary>Whether Replay is available.</summary>
    protected bool CanReplay => IsActive && View.Head > 0;

    /// <summary>Whether inspector actions that change the instance are available: only at the end of the recording.</summary>
    protected bool CanAct => IsActive && !View.IsFinished && !IsPlaying;

    // --- commands -------------------------------------------------------------------

    /// <summary>Enters Simulation mode.</summary>
    protected Task EnterAsync() => RunAsync(() => Simulation.EnterAsync());

    /// <summary>Returns to Modeling mode.</summary>
    protected Task ExitAsync() => RunAsync(Simulation.ExitAsync);

    /// <summary>Starts the instance.</summary>
    protected Task StartAsync() => RunAsync(() => Simulation.StartAsync());

    /// <summary>Plays or pauses.</summary>
    protected Task TogglePlayAsync() => RunAsync(IsPlaying ? Simulation.PauseAsync : Simulation.PlayAsync);

    /// <summary>Takes one step.</summary>
    protected Task StepAsync() => RunAsync(() => Simulation.StepAsync());

    /// <summary>Steps back one recorded transition.</summary>
    protected Task StepBackAsync() => RunAsync(() => Simulation.StepBackAsync());

    /// <summary>Restarts the instance.</summary>
    protected Task RestartAsync() => RunAsync(() => Simulation.RestartAsync());

    /// <summary>Stops and resets the instance.</summary>
    protected Task StopAsync() => RunAsync(() => Simulation.StopAsync());

    /// <summary>Verifies and replays the recording.</summary>
    protected Task ReplayAsync() => RunAsync(() => Simulation.ReplayAsync());

    /// <summary>Moves to a recorded transition.</summary>
    /// <param name="transition">The transition number.</param>
    protected Task SeekAsync(long transition) => RunAsync(() => Simulation.SeekAsync(transition));

    /// <summary>Moves to the transition a range input reports.</summary>
    /// <param name="args">The change event.</param>
    protected Task SeekFromInputAsync(ChangeEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return long.TryParse(Convert.ToString(args.Value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var transition)
            ? SeekAsync(transition)
            : Task.CompletedTask;
    }

    /// <summary>Sets the playback speed from a select's value.</summary>
    /// <param name="args">The change event.</param>
    protected void SetSpeed(ChangeEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        SetSpeedValue(Convert.ToString(args.Value, CultureInfo.InvariantCulture));
    }

    /// <summary>Sets the playback speed from an invariant option value, as <see cref="SpeedValue"/> writes it.</summary>
    /// <param name="value">The option value.</param>
    protected void SetSpeedValue(string? value)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var speed))
        {
            SetSpeed(speed);
        }
    }

    /// <summary>Sets the playback speed.</summary>
    /// <param name="speed">The multiplier.</param>
    protected void SetSpeed(double speed)
    {
        Error = null;
        try
        {
            Simulation.SetSpeed(speed);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            Error = exception.Message;
        }
    }

    /// <summary>Takes one branch of an Exclusive Gateway, or applies an Inclusive Gateway's selection.</summary>
    /// <param name="decision">The pending decision.</param>
    /// <param name="flowId">The branch chosen; ignored for an Inclusive Gateway, which applies its selection.</param>
    protected Task DecideAsync(BpmnSimulationDecisionView decision, string? flowId = null)
    {
        ArgumentNullException.ThrowIfNull(decision);
        IEnumerable<string> flows = decision.Kind == SimulationDecisionKind.Exclusive
            ? flowId is null ? [] : [flowId]
            : _inclusiveChoices.TryGetValue(decision.TokenId, out var chosen) ? [.. chosen] : [];
        _inclusiveChoices.Remove(decision.TokenId);
        return RunAsync(() => Simulation.DecideAsync(decision.TokenId, flows));
    }

    /// <summary>Whether an Inclusive Gateway branch is currently selected.</summary>
    /// <param name="decision">The pending decision.</param>
    /// <param name="flowId">The branch.</param>
    protected bool IsChosen(BpmnSimulationDecisionView decision, string flowId) =>
        decision is not null && _inclusiveChoices.TryGetValue(decision.TokenId, out var chosen) && chosen.Contains(flowId);

    /// <summary>Selects or clears one branch of an Inclusive Gateway decision.</summary>
    /// <param name="decision">The pending decision.</param>
    /// <param name="flowId">The branch.</param>
    protected void ToggleBranch(BpmnSimulationDecisionView decision, string flowId)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (!_inclusiveChoices.TryGetValue(decision.TokenId, out var chosen)) _inclusiveChoices[decision.TokenId] = chosen = new(StringComparer.Ordinal);
        if (!chosen.Remove(flowId)) chosen.Add(flowId);
    }

    /// <summary>Completes a waiting task.</summary>
    /// <param name="activity">The task.</param>
    protected Task CompleteAsync(BpmnSimulationActivityView activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return RunAsync(() => Simulation.CompleteActivityAsync(activity.Id));
    }

    /// <summary>Delivers a waiting event.</summary>
    /// <param name="waiting">The event.</param>
    protected Task TriggerAsync(BpmnSimulationEventView waiting)
    {
        ArgumentNullException.ThrowIfNull(waiting);
        return RunAsync(() => Simulation.TriggerEventAsync(waiting.SubscriptionId));
    }

    /// <summary>Advances virtual time by the configured step.</summary>
    protected Task AdvanceTimeAsync() => RunAsync(() => Simulation.AdvanceTimeAsync());

    /// <summary>Selects an element on the canvas.</summary>
    /// <param name="elementId">The element.</param>
    protected Task InspectAsync(string elementId) => RunAsync(() => Simulation.InspectAsync(elementId));

    /// <summary>
    /// Moves through the timeline with the keyboard: arrows step one transition, Home and End jump
    /// to the start and the end of the recording.
    /// </summary>
    /// <param name="args">The key event.</param>
    protected Task HandleTimelineKeyDownAsync(KeyboardEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        long? target = args.Key switch
        {
            "ArrowUp" or "ArrowLeft" => View.Position - 1,
            "ArrowDown" or "ArrowRight" => View.Position + 1,
            "Home" => 0,
            "End" => View.Head,
            "PageUp" => View.Position - 10,
            "PageDown" => View.Position + 10,
            _ => null,
        };
        return target is { } position && IsActive
            ? SeekAsync(Math.Clamp(position, 0, View.Head))
            : Task.CompletedTask;
    }

    // --- text -----------------------------------------------------------------------

    /// <summary>A simulation string.</summary>
    /// <param name="key">The resource key.</param>
    /// <returns>The localized text.</returns>
    protected string S(string key) => SimulationStrings[key];

    /// <summary>A formatted simulation string.</summary>
    /// <param name="key">The resource key.</param>
    /// <param name="arguments">The format arguments.</param>
    /// <returns>The localized text.</returns>
    protected string S(string key, params object[] arguments) => SimulationStrings[key, arguments];

    /// <summary>The instance status in words.</summary>
    protected string StatusText => S($"Status.{View.Status}");

    /// <summary>The sentence announced politely whenever the simulation moves.</summary>
    protected string Announcement => IsActive
        ? S(IsPlaying ? "StatusLine.Playing" : "StatusLine", StatusText, View.Position, View.Head)
        : string.Empty;

    /// <summary>"Step 3 of 7".</summary>
    protected string PositionText => S("Position", View.Position, View.Head);

    /// <summary>The virtual clock, formatted for the current culture.</summary>
    protected string ClockText => View.Clock.ToString("g", CultureInfo.CurrentCulture);

    /// <summary>A speed as the speed menu shows it.</summary>
    /// <param name="speed">The multiplier.</param>
    /// <returns>For example "2×".</returns>
    protected string SpeedText(double speed) => S("SpeedValue", speed.ToString("0.##", CultureInfo.CurrentCulture));

    /// <summary>A speed as the speed menu's option value.</summary>
    /// <param name="speed">The multiplier.</param>
    /// <returns>An invariant number.</returns>
    protected static string SpeedValue(double speed) => speed.ToString(CultureInfo.InvariantCulture);

    /// <summary>The name of an element, or its id when it has none.</summary>
    /// <param name="name">The element name.</param>
    /// <param name="id">The element id.</param>
    /// <returns>Something a reader can recognise.</returns>
    protected static string Label(string? name, string id) => string.IsNullOrWhiteSpace(name) ? id : name;

    /// <summary>A branch as a decision button shows it.</summary>
    /// <param name="branch">The branch.</param>
    /// <returns>For example "Approved → Ship order".</returns>
    protected string BranchText(BpmnSimulationBranchView branch)
    {
        ArgumentNullException.ThrowIfNull(branch);
        return S("Branch.To", Label(branch.FlowName, branch.FlowId), Label(branch.TargetName, branch.TargetId));
    }

    /// <summary>How a token is described in the token list.</summary>
    /// <param name="token">The token.</param>
    /// <returns>For example "Token 3 at Review order, waiting for an event".</returns>
    protected string TokenText(BpmnSimulationTokenView token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return S("Token.Label", token.Id, Label(token.ElementName, token.ElementId), S($"TokenState.{token.State}"));
    }

    /// <summary>How an activity is described in the activity list.</summary>
    /// <param name="activity">The activity.</param>
    /// <returns>For example "Review order (waiting)".</returns>
    protected string ActivityText(BpmnSimulationActivityView activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return S("Activity.Label", Label(activity.ElementName, activity.ElementId), S($"ActivityState.{activity.State}"));
    }

    /// <summary>How a waiting event is described.</summary>
    /// <param name="waiting">The event.</param>
    /// <returns>For example "Payment received (Message: payment)".</returns>
    protected string EventText(BpmnSimulationEventView waiting)
    {
        ArgumentNullException.ThrowIfNull(waiting);
        var trigger = S($"Trigger.{waiting.Trigger}");
        var detail = waiting.DueAt is { } due
            ? S("Event.Due", trigger, due.ToString("g", CultureInfo.CurrentCulture))
            : waiting.EventName is { Length: > 0 } name ? S("Event.Named", trigger, name) : trigger;
        return S("Event.Label", Label(waiting.ElementName, waiting.ElementId), detail);
    }

    /// <summary>How a scope is described in the scope list.</summary>
    /// <param name="scope">The scope.</param>
    /// <returns>For example "Scope 2: SubProcess_1 (SubProcess), inside 1".</returns>
    protected string ScopeText(SimulationScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return scope.ParentId is { } parent
            ? S("Scope.Nested", scope.Id, scope.ContainerId, scope.Kind, parent)
            : S("Scope.Root", scope.Id, scope.ContainerId, scope.Kind);
    }

    /// <summary>How a timeline row is described.</summary>
    /// <param name="entry">The recorded transition.</param>
    /// <returns>For example "4. Complete task: Review order".</returns>
    protected string TimelineText(BpmnSimulationTimelineEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var input = S($"Input.{entry.Input}");
        if (entry.ElementId is not { } elementId) return S("Timeline.Entry", entry.Number, input);
        var name = State.Document?.FindFlowNode(elementId)?.Name;
        return S("Timeline.EntryAt", entry.Number, input, Label(name, elementId));
    }

    /// <summary>How a journal entry is described.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The entry kind, element and detail.</returns>
    protected static string JournalText(SimulationJournalEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var parts = new List<string>(4) { entry.Kind.ToString() };
        if (entry.ElementId is { } elementId) parts.Add(elementId);
        if (entry.FlowIds is { IsDefaultOrEmpty: false } flows) parts.Add(string.Join(", ", flows));
        if (entry.Detail is { Length: > 0 } detail) parts.Add(detail);
        return string.Join(" · ", parts);
    }

    /// <summary>A variable value as compact JSON.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Its JSON text.</returns>
    protected static string ValueText(JsonElement value) => value.GetRawText();

    /// <summary>The replay verdict in words, when a replay was verified.</summary>
    protected string? ReplayText => View.LastReplay switch
    {
        null => null,
        { IsEquivalent: true } => S("Replay.Equivalent"),
        { } diverged => S("Replay.Diverged", diverged.FirstDivergence ?? diverged.TransitionsReplayed),
    };

    /// <summary>Every finding worth showing: compilation, incidents and the last refusal.</summary>
    protected IEnumerable<SimulationDiagnostic> Diagnostics =>
        View.CompilationDiagnostics.Concat(View.Incidents).Concat(View.CommandDiagnostics);

    /// <summary>The DOM id of a timeline row, for <c>aria-activedescendant</c>.</summary>
    /// <param name="transition">The transition number.</param>
    /// <returns>A unique id within this panel.</returns>
    protected string TimelineRowId(long transition) => $"{_idPrefix}-t{transition.ToString(CultureInfo.InvariantCulture)}";

    // --- lifecycle ------------------------------------------------------------------

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        var owned = _ownsController ? _controller : null;
        Detach();
        if (owned is not null) await owned.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    private async Task RunAsync(Func<Task> command)
    {
        Error = null;
        try
        {
            await command().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            Error = exception.Message;
        }

        if (!_disposed) StateHasChanged();
    }

    private void HandleSimulationChanged(object? sender, EventArgs args)
    {
        if (!_disposed) _ = InvokeAsync(StateHasChanged);
    }

    private void Detach()
    {
        if (_controller is not null) _controller.StateChanged -= HandleSimulationChanged;
        _controller = null;
        _ownsController = false;
    }
}
