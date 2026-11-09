using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

internal sealed class BpmnDecisionSchemaGroupBuilder(
    BpmnSchemaPropertiesProvider inner,
    IBpmnDecisionBindingAdapter adapter) : IBpmnExtensionGroupBuilder
{
    public BpmnExtensionGroupBuildResult Build(
        BpmnElementSnapshot snapshot,
        object element,
        BpmnElementExtras extras,
        BpmnExtensionRegistry registry,
        IBpmnPropertyLabelProvider labels)
    {
        var result = inner.Build(snapshot, element, extras, registry, labels);
        if (element is not BpmnFlowNode { Type: BpmnFlowNodeType.BusinessRuleTask } task)
        {
            return result;
        }

        return result with
        {
            Groups = BpmnDecisionPropertyReconciliation.FilterSchemaGroups(
                result.Groups, adapter.ProfileId, BpmnDecisionPropertyReconciliation.OwnsCamundaResultVariable(task)),
        };
    }
}
