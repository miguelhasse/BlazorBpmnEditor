using System.Collections.Immutable;
using System.Text.Json;
using Hasseware.Bpmn.Simulation;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>
/// An immutable picture of one editor's simulation, replaced after every change.
/// </summary>
/// <remarks>
/// Everything a control or an inspector shows is here, already resolved to names and sorted, so
/// UI kits only render it. None of it is computed by the kits and none of it is BPMN semantics: the
/// engine's snapshot and journal are projected, never re-derived.
/// </remarks>
public sealed record BpmnSimulationViewState
{
    /// <summary>The state of an editor that is not simulating.</summary>
    public static BpmnSimulationViewState Inactive { get; } = new();

    /// <summary>Whether the editor is in Simulation mode with a live engine session.</summary>
    public bool IsActive { get; init; }

    /// <summary>
    /// Increases every time the simulated document or engine session is replaced, so an update
    /// computed for an earlier one can be recognised and dropped.
    /// </summary>
    public long Generation { get; init; }

    /// <summary>The process being simulated, when one could be compiled.</summary>
    public string? ProcessId { get; init; }

    /// <summary>The instance status.</summary>
    public SimulationStatus Status { get; init; } = SimulationStatus.NotStarted;

    /// <summary>Whether steps are being taken automatically.</summary>
    public BpmnSimulationPlayback Playback { get; init; }

    /// <summary>The playback speed multiplier; presentation only.</summary>
    public double Speed { get; init; } = 1;

    /// <summary>The transition the simulation is positioned at; 0 is the initial state.</summary>
    public long Position { get; init; }

    /// <summary>How many transitions are recorded; greater than <see cref="Position"/> after seeking back.</summary>
    public long Head { get; init; }

    /// <summary>The virtual clock.</summary>
    public DateTimeOffset Clock { get; init; }

    /// <summary>Live tokens, by id.</summary>
    public ImmutableArray<BpmnSimulationTokenView> Tokens { get; init; } = [];

    /// <summary>Running and waiting activity instances, by id.</summary>
    public ImmutableArray<BpmnSimulationActivityView> Activities { get; init; } = [];

    /// <summary>Gateways waiting for a branch to be chosen.</summary>
    public ImmutableArray<BpmnSimulationDecisionView> Decisions { get; init; } = [];

    /// <summary>Events the instance is waiting for.</summary>
    public ImmutableArray<BpmnSimulationEventView> Events { get; init; } = [];

    /// <summary>Live execution scopes, by id.</summary>
    public ImmutableArray<SimulationScope> Scopes { get; init; } = [];

    /// <summary>Process-level variables.</summary>
    public ImmutableSortedDictionary<string, JsonElement> Variables { get; init; } = ImmutableSortedDictionary.Create<string, JsonElement>(StringComparer.Ordinal);

    /// <summary>The journal up to <see cref="Position"/>.</summary>
    public ImmutableArray<SimulationJournalEntry> Journal { get; init; } = [];

    /// <summary>Every recorded transition, including those after <see cref="Position"/>.</summary>
    public ImmutableArray<BpmnSimulationTimelineEntry> Timeline { get; init; } = [];

    /// <summary>Compilation findings: structural problems and unsupported constructs.</summary>
    public ImmutableArray<SimulationDiagnostic> CompilationDiagnostics { get; init; } = [];

    /// <summary>Incidents raised by the instance itself.</summary>
    public ImmutableArray<SimulationDiagnostic> Incidents { get; init; } = [];

    /// <summary>Why the last command was refused, when it was.</summary>
    public ImmutableArray<SimulationDiagnostic> CommandDiagnostics { get; init; } = [];

    /// <summary>The verdict of the last replay verification, when one was run.</summary>
    public SimulationReplayResult? LastReplay { get; init; }

    /// <summary>The engine snapshot this view was projected from, for hosts that need more than the view.</summary>
    public SimulationSnapshot? Snapshot { get; init; }

    /// <summary>Activities waiting to be completed by someone, such as User Tasks.</summary>
    public IEnumerable<BpmnSimulationActivityView> WaitingTasks => Activities.Where(activity => activity.IsWaiting);

    /// <summary>Whether the instance has been started.</summary>
    public bool IsStarted => Status != SimulationStatus.NotStarted;

    /// <summary>Whether the instance has reached an end it cannot leave.</summary>
    public bool IsFinished => Status is SimulationStatus.Completed or SimulationStatus.Terminated
        or SimulationStatus.Faulted or SimulationStatus.Cancelled;

    /// <summary>Whether the document cannot be simulated at all.</summary>
    public bool HasCompilationErrors => CompilationDiagnostics.Any(diagnostic => diagnostic.Severity == SimulationDiagnosticSeverity.Error);

    /// <summary>Whether the simulation is positioned before the end of its recording.</summary>
    public bool IsReviewing => Position < Head;
}
