using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

internal sealed partial class DmnStructuralValidationRun
{
    private async ValueTask CheckExpressionsAsync(CancellationToken cancellationToken)
    {
        var overall = DmnValidationCheckStatus.Completed;
        foreach (var context in _contexts)
        {
            foreach (var expression in context.SemanticNodes.OfType<DmnExpression>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (expression is DmnDecisionTable) continue;

                if (expression is DmnOpaqueExpression or DmnLiteralExpression { ImportedValues: not null })
                {
                    const string detail = "This preserved expression form is read-only and has not been validated.";
                    _checks.Add(new DmnValidationCheck($"expression:{expression.Handle}", DmnValidationCheckStatus.Unsupported, Detail: detail));
                    overall = Combine(overall, DmnValidationCheckStatus.Unsupported);
                    continue;
                }

                var (text, language, kind) = expression switch
                {
                    DmnLiteralExpression literal => (literal.Text, literal.ExpressionLanguage, DmnExpressionKind.Expression),
                    DmnUnaryTests unary => (unary.Text, unary.ExpressionLanguage, DmnExpressionKind.UnaryTests),
                    _ => (null, null, DmnExpressionKind.Expression),
                };
                if (text is null)
                {
                    const string detail = "The expression has no text to check.";
                    Add("DMN_EXPRESSION_TEXT_MISSING", DmnDiagnosticSeverity.Warning, detail, expression, "text");
                    _checks.Add(new DmnValidationCheck($"expression:{expression.Handle}", DmnValidationCheckStatus.NotChecked, Detail: detail));
                    overall = Combine(overall, DmnValidationCheckStatus.NotChecked);
                    continue;
                }

                language ??= context.Document.Definitions.ExpressionLanguage ?? DmnNamespaces.Feel;
                if (string.IsNullOrWhiteSpace(language))
                {
                    const string detail = "The expression language is empty.";
                    Add("DMN_EXPRESSION_LANGUAGE_MISSING", DmnDiagnosticSeverity.Error, detail, expression, "expressionLanguage");
                    _checks.Add(new DmnValidationCheck($"expression:{expression.Handle}", DmnValidationCheckStatus.NotChecked, Detail: detail));
                    overall = Combine(overall, DmnValidationCheckStatus.NotChecked);
                    continue;
                }

                try
                {
                    var result = await DmnExpressionValidation.ValidateAsync(
                        new DmnExpressionValidationRequest(text, language, kind),
                        _expressionValidator,
                        cancellationToken).ConfigureAwait(false);
                    var status = result.Status switch
                    {
                        DmnExpressionValidationStatus.Valid or DmnExpressionValidationStatus.Invalid => DmnValidationCheckStatus.Completed,
                        DmnExpressionValidationStatus.Unsupported => DmnValidationCheckStatus.Unsupported,
                        _ => DmnValidationCheckStatus.NotChecked,
                    };
                    foreach (var diagnostic in result.Diagnostics)
                    {
                        Add("DMN_EXPRESSION_SYNTAX", DmnDiagnosticSeverity.Error, diagnostic.Message, expression, "text",
                            offset: diagnostic.Offset, length: diagnostic.Length);
                    }

                    var detail = status == DmnValidationCheckStatus.NotChecked
                        ? result.Detail ?? "No compatible expression validator checked this text."
                        : result.Detail;
                    _checks.Add(new DmnValidationCheck($"expression:{expression.Handle}", status, result.Profile, detail));
                    overall = Combine(overall, status);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    var detail = $"The expression validator failed: {exception.Message}";
                    Add("DMN_EXPRESSION_VALIDATOR_FAILED", DmnDiagnosticSeverity.Warning, detail, expression, "text");
                    _checks.Add(new DmnValidationCheck($"expression:{expression.Handle}", DmnValidationCheckStatus.Failed, Detail: detail));
                    overall = Combine(overall, DmnValidationCheckStatus.Failed);
                }
            }
        }

        _checks.Add(new DmnValidationCheck(
            "expressions",
            overall,
            Detail: overall == DmnValidationCheckStatus.Completed ? null : "One or more expressions were not checked."));
    }
}
