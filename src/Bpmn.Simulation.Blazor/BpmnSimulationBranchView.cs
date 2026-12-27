namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>One outgoing branch a pending gateway decision can take.</summary>
/// <param name="FlowId">The Sequence Flow.</param>
/// <param name="FlowName">Its name, when it has one.</param>
/// <param name="TargetId">The node it leads to.</param>
/// <param name="TargetName">That node's name, when it has one.</param>
/// <param name="IsAlwaysTaken">Whether the engine takes it regardless of the choice, as an Inclusive Gateway's true conditions are.</param>
public sealed record BpmnSimulationBranchView(string FlowId, string? FlowName, string TargetId, string? TargetName, bool IsAlwaysTaken);
