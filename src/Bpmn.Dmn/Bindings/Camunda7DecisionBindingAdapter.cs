using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.AspNetCore.Components.Bpmn.Validation;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Camunda 7.24 decision reference and result-mapping profile.</summary>
public sealed class Camunda7DecisionBindingAdapter : IBpmnDecisionBindingAdapter
{
    private const string NamespaceUri = BpmnExtensionSchemas.Camunda7Namespace;
    private static readonly string[] Bindings = ["latest", "deployment", "version", "versionTag"];
    private static readonly string[] Mappers = ["resultList", "singleEntry", "singleResult", "collectEntries"];
    private readonly IBpmnExpressionValidator? _expressionValidator;

    /// <summary>Creates an adapter with optional, non-executing expression syntax validation.</summary>
    public Camunda7DecisionBindingAdapter(IBpmnExpressionValidator? expressionValidator = null) =>
        _expressionValidator = expressionValidator;

    /// <inheritdoc />
    public string ProfileId => Camunda7DecisionBinding.Id;

    /// <inheritdoc />
    public BpmnExtensionSchema ExtensionSchema => BpmnExtensionSchemas.Camunda7;

    /// <inheritdoc />
    public BpmnDecisionBinding Read(BpmnFlowNode task)
    {
        ArgumentNullException.ThrowIfNull(task);
        string? ReadAttribute(string name) => BpmnDecisionBindingValidation.Attribute(task, NamespaceUri, name);
        return new Camunda7DecisionBinding(
            ReadAttribute("decisionRef"),
            ReadAttribute("decisionRefBinding"),
            ReadAttribute("decisionRefVersion"),
            ReadAttribute("decisionRefVersionTag"),
            ReadAttribute("mapDecisionResult"),
            ReadAttribute("resultVariable"),
            ReadAttribute("decisionRefTenantId"));
    }

    /// <inheritdoc />
    public BpmnDecisionBinding WithDecision(BpmnDecisionBinding binding, BpmnDecisionReference decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (binding is not Camunda7DecisionBinding camunda)
        {
            throw new ArgumentException("Expected a Camunda 7 decision binding.", nameof(binding));
        }
        return camunda with { DecisionRef = decision.DecisionId };
    }

    /// <inheritdoc />
    public IReadOnlyList<BpmnDecisionDiagnostic> Validate(BpmnFlowNode task, BpmnDecisionBinding binding)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(binding);
        var diagnostics = new List<BpmnDecisionDiagnostic>();
        BpmnDecisionBindingValidation.CheckTask(diagnostics, task);
        BpmnDecisionBindingValidation.CheckCamunda7Conflicts(diagnostics, task);
        if (binding is not Camunda7DecisionBinding camunda)
        {
            diagnostics.Add(new("DMN-C7-PROFILE", "The binding does not belong to the Camunda 7 profile."));
            return diagnostics;
        }

        BpmnDecisionBindingValidation.Require(diagnostics, camunda.DecisionRef, "DMN-C7-REFERENCE",
            "decisionRef", "A Camunda 7 decision reference is required.");
        if (camunda.DecisionRefBinding is not null && !Bindings.Contains(camunda.DecisionRefBinding, StringComparer.Ordinal))
        {
            diagnostics.Add(new("DMN-C7-BINDING", "Use latest, deployment, version or versionTag.", "decisionRefBinding"));
        }
        BpmnDecisionBindingValidation.OptionalValue(diagnostics, camunda.DecisionRefVersion,
            "DMN-C7-VERSION", "decisionRefVersion");
        BpmnDecisionBindingValidation.OptionalValue(diagnostics, camunda.DecisionRefVersionTag,
            "DMN-C7-TAG", "decisionRefVersionTag");
        BpmnDecisionBindingValidation.OptionalValue(diagnostics, camunda.ResultVariable,
            "DMN-C7-RESULT", "resultVariable");
        BpmnDecisionBindingValidation.OptionalValue(diagnostics, camunda.DecisionRefTenantId,
            "DMN-C7-TENANT", "decisionRefTenantId");
        if (camunda.EffectiveBinding == "version")
        {
            BpmnDecisionBindingValidation.Require(diagnostics, camunda.DecisionRefVersion, "DMN-C7-VERSION",
                "decisionRefVersion", "The version binding requires a version.");
            if (!string.IsNullOrWhiteSpace(camunda.DecisionRefVersion)
                && !BpmnDecisionBindingValidation.IsJuelExpression(camunda.DecisionRefVersion)
                && !BpmnDecisionBindingValidation.IsPositiveVersion(camunda.DecisionRefVersion))
            {
                diagnostics.Add(new("DMN-C7-VERSION", "A static version must be a positive integer.", "decisionRefVersion"));
            }
        }
        else if (camunda.DecisionRefVersion is not null)
        {
            diagnostics.Add(new("DMN-C7-INACTIVE-VERSION", "The version is retained but ignored by this binding.",
                "decisionRefVersion", BpmnDecisionDiagnosticSeverity.Warning));
        }
        if (camunda.EffectiveBinding == "versionTag")
        {
            BpmnDecisionBindingValidation.Require(diagnostics, camunda.DecisionRefVersionTag, "DMN-C7-TAG",
                "decisionRefVersionTag", "The versionTag binding requires a version tag.");
        }
        else if (camunda.DecisionRefVersionTag is not null)
        {
            diagnostics.Add(new("DMN-C7-INACTIVE-TAG", "The version tag is retained but ignored by this binding.",
                "decisionRefVersionTag", BpmnDecisionDiagnosticSeverity.Warning));
        }
        if (camunda.MapDecisionResult is not null && !Mappers.Contains(camunda.MapDecisionResult, StringComparer.Ordinal))
        {
            diagnostics.Add(new("DMN-C7-MAPPER", "Choose a supported predefined result mapper.", "mapDecisionResult"));
        }
        if (string.Equals(camunda.ResultVariable, "decisionResult", StringComparison.Ordinal))
        {
            diagnostics.Add(new("DMN-C7-RESULT", "decisionResult is reserved by Camunda 7.", "resultVariable"));
        }
        if (BpmnDecisionBindingValidation.IsJuelExpression(camunda.ResultVariable))
        {
            diagnostics.Add(new("DMN-C7-RESULT", "The result variable name must be static.", "resultVariable"));
        }
        ValidateExpression(diagnostics, camunda.DecisionRef, "decisionRef");
        ValidateExpression(diagnostics, camunda.DecisionRefVersion, "decisionRefVersion");
        ValidateExpression(diagnostics, camunda.DecisionRefVersionTag, "decisionRefVersionTag");
        ValidateExpression(diagnostics, camunda.DecisionRefTenantId, "decisionRefTenantId");
        return diagnostics;
    }

    /// <inheritdoc />
    public IReadOnlyList<BpmnEditCommand> CreateCommands(BpmnFlowNode task, BpmnDecisionBinding binding)
    {
        if (Validate(task, binding).Any(issue => issue.Severity == BpmnDecisionDiagnosticSeverity.Error))
        {
            throw new InvalidOperationException("The Camunda 7 binding is invalid or conflicts with another implementation.");
        }

        var before = (Camunda7DecisionBinding)Read(task);
        var after = (Camunda7DecisionBinding)binding;
        var commands = new List<BpmnEditCommand>();
        Add("decisionRef", before.DecisionRef, after.DecisionRef);
        Add("decisionRefBinding", before.DecisionRefBinding, after.DecisionRefBinding);
        Add("decisionRefVersion", before.DecisionRefVersion, after.DecisionRefVersion);
        Add("decisionRefVersionTag", before.DecisionRefVersionTag, after.DecisionRefVersionTag);
        Add("mapDecisionResult", before.MapDecisionResult, after.MapDecisionResult);
        Add("resultVariable", before.ResultVariable, after.ResultVariable);
        Add("decisionRefTenantId", before.DecisionRefTenantId, after.DecisionRefTenantId);
        return commands;

        void Add(string name, string? oldValue, string? value)
        {
            if (!string.Equals(oldValue, value, StringComparison.Ordinal))
            {
                commands.Add(new SetForeignAttributeCommand(task.Id, NamespaceUri, name, value));
            }
        }
    }

    private void ValidateExpression(List<BpmnDecisionDiagnostic> diagnostics, string? value, string field) =>
        BpmnDecisionBindingValidation.Expression(diagnostics, _expressionValidator, BpmnExpressionLanguage.Juel,
            value, field, "DMN-C7-EXPRESSION");
}
