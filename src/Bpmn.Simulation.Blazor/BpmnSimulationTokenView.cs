using Hasseware.Bpmn.Simulation;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>One live token, as the inspector shows it.</summary>
/// <param name="Id">The engine's token id.</param>
/// <param name="ElementId">The flow node the token sits on.</param>
/// <param name="ElementName">That node's name, when it has one.</param>
/// <param name="State">What the token is doing.</param>
/// <param name="ScopeId">The execution scope the token belongs to.</param>
public sealed record BpmnSimulationTokenView(long Id, string ElementId, string? ElementName, SimulationTokenState State, long ScopeId);
