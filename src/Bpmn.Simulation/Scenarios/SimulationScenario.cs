using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Scenarios;

/// <summary>
/// A versioned, serializable script that drives a simulation headlessly: initial variables,
/// gateway decisions, activity outcomes, and timed external events.
/// </summary>
/// <remarks>Serialize with <see cref="SimulationScenarioSerializer"/>; run with <see cref="SimulationScenarioRunner"/>.</remarks>
public sealed record SimulationScenario
{
    /// <summary>The scenario format version this library reads and writes.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Gets the scenario format version.</summary>
    public int Version { get; init; } = CurrentVersion;

    /// <summary>Gets a display name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the process to simulate; <see langword="null"/> selects the only executable process.</summary>
    public string? ProcessId { get; init; }

    /// <summary>Gets the start event; <see langword="null"/> uses the single none start event.</summary>
    public string? StartEventId { get; init; }

    /// <summary>Gets the initial virtual time; <see langword="null"/> keeps the options' start time.</summary>
    public DateTimeOffset? StartTime { get; init; }

    /// <summary>Gets the initial process variables.</summary>
    public ImmutableSortedDictionary<string, JsonElement>? Variables { get; init; }

    /// <summary>Gets scripted decisions, consumed in order per element.</summary>
    public ImmutableArray<SimulationScenarioDecision> Decisions { get; init => field = value.IsDefault ? [] : value; } = [];

    /// <summary>Gets scripted activity outcomes, consumed in order per element.</summary>
    public ImmutableArray<SimulationScenarioActivityOutcome> ActivityOutcomes { get; init => field = value.IsDefault ? [] : value; } = [];

    /// <summary>Gets the external events, applied in order whenever the instance waits.</summary>
    public ImmutableArray<SimulationScenarioEvent> Events { get; init => field = value.IsDefault ? [] : value; } = [];

    /// <summary>Gets the maximum number of transitions; <see langword="null"/> relies on <see cref="SimulationLimits.MaxTransitions"/>.</summary>
    public int? MaxSteps { get; init; }

    /// <summary>Gets the status the instance must end in for the run to succeed; <see langword="null"/> expects <see cref="SimulationStatus.Completed"/>.</summary>
    public SimulationStatus? ExpectedStatus { get; init; }
}
