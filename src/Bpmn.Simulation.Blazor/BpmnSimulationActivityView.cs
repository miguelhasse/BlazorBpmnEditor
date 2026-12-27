using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>One running or waiting activity instance.</summary>
/// <param name="Id">The engine's activity instance id, which completion commands address.</param>
/// <param name="ElementId">The activity's flow node.</param>
/// <param name="ElementName">That node's name, when it has one.</param>
/// <param name="ElementType">The kind of activity.</param>
/// <param name="State">Whether it is running or waiting for the host.</param>
/// <param name="ScopeId">The execution scope it runs in.</param>
public sealed record BpmnSimulationActivityView(
    long Id,
    string ElementId,
    string? ElementName,
    BpmnFlowNodeType? ElementType,
    SimulationActivityState State,
    long ScopeId)
{
    /// <summary>Whether the activity waits for someone to complete it, such as a User or Manual Task.</summary>
    public bool IsWaiting => State == SimulationActivityState.Waiting;
}
