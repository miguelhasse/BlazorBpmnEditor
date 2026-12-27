using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>Classification helpers over <see cref="BpmnFlowNodeType"/>.</summary>
internal static class BpmnNodeTypes
{
    public static bool IsActivity(BpmnFlowNodeType type) => type is BpmnFlowNodeType.Task or BpmnFlowNodeType.UserTask
        or BpmnFlowNodeType.ServiceTask or BpmnFlowNodeType.ScriptTask or BpmnFlowNodeType.ManualTask
        or BpmnFlowNodeType.BusinessRuleTask or BpmnFlowNodeType.SendTask or BpmnFlowNodeType.ReceiveTask
        or BpmnFlowNodeType.SubProcess or BpmnFlowNodeType.EventSubProcess or BpmnFlowNodeType.Transaction
        or BpmnFlowNodeType.AdHocSubProcess or BpmnFlowNodeType.CallActivity;

    public static bool IsContainer(BpmnFlowNodeType type) => type is BpmnFlowNodeType.SubProcess
        or BpmnFlowNodeType.EventSubProcess or BpmnFlowNodeType.Transaction or BpmnFlowNodeType.AdHocSubProcess;
}
