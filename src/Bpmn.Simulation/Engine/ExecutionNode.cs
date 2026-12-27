using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>A compiled flow node with its connections resolved.</summary>
internal sealed class ExecutionNode(BpmnFlowNode element, ExecutionNodeKind kind, int order)
{
    public BpmnFlowNode Element { get; } = element;

    public string Id => Element.Id;

    public ExecutionNodeKind Kind { get; set; } = kind;

    public string ContainerId => Element.ContainerId;

    /// <summary>Document order, used wherever the engine must break a tie.</summary>
    public int Order { get; } = order;

    public List<ExecutionFlow> Outgoing { get; } = [];

    public List<ExecutionFlow> Incoming { get; } = [];

    /// <summary>Boundary Events attached to this activity, in document order.</summary>
    public List<ExecutionNode> Boundaries { get; } = [];

    public ExecutionNode? AttachedTo { get; set; }

    /// <summary>The single trigger the engine executes, for events.</summary>
    public BpmnEventDefinition? Trigger { get; set; }

    /// <summary>Why the node cannot be executed, when it cannot.</summary>
    public SimulationDiagnostic? Unsupported { get; set; }

    /// <summary>The Link catch event a Link throw event jumps to.</summary>
    public ExecutionNode? LinkTarget { get; set; }

    /// <summary>
    /// For an inclusive join: the nodes of its container from which it can still be reached
    /// without passing through it. A token or activity at one of them holds the join.
    /// </summary>
    public HashSet<string>? Upstream { get; set; }

    public bool IsJoin => Incoming.Count > 1;

    public BpmnEventDefinitionType TriggerType => Trigger?.Type ?? BpmnEventDefinitionType.None;

    public bool IsActivity => Kind is ExecutionNodeKind.Task or ExecutionNodeKind.SubProcess or ExecutionNodeKind.CallActivity
        || (Kind == ExecutionNodeKind.Unsupported && BpmnNodeTypes.IsActivity(Element.Type));
}
