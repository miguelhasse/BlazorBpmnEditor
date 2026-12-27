using System.Collections.Immutable;
using System.Text.Json;

using Hasseware.Bpmn.Simulation.Hosting;

namespace Hasseware.Bpmn.Simulation.Journal;

/// <summary>
/// One answer a host service gave during a transition, recorded so replay can reproduce the
/// transition without calling the host.
/// </summary>
/// <param name="Kind">Which service answered.</param>
/// <param name="ElementId">The element the question was about.</param>
public sealed record SimulationHostResponse(SimulationHostResponseKind Kind, string ElementId)
{
    /// <summary>The activity outcome, for <see cref="SimulationHostResponseKind.ActivityOutcome"/>.</summary>
    public SimulationActivityOutcome? Outcome { get; init; }

    /// <summary>The chosen flows, for <see cref="SimulationHostResponseKind.Decision"/>; <see langword="null"/> when the provider deferred.</summary>
    public ImmutableArray<string>? FlowIds { get; init; }

    /// <summary>Whether the expression value was known, for <see cref="SimulationHostResponseKind.Expression"/>.</summary>
    public bool? IsKnown { get; init; }

    /// <summary>The expression value, when known.</summary>
    public JsonElement? Value { get; init; }

    /// <summary>The expression evaluated, or why its value was unknown.</summary>
    public string? Detail { get; init; }

    /// <summary>The resolved due time, for <see cref="SimulationHostResponseKind.Timer"/>; <see langword="null"/> when unresolved.</summary>
    public DateTimeOffset? DueAt { get; init; }

    /// <summary>The message of the exception a host service threw, when it threw.</summary>
    public string? Failure { get; init; }
}
