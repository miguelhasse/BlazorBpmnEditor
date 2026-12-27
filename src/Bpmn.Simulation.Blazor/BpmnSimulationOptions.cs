using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>
/// How the editor integration creates and plays simulations.
/// </summary>
/// <remarks>
/// Registered once per application with
/// <see cref="BpmnSimulationServiceCollectionExtensions.AddBpmnSimulation"/>, but every editor gets
/// its own controller and its own engine session: nothing in here is shared mutable state.
/// </remarks>
public sealed record BpmnSimulationOptions
{
    /// <summary>The defaults: deterministic built-in mocks, one step every 700 ms at 1x.</summary>
    public static BpmnSimulationOptions Default { get; } = new();

    /// <summary>
    /// Creates the engine options for one simulation of one document.
    /// </summary>
    /// <remarks>
    /// Called every time a session is created, so host services with per-run state (a scripted
    /// decision provider, a mock handler) are never shared between editors or between runs. The
    /// default returns fresh <see cref="SimulationOptions"/>, which never execute scripts, call
    /// services or perform side effects.
    /// </remarks>
    public Func<BpmnDocument, SimulationOptions> CreateSessionOptions { get; init; } = static _ => new SimulationOptions();

    /// <summary>
    /// The pause between automatic steps at 1x speed.
    /// </summary>
    /// <remarks>Presentation timing only: it never changes which transitions the engine takes.</remarks>
    public TimeSpan StepInterval { get; init; } = TimeSpan.FromMilliseconds(700);

    /// <summary>The playback speeds offered, as multipliers of <see cref="StepInterval"/>.</summary>
    public ImmutableArray<double> Speeds { get; init; } = [0.25, 0.5, 1, 2, 4];

    /// <summary>The duration offered by the advance-time control.</summary>
    public TimeSpan TimeAdvanceStep { get; init; } = TimeSpan.FromHours(1);

    /// <summary>The most automatic steps one Play takes before pausing, so a livelocked loop cannot run forever.</summary>
    public int MaxPlaybackSteps { get; init; } = 10_000;
}
