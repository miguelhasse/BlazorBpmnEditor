using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Scenarios;

/// <summary>
/// An external stimulus applied, in scenario order, each time the instance can make no further progress on its own.
/// </summary>
/// <param name="Kind">The kind of stimulus.</param>
public sealed record SimulationScenarioEvent(SimulationScenarioEventKind Kind)
{
    /// <summary>Gets the message or signal name, or the activity element id for <see cref="SimulationScenarioEventKind.CompleteActivity"/>.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the payload or variables of the stimulus.</summary>
    public ImmutableSortedDictionary<string, JsonElement>? Variables { get; init; }

    /// <summary>Gets how far an <see cref="SimulationScenarioEventKind.AdvanceTime"/> event moves virtual time.</summary>
    public TimeSpan? Duration { get; init; }

    /// <summary>Gets the absolute virtual time an <see cref="SimulationScenarioEventKind.AdvanceTime"/> event moves to.</summary>
    public DateTimeOffset? Until { get; init; }
}
