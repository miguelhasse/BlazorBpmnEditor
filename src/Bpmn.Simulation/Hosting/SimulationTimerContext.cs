using System.Collections.Immutable;
using System.Text.Json;

using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>A timer the engine needs a virtual due time for.</summary>
/// <param name="ElementId">The timer event.</param>
/// <param name="Definition">The timer event definition.</param>
/// <param name="Now">The virtual clock.</param>
/// <param name="Variables">The variables visible to the timer event.</param>
public sealed record SimulationTimerContext(
    string ElementId,
    BpmnEventDefinition Definition,
    DateTimeOffset Now,
    ImmutableSortedDictionary<string, JsonElement> Variables);
