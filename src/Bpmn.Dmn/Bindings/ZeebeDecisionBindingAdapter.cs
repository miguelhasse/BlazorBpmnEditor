using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.AspNetCore.Components.Bpmn.Validation;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Camunda 8/Zeebe called-decision profile.</summary>
public sealed class ZeebeDecisionBindingAdapter : IBpmnDecisionBindingAdapter
{
    private const string NamespaceUri = BpmnExtensionSchemas.ZeebeNamespace;
    private const string RootPath = "{" + NamespaceUri + "}calledDecision";
    private static readonly string[] Bindings = ["latest", "deployment", "versionTag"];
    private readonly IBpmnExpressionValidator? _expressionValidator;

    /// <summary>Creates an adapter with optional, non-executing FEEL syntax validation.</summary>
    public ZeebeDecisionBindingAdapter(IBpmnExpressionValidator? expressionValidator = null) =>
        _expressionValidator = expressionValidator;

    /// <inheritdoc />
    public string ProfileId => ZeebeDecisionBinding.Id;

    /// <inheritdoc />
    public BpmnExtensionSchema ExtensionSchema => BpmnExtensionSchemas.Zeebe;

    /// <inheritdoc />
    public BpmnDecisionBinding Read(BpmnFlowNode task)
    {
        ArgumentNullException.ThrowIfNull(task);
        var root = task.Extras.Extensions.FirstOrDefault(extension =>
            extension.Namespace == NamespaceUri && extension.LocalName == "calledDecision");
        return new ZeebeDecisionBinding(
            root?.Attributes.GetValueOrDefault("decisionId"),
            root?.Attributes.GetValueOrDefault("resultVariable"),
            root?.Attributes.GetValueOrDefault("bindingType"),
            root?.Attributes.GetValueOrDefault("versionTag"));
    }

    /// <inheritdoc />
    public BpmnDecisionBinding WithDecision(BpmnDecisionBinding binding, BpmnDecisionReference decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (binding is not ZeebeDecisionBinding zeebe)
        {
            throw new ArgumentException("Expected a Zeebe decision binding.", nameof(binding));
        }
        return zeebe with { DecisionId = decision.DecisionId };
    }

    /// <inheritdoc />
    public IReadOnlyList<BpmnDecisionDiagnostic> Validate(BpmnFlowNode task, BpmnDecisionBinding binding)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(binding);
        var diagnostics = new List<BpmnDecisionDiagnostic>();
        BpmnDecisionBindingValidation.CheckTask(diagnostics, task);
        BpmnDecisionBindingValidation.CheckZeebeConflicts(diagnostics, task);
        if (binding is not ZeebeDecisionBinding zeebe)
        {
            diagnostics.Add(new("DMN-ZEEBE-PROFILE", "The binding does not belong to the Zeebe profile."));
            return diagnostics;
        }

        BpmnDecisionBindingValidation.Require(diagnostics, zeebe.DecisionId, "DMN-ZEEBE-REFERENCE",
            "decisionId", "A Zeebe decision ID is required.");
        BpmnDecisionBindingValidation.Require(diagnostics, zeebe.ResultVariable, "DMN-ZEEBE-RESULT",
            "resultVariable", "A Zeebe result variable is required.");
        if (BpmnDecisionBindingValidation.IsFeelExpression(zeebe.ResultVariable))
        {
            diagnostics.Add(new("DMN-ZEEBE-RESULT", "The result variable name must be static.", "resultVariable"));
        }
        if (zeebe.BindingType is not null && !Bindings.Contains(zeebe.BindingType, StringComparer.Ordinal))
        {
            diagnostics.Add(new("DMN-ZEEBE-BINDING", "Use latest, deployment or versionTag.", "bindingType"));
        }
        BpmnDecisionBindingValidation.OptionalValue(diagnostics, zeebe.VersionTag, "DMN-ZEEBE-TAG", "versionTag");
        if (zeebe.EffectiveBinding == "versionTag")
        {
            BpmnDecisionBindingValidation.Require(diagnostics, zeebe.VersionTag, "DMN-ZEEBE-TAG",
                "versionTag", "The versionTag binding requires a version tag.");
        }
        else if (zeebe.VersionTag is not null)
        {
            diagnostics.Add(new("DMN-ZEEBE-INACTIVE-TAG", "The version tag is retained but ignored by this binding.",
                "versionTag", BpmnDecisionDiagnosticSeverity.Warning));
        }
        ValidateExpression(diagnostics, zeebe.DecisionId, "decisionId");
        ValidateExpression(diagnostics, zeebe.VersionTag, "versionTag");
        return diagnostics;
    }

    /// <inheritdoc />
    public IReadOnlyList<BpmnEditCommand> CreateCommands(BpmnFlowNode task, BpmnDecisionBinding binding)
    {
        if (Validate(task, binding).Any(issue => issue.Severity == BpmnDecisionDiagnosticSeverity.Error))
        {
            throw new InvalidOperationException("The Zeebe binding is invalid or conflicts with another implementation.");
        }

        var before = (ZeebeDecisionBinding)Read(task);
        var after = (ZeebeDecisionBinding)binding;
        var commands = new List<BpmnEditCommand>();
        Add("decisionId", before.DecisionId, after.DecisionId);
        Add("resultVariable", before.ResultVariable, after.ResultVariable);
        Add("bindingType", before.BindingType, after.BindingType);
        Add("versionTag", before.VersionTag, after.VersionTag);
        return commands;

        void Add(string name, string? oldValue, string? value)
        {
            if (!string.Equals(oldValue, value, StringComparison.Ordinal))
            {
                commands.Add(new SetExtensionValueCommand(task.Id, RootPath + "@" + name, value));
            }
        }
    }

    private void ValidateExpression(List<BpmnDecisionDiagnostic> diagnostics, string? value, string field) =>
        BpmnDecisionBindingValidation.Expression(diagnostics, _expressionValidator, BpmnExpressionLanguage.Feel,
            value, field, "DMN-ZEEBE-EXPRESSION");
}
