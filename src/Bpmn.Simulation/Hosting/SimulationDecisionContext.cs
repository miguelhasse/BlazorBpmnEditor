using System.Collections.Immutable;
using System.Text.Json;

using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>What a decision provider is told about a pending gateway or conditional-flow decision.</summary>
/// <param name="Document">The document that declares the element. Never modify it.</param>
/// <param name="Element">The gateway or activity whose outgoing flows are being chosen.</param>
/// <param name="Kind">Whether exactly one or at least one flow must be chosen.</param>
/// <param name="TokenId">The token that will leave along the chosen flows.</param>
/// <param name="Candidates">The flows that may be chosen, in document order.</param>
/// <param name="Variables">The variables visible to the element.</param>
public sealed record SimulationDecisionContext(
    BpmnDocument Document,
    BpmnFlowNode Element,
    SimulationDecisionKind Kind,
    long TokenId,
    ImmutableArray<SimulationDecisionCandidate> Candidates,
    ImmutableSortedDictionary<string, JsonElement> Variables);
