namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Camunda 8/Zeebe called-decision attributes, including absent values.</summary>
/// <param name="DecisionId">Decision ID or a FEEL expression prefixed by <c>=</c>.</param>
/// <param name="ResultVariable">Static process variable receiving the result.</param>
/// <param name="BindingType">Resolution policy; absent means <c>latest</c>.</param>
/// <param name="VersionTag">Version tag or a FEEL expression prefixed by <c>=</c>.</param>
public sealed record ZeebeDecisionBinding(
    string? DecisionId = null,
    string? ResultVariable = null,
    string? BindingType = null,
    string? VersionTag = null) : BpmnDecisionBinding
{
    /// <summary>The stable profile identifier.</summary>
    public const string Id = "zeebe";

    /// <inheritdoc />
    public override string ProfileId => Id;

    /// <inheritdoc />
    public override string? DecisionReference => DecisionId;

    /// <inheritdoc />
    public override bool IsDynamicReference => BpmnDecisionBindingValidation.IsFeelExpression(DecisionId);

    /// <summary>The policy the engine uses when the binding attribute is absent.</summary>
    public string EffectiveBinding => BindingType ?? "latest";
}
