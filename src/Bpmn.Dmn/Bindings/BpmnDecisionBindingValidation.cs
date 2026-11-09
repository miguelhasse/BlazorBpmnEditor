using System.Globalization;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.AspNetCore.Components.Bpmn.Validation;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

internal static class BpmnDecisionBindingValidation
{
    private static readonly string[] CamundaImplementationAttributes =
        ["class", "delegateExpression", "expression", "type", "topic"];

    private static readonly string[] CamundaDecisionAttributes =
        ["decisionRef", "decisionRefBinding", "decisionRefVersion", "decisionRefVersionTag",
            "mapDecisionResult", "resultVariable", "decisionRefTenantId"];

    internal static string? Attribute(BpmnFlowNode task, string namespaceUri, string localName) =>
        task.Extras.ForeignAttributes.GetValueOrDefault($"{{{namespaceUri}}}{localName}");

    internal static bool IsJuelExpression(string? value) =>
        value?.Contains("${", StringComparison.Ordinal) == true
        || value?.Contains("#{", StringComparison.Ordinal) == true;

    internal static bool IsFeelExpression(string? value) => value?.StartsWith('=') == true;

    internal static bool IsPositiveVersion(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var version) && version > 0;

    internal static void Require(
        List<BpmnDecisionDiagnostic> diagnostics,
        string? value,
        string code,
        string field,
        string message)
    {
        if (string.IsNullOrWhiteSpace(value)) diagnostics.Add(new(code, message, field));
    }

    internal static void OptionalValue(
        List<BpmnDecisionDiagnostic> diagnostics,
        string? value,
        string code,
        string field)
    {
        if (value is not null && string.IsNullOrWhiteSpace(value))
        {
            diagnostics.Add(new(code, $"Clear {field} or provide a non-empty value.", field));
        }
    }

    internal static void Expression(
        List<BpmnDecisionDiagnostic> diagnostics,
        IBpmnExpressionValidator? validator,
        BpmnExpressionLanguage language,
        string? value,
        string field,
        string code)
    {
        if (value is null) return;
        var isExpression = language == BpmnExpressionLanguage.Juel
            ? IsJuelExpression(value) : IsFeelExpression(value);
        if (!isExpression) return;
        if (language == BpmnExpressionLanguage.Feel && string.IsNullOrWhiteSpace(value[1..]))
        {
            diagnostics.Add(new(code, $"{field} contains an empty FEEL expression.", field));
            return;
        }
        if (validator is null) return;
        diagnostics.AddRange(validator.Validate(language, value)
            .Select(issue => new BpmnDecisionDiagnostic(code, issue.Message, field)));
    }

    internal static void CheckTask(List<BpmnDecisionDiagnostic> diagnostics, BpmnFlowNode task)
    {
        if (task.Type != BpmnFlowNodeType.BusinessRuleTask)
        {
            diagnostics.Add(new("DMN-TASK", "A decision binding requires a business rule task."));
        }
    }

    internal static void CheckCamunda7Conflicts(List<BpmnDecisionDiagnostic> diagnostics, BpmnFlowNode task)
    {
        foreach (var attribute in CamundaImplementationAttributes)
        {
            if (HasAttribute(task, BpmnExtensionSchemas.Camunda7Namespace, attribute))
            {
                diagnostics.Add(new("DMN-C7-IMPLEMENTATION",
                    $"Camunda 7 implementation '{attribute}' conflicts with a decision binding.", attribute));
            }
        }
        if (HasRoot(task, BpmnExtensionSchemas.Camunda7Namespace, "connector"))
        {
            diagnostics.Add(new("DMN-C7-IMPLEMENTATION", "A Camunda connector conflicts with a decision binding.", "connector"));
        }
        if (HasRoot(task, BpmnExtensionSchemas.ZeebeNamespace, "taskDefinition")
            || HasRoot(task, BpmnExtensionSchemas.ZeebeNamespace, "calledDecision"))
        {
            diagnostics.Add(new("DMN-C7-OTHER-PROFILE", "A Zeebe implementation is already configured."));
        }
    }

    internal static void CheckZeebeConflicts(List<BpmnDecisionDiagnostic> diagnostics, BpmnFlowNode task)
    {
        if (HasRoot(task, BpmnExtensionSchemas.ZeebeNamespace, "taskDefinition"))
        {
            diagnostics.Add(new("DMN-ZEEBE-WORKER", "A Zeebe job-worker implementation conflicts with a called decision.", "taskDefinition"));
        }
        if (task.Extras.Extensions.Count(extension => extension.Namespace == BpmnExtensionSchemas.ZeebeNamespace
            && extension.LocalName == "calledDecision") > 1)
        {
            diagnostics.Add(new("DMN-ZEEBE-AMBIGUOUS", "Multiple Zeebe called-decision elements cannot be edited safely.", "calledDecision"));
        }
        if (CamundaImplementationAttributes.Concat(CamundaDecisionAttributes)
                .Any(attribute => HasAttribute(task, BpmnExtensionSchemas.Camunda7Namespace, attribute))
            || HasRoot(task, BpmnExtensionSchemas.Camunda7Namespace, "connector"))
        {
            diagnostics.Add(new("DMN-ZEEBE-OTHER-PROFILE", "A Camunda 7 implementation or decision binding is already configured."));
        }
    }

    private static bool HasAttribute(BpmnFlowNode task, string namespaceUri, string localName) =>
        task.Extras.ForeignAttributes.ContainsKey($"{{{namespaceUri}}}{localName}");

    private static bool HasRoot(BpmnFlowNode task, string namespaceUri, string localName) =>
        task.Extras.Extensions.Any(extension => extension.Namespace == namespaceUri && extension.LocalName == localName);
}
