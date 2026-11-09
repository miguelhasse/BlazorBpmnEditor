using Hasseware.AspNetCore.Components.Bpmn.Editing;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Removes duplicate generic schema fields when the decision group is present.</summary>
public sealed class BpmnDecisionPropertiesProvider : IBpmnPropertiesProvider
{
    /// <inheritdoc />
    public int Priority => 50;

    /// <inheritdoc />
    public IReadOnlyList<BpmnPropertyGroup> GetGroups(BpmnElementSnapshot element, IReadOnlyList<BpmnPropertyGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(groups);
        var decision = groups.FirstOrDefault(group => group.Id == BpmnDecisionPropertyGroupBuilder.GroupId);
        var parameters = decision?.Entries.FirstOrDefault(entry => entry.EditorKey == BpmnDecisionPropertyGroupBuilder.PickerEditorKey)
            ?.Binding?.Parameters;
        var profile = parameters?.GetValueOrDefault("profileId");
        if (decision is null || profile is null) return groups;

        var filtered = BpmnDecisionPropertyReconciliation.FilterSchemaGroups(
            groups, profile, parameters?.GetValueOrDefault("ownsCamundaResultVariable") == "true");
        if (profile != ZeebeDecisionBinding.Id) return filtered;

        var roots = element.Extensions.Select((extension, index) => (extension, index))
            .Where(item => item.extension.Namespace == Model.Extensions.Schema.BpmnExtensionSchemas.ZeebeNamespace
                && item.extension.Name == "calledDecision")
            .Select(item => item.index).ToArray();
        if (roots.Length == 0) return filtered;

        var unclaimed = filtered.FirstOrDefault(group => group.Id == BpmnDecisionPropertyReconciliation.ExtraGroupId);
        var hasResolvedTemplate = element.TemplateId is not null
            && !element.ExtensionGroups.Any(group => group.Id == "template:missing");
        var visibleRaw = hasResolvedTemplate
            ? element.ExtensionProperties.Select(property => property.Name).ToHashSet(StringComparer.Ordinal)
            : null;
        var represented = unclaimed?.Entries
            .Where(entry => visibleRaw is null || visibleRaw.Contains(entry.Id))
            .Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal) ?? [];
        var result = new List<BpmnPropertyGroup>(filtered.Count);
        foreach (var group in filtered)
        {
            if (group.Id == BpmnDecisionPropertyReconciliation.ExtraGroupId && visibleRaw is not null)
            {
                var remaining = group.Entries.Where(entry => represented.Contains(entry.Id)).ToArray();
                if (remaining.Length > 0) result.Add(group with { Entries = remaining });
            }
            else if (group.Id == "extensions")
            {
                var remaining = group.Entries.Where(entry =>
                    !BpmnDecisionPropertyReconciliation.IsOwnedZeebeRawField(entry.Id, roots[0])
                    && !represented.Contains(entry.Id)).ToArray();
                if (remaining.Length > 0) result.Add(group with { Entries = remaining });
            }
            else
            {
                result.Add(group);
            }
        }
        return result;
    }
}
