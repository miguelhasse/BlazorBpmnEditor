using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>A compiled Sequence Flow.</summary>
internal sealed class ExecutionFlow(BpmnSequenceFlow element, ExecutionNode source, ExecutionNode target, bool isDefault)
{
    public BpmnSequenceFlow Element { get; } = element;

    public string Id => Element.Id;

    public ExecutionNode Source { get; } = source;

    public ExecutionNode Target { get; } = target;

    public bool IsDefault { get; } = isDefault;

    public string? Condition { get; } = string.IsNullOrWhiteSpace(element.ConditionExpression) || isDefault ? null : element.ConditionExpression;
}
