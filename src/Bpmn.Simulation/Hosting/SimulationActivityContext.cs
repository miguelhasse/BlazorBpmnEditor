using System.Collections.Immutable;
using System.Text.Json;

using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>What an activity handler is told about the activity instance it decides for.</summary>
/// <param name="Document">The document that declares the activity. Never modify it.</param>
/// <param name="Element">The activity's flow node.</param>
/// <param name="ActivityId">The activity instance.</param>
/// <param name="ScopeId">The scope it executes in.</param>
/// <param name="Variables">The variables visible to it.</param>
/// <param name="Clock">The virtual clock.</param>
public sealed record SimulationActivityContext(
    BpmnDocument Document,
    BpmnFlowNode Element,
    long ActivityId,
    long ScopeId,
    ImmutableSortedDictionary<string, JsonElement> Variables,
    DateTimeOffset Clock)
{
    /// <summary>The zero-based loop or multi-instance iteration, when the activity runs as one.</summary>
    public int? IterationIndex { get; init; }
}
