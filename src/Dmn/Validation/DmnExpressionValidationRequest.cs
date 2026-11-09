namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>An exact DMN expression value and the syntax the host should validate.</summary>
/// <param name="Text">The expression text, without adding or removing a BPMN persistence prefix.</param>
/// <param name="Language">The effective DMN expression-language URI.</param>
/// <param name="Kind">Whether the value is an expression or a unary test.</param>
public sealed record DmnExpressionValidationRequest(string Text, string Language, DmnExpressionKind Kind);
