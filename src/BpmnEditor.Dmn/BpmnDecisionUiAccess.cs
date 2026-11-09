using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

internal static class BpmnDecisionUiAccess
{
    public static IBpmnDecisionBindingAdapter? FindAdapter(BpmnEditorSession? session, string? profileId)
    {
        if (session is null || string.IsNullOrWhiteSpace(profileId))
        {
            return null;
        }

        return session.Extensions.GroupBuilders.OfType<BpmnDecisionPropertyGroupBuilder>()
            .Select(builder => builder.Adapter)
            .SingleOrDefault(adapter => string.Equals(adapter.ProfileId, profileId, StringComparison.Ordinal));
    }

    public static BpmnFlowNode? FindTask(BpmnDecisionRequest request)
    {
        var tasks = request.Document.FlowNodes.Where(node => node.Id == request.ElementId).Take(2).ToArray();
        return tasks.Length == 1
            && tasks[0].Type == BpmnFlowNodeType.BusinessRuleTask
            && ReferenceEquals(request.Document.Find(request.ElementId), tasks[0])
            ? tasks[0]
            : null;
    }

    public static bool SameSource(BpmnDecisionReference selected, BpmnDecisionReference resolved) =>
        string.Equals(selected.DocumentId, resolved.DocumentId, StringComparison.Ordinal)
        && string.Equals(selected.ModelNamespace, resolved.ModelNamespace, StringComparison.Ordinal)
        && string.Equals(selected.DecisionId, resolved.DecisionId, StringComparison.Ordinal)
        && (selected.AuthoringRevision is null
            || string.Equals(selected.AuthoringRevision, resolved.AuthoringRevision, StringComparison.Ordinal));
}
