using System.Collections.Immutable;

namespace Hasseware.Bpmn.Simulation.Scenarios;

/// <summary>A scripted choice for the next decision at a gateway or conditional-flow source.</summary>
/// <param name="ElementId">The deciding element.</param>
/// <param name="FlowIds">The chosen outgoing Sequence Flows.</param>
public sealed record SimulationScenarioDecision(string ElementId, ImmutableArray<string> FlowIds)
{
    /// <summary>Gets the chosen outgoing Sequence Flows.</summary>
    public ImmutableArray<string> FlowIds { get; init; } = FlowIds.IsDefault ? [] : FlowIds;
}
