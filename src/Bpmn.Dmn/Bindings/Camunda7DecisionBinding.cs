namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Camunda 7 business rule task attributes, including absent values.</summary>
/// <param name="DecisionRef">Decision key or JUEL expression.</param>
/// <param name="DecisionRefBinding">Resolution policy; absent means <c>latest</c>.</param>
/// <param name="DecisionRefVersion">Numeric version or JUEL expression.</param>
/// <param name="DecisionRefVersionTag">Version tag or JUEL expression.</param>
/// <param name="MapDecisionResult">Predefined result mapper; absent means <c>resultList</c>.</param>
/// <param name="ResultVariable">Optional static process variable name.</param>
/// <param name="DecisionRefTenantId">Optional tenant ID or JUEL expression.</param>
public sealed record Camunda7DecisionBinding(
    string? DecisionRef = null,
    string? DecisionRefBinding = null,
    string? DecisionRefVersion = null,
    string? DecisionRefVersionTag = null,
    string? MapDecisionResult = null,
    string? ResultVariable = null,
    string? DecisionRefTenantId = null) : BpmnDecisionBinding
{
    /// <summary>The stable profile identifier.</summary>
    public const string Id = "camunda7";

    /// <inheritdoc />
    public override string ProfileId => Id;

    /// <inheritdoc />
    public override string? DecisionReference => DecisionRef;

    /// <inheritdoc />
    public override bool IsDynamicReference => BpmnDecisionBindingValidation.IsJuelExpression(DecisionRef);

    /// <summary>The policy the engine uses when the binding attribute is absent.</summary>
    public string EffectiveBinding => DecisionRefBinding ?? "latest";

    /// <summary>The mapper the engine uses when the mapping attribute is absent.</summary>
    public string EffectiveMapDecisionResult => MapDecisionResult ?? "resultList";
}
