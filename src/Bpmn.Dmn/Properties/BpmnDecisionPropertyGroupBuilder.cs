using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.AspNetCore.Components.Bpmn.Validation;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Builds a profile-specific decision summary and keyed picker entry for a business rule task.</summary>
public sealed class BpmnDecisionPropertyGroupBuilder : IBpmnExtensionGroupBuilder
{
    /// <summary>The stable decision group ID.</summary>
    public const string GroupId = "dmn:decision";

    /// <summary>The keyed editor slot for a kit's decision picker.</summary>
    public const string PickerEditorKey = "dmn:decision-picker";

    /// <summary>The non-generic binding token understood by bridge-aware picker components.</summary>
    public const string PickerBindingType = "dmn:decision-picker";

    private readonly IBpmnDecisionBindingAdapter _adapter;

    /// <summary>Uses the explicitly selected profile.</summary>
    public BpmnDecisionPropertyGroupBuilder(IBpmnDecisionBindingAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        _adapter = adapter;
    }

    /// <summary>The adapter selected for this group.</summary>
    public IBpmnDecisionBindingAdapter Adapter => _adapter;

    /// <inheritdoc />
    public BpmnExtensionGroupBuildResult Build(
        BpmnElementSnapshot snapshot,
        object element,
        BpmnElementExtras extras,
        BpmnExtensionRegistry registry,
        IBpmnPropertyLabelProvider labels)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(labels);
        if (element is not BpmnFlowNode { Type: BpmnFlowNodeType.BusinessRuleTask } task)
        {
            return new([], []);
        }

        var binding = _adapter.Read(task);
        var ownsCamundaResult = BpmnDecisionPropertyReconciliation.OwnsCamundaResultVariable(task);
        string Label(string key, string fallback) => labels.GetLabel("dmn:" + key, fallback);
        var entries = new List<BpmnPropertyEntry>
        {
            new("dmn:reference", Label("reference", "Decision"), BpmnPropertyEntryKind.Text, binding.DecisionReference)
            {
                EditorKey = PickerEditorKey,
                Binding = new(PickerBindingType, new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["profileId"] = _adapter.ProfileId,
                    ["ownsCamundaResultVariable"] = ownsCamundaResult ? "true" : "false",
                }),
                GroupId = GroupId,
            },
        };
        switch (binding)
        {
            case Camunda7DecisionBinding camunda:
                Add("binding", "Binding", camunda.EffectiveBinding);
                Add("version", "Version", camunda.DecisionRefVersion, BpmnExpressionLanguage.Juel);
                Add("version-tag", "Version tag", camunda.DecisionRefVersionTag, BpmnExpressionLanguage.Juel);
                Add("result-mapping", "Result mapping", camunda.EffectiveMapDecisionResult);
                Add("result-variable", "Result variable", camunda.ResultVariable);
                Add("tenant", "Tenant ID", camunda.DecisionRefTenantId, BpmnExpressionLanguage.Juel);
                break;
            case ZeebeDecisionBinding zeebe:
                Add("binding", "Binding", zeebe.EffectiveBinding);
                Add("version-tag", "Version tag", zeebe.VersionTag, BpmnExpressionLanguage.Feel);
                Add("result-variable", "Result variable", zeebe.ResultVariable);
                break;
        }

        var errors = _adapter.Validate(task, binding)
            .Where(diagnostic => diagnostic.Severity == BpmnDecisionDiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.Message).ToArray();
        if (errors.Length > 0)
        {
            Add("diagnostics", "Binding issues", string.Join(" ", errors));
        }
        var roots = binding is ZeebeDecisionBinding && _adapter.ProfileId == ZeebeDecisionBinding.Id
            ? extras.Extensions.Select((extension, index) => (extension, index))
                .Where(item => item.extension.Namespace == BpmnExtensionSchemas.ZeebeNamespace
                    && item.extension.LocalName == "calledDecision")
                .Select(item => item.index).ToArray()
            : [];
        if (roots.Length > 0)
        {
            // Template reconciliation tracks covered raw paths through extension bindings.
            foreach (var field in BpmnDecisionPropertyReconciliation.ZeebeDecisionFields)
            {
                entries.Add(new BpmnPropertyEntry("dmn:covered:" + field, field, BpmnPropertyEntryKind.Hidden)
                {
                    Binding = new("extension", new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["path"] = BpmnDecisionPropertyReconciliation.ZeebeRootPath + "@" + field,
                    }),
                    GroupId = GroupId,
                });
            }
        }
        var group = new BpmnPropertyGroup(GroupId, Label("group", "Decision binding"), entries)
        {
            Namespace = _adapter.ExtensionSchema?.Uri ?? "urn:hasseware:bpmn:dmn",
        };
        if (roots.Length == 0)
        {
            return new([group], []);
        }

        var unclaimed = snapshot.ExtensionProperties.Where(property =>
            roots.Any(index => BpmnDecisionPropertyReconciliation.IsInRawRoot(property.Name, index))
            && !BpmnDecisionPropertyReconciliation.IsOwnedZeebeRawField(property.Name, roots[0]))
            .Select(property => BpmnGeneralPropertiesProvider.FromDescriptor(property) with
            {
                GroupId = BpmnDecisionPropertyReconciliation.ExtraGroupId,
            }).ToArray();
        var groups = unclaimed.Length == 0
            ? new[] { group }
            : [group, new BpmnPropertyGroup(BpmnDecisionPropertyReconciliation.ExtraGroupId,
                Label("unclaimed", "Other decision extension values"), unclaimed)
                { Namespace = BpmnExtensionSchemas.ZeebeNamespace }];
        return new(groups, [(BpmnExtensionSchemas.ZeebeNamespace, "calledDecision")]);

        void Add(string id, string label, string? value, BpmnExpressionLanguage language = BpmnExpressionLanguage.None)
        {
            entries.Add(new BpmnPropertyEntry("dmn:" + id, Label(id, label), BpmnPropertyEntryKind.ReadOnly, value)
            {
                GroupId = GroupId,
                ExpressionLanguage = language,
            });
        }
    }
}
