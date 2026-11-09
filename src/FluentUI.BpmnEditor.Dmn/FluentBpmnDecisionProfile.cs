using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;

internal static class FluentBpmnDecisionProfile
{
    public static IBpmnDecisionBindingAdapter? Find(BpmnEditorSession? session, string? profileId)
    {
        if (session is null || string.IsNullOrWhiteSpace(profileId)) return null;
        var groups = session.Extensions.GroupBuilders.OfType<BpmnDecisionPropertyGroupBuilder>().Take(2).ToArray();
        return groups.Length == 1 && string.Equals(groups[0].Adapter.ProfileId, profileId, StringComparison.Ordinal)
            ? groups[0].Adapter : null;
    }
}
