using System.Globalization;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

internal static class BpmnDecisionPropertyReconciliation
{
    internal const string ExtraGroupId = "dmn:unclaimed";
    internal const string ZeebeRootPath = "{" + BpmnExtensionSchemas.ZeebeNamespace + "}calledDecision";
    internal static readonly string[] ZeebeDecisionFields = ["decisionId", "resultVariable", "bindingType", "versionTag"];

    internal static bool OwnsCamundaResultVariable(BpmnFlowNode task)
    {
        var conflicts = new List<BpmnDecisionDiagnostic>();
        BpmnDecisionBindingValidation.CheckCamunda7Conflicts(conflicts, task);
        return conflicts.Count == 0;
    }

    internal static IReadOnlyList<BpmnPropertyGroup> FilterSchemaGroups(
        IReadOnlyList<BpmnPropertyGroup> groups,
        string profileId,
        bool ownsCamundaResultVariable)
    {
        var result = new List<BpmnPropertyGroup>(groups.Count);
        foreach (var group in groups)
        {
            var entries = group.Entries.Where(entry => !IsDuplicateSchemaEntry(group, entry, profileId, ownsCamundaResultVariable)).ToArray();
            if (entries.Length == group.Entries.Count)
            {
                result.Add(group);
            }
            else if (entries.Length > 0 || group.Children.Count > 0)
            {
                result.Add(group with { Entries = entries });
            }
        }
        return result;
    }

    internal static bool IsOwnedZeebeRawField(string propertyName, int rootIndex) =>
        ZeebeDecisionFields.Any(field => propertyName == RawRoot(rootIndex) + "@" + field);

    internal static bool IsInRawRoot(string propertyName, int rootIndex)
    {
        var root = RawRoot(rootIndex);
        return propertyName.StartsWith(root, StringComparison.Ordinal)
            && propertyName.Length > root.Length
            && propertyName[root.Length] is '@' or '#' or '/';
    }

    private static string RawRoot(int rootIndex) => "extension:" + rootIndex.ToString(CultureInfo.InvariantCulture);

    private static bool IsDuplicateSchemaEntry(
        BpmnPropertyGroup group,
        BpmnPropertyEntry entry,
        string profileId,
        bool ownsCamundaResultVariable)
    {
        if (profileId == ZeebeDecisionBinding.Id
            && group.Id.StartsWith("schema:", StringComparison.Ordinal)
            && group.Namespace == BpmnExtensionSchemas.ZeebeNamespace
            && entry.Binding is { Type: "extension" } binding
            && binding.Parameters.TryGetValue("path", out var path))
        {
            return ZeebeDecisionFields.Any(field => path == ZeebeRootPath + "@" + field);
        }

        return profileId == Camunda7DecisionBinding.Id && ownsCamundaResultVariable
            && group.Id == "camunda:implementation"
            && entry.Binding is { Type: "foreign-attribute" } attribute
            && attribute.Parameters.GetValueOrDefault("namespace") == BpmnExtensionSchemas.Camunda7Namespace
            && attribute.Parameters.GetValueOrDefault("name") == "resultVariable";
    }
}
