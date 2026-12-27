using System.Collections.Immutable;
using Hasseware.Bpmn.Simulation;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>A gateway waiting for someone to choose its outgoing branches.</summary>
/// <param name="TokenId">The token waiting at the gateway, which the decision command addresses.</param>
/// <param name="GatewayId">The gateway.</param>
/// <param name="GatewayName">Its name, when it has one.</param>
/// <param name="Kind">Whether exactly one branch (Exclusive) or one or more (Inclusive) may be chosen.</param>
/// <param name="Branches">The branches on offer, in document order.</param>
public sealed record BpmnSimulationDecisionView(
    long TokenId,
    string GatewayId,
    string? GatewayName,
    SimulationDecisionKind Kind,
    ImmutableArray<BpmnSimulationBranchView> Branches);
