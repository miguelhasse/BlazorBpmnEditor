using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes literal-expression or unary-test text, type, or language without evaluating it.</summary>
public sealed record DmnSetExpressionPropertyCommand(
    DmnElementHandle Expression,
    DmnExpressionProperty Property,
    string? Value) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Enum.IsDefined(Property))
        {
            return DmnEditResult.Reject("DMN_PROPERTY_UNKNOWN", "The expression property is not supported.");
        }

        var matches = DmnModelTraversal.SemanticNodes(document).OfType<DmnExpression>()
            .Where(item => item.Handle == Expression).ToArray();
        if (matches.Length == 0) return DmnDocumentEdits.NotFound();
        if (matches.Length != 1)
        {
            return DmnEditResult.Reject("DMN_HANDLE_AMBIGUOUS", "The expression handle is not unique.");
        }

        var original = matches[0];
        if (original is DmnOpaqueExpression or DmnLiteralExpression { ImportedValues: not null })
        {
            return DmnEditResult.Reject("DMN_EXPRESSION_READ_ONLY", "Unsupported or imported expressions are read-only.");
        }

        DmnExpression? replacement = original switch
        {
            DmnLiteralExpression literal => Property switch
            {
                DmnExpressionProperty.Text => literal with { Text = Value },
                DmnExpressionProperty.TypeRef => literal with { TypeRef = Value },
                DmnExpressionProperty.ExpressionLanguage => literal with { ExpressionLanguage = Value },
                _ => null,
            },
            DmnUnaryTests unary => Property switch
            {
                DmnExpressionProperty.Text => unary with { Text = Value },
                DmnExpressionProperty.TypeRef => unary with { TypeRef = Value },
                DmnExpressionProperty.ExpressionLanguage => unary with { ExpressionLanguage = Value },
                _ => null,
            },
            DmnDecisionTable table when Property == DmnExpressionProperty.TypeRef => table with { TypeRef = Value },
            _ => null,
        };
        if (replacement is null)
        {
            return DmnEditResult.Reject("DMN_PROPERTY_UNSUPPORTED", "This property is not editable on the selected expression.");
        }

        if (Equals(original, replacement)) return DmnEditResult.NoChange(document);
        return DmnExpressionEdits.Replace(document, original, replacement);
    }
}
