using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes one input, output, or annotation clause property.</summary>
public sealed record DmnSetTableColumnPropertyCommand(
    DmnElementHandle Table,
    DmnElementHandle Column,
    DmnTableColumnProperty Property,
    string? Value) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        if (!Enum.IsDefined(Property))
        {
            return DmnEditResult.Reject("DMN_PROPERTY_UNKNOWN", "The table-column property is not supported.");
        }

        return DmnDocumentEdits.ChangeTable(document, Table, table =>
        {
            for (var index = 0; index < table.Inputs.Length; index++)
            {
                var input = table.Inputs[index];
                if (input.Handle != Column) continue;
                var change = ChangeInput(input);
                if (change.Value is null) return DmnNodeChange<DmnDecisionTable>.Reject(change.Code!, change.Message!);
                if (Equals(input, change.Value)) return DmnNodeChange<DmnDecisionTable>.Changed(table);
                return DmnNodeChange<DmnDecisionTable>.Changed(table with { Inputs = table.Inputs.SetItem(index, change.Value) });
            }

            for (var index = 0; index < table.Outputs.Length; index++)
            {
                var output = table.Outputs[index];
                if (output.Handle != Column) continue;
                var change = ChangeOutput(output);
                if (change.Value is null) return DmnNodeChange<DmnDecisionTable>.Reject(change.Code!, change.Message!);
                if (Equals(output, change.Value)) return DmnNodeChange<DmnDecisionTable>.Changed(table);
                return DmnNodeChange<DmnDecisionTable>.Changed(table with { Outputs = table.Outputs.SetItem(index, change.Value) });
            }

            for (var index = 0; index < table.Annotations.Length; index++)
            {
                var annotation = table.Annotations[index];
                if (annotation.Handle != Column) continue;
                if (Property != DmnTableColumnProperty.Name) return UnsupportedTable();
                if (annotation.Name == Value) return DmnNodeChange<DmnDecisionTable>.Changed(table);
                return DmnNodeChange<DmnDecisionTable>.Changed(table with
                {
                    Annotations = table.Annotations.SetItem(index, annotation with { Name = Value }),
                });
            }

            return DmnNodeChange<DmnDecisionTable>.Reject("DMN_ELEMENT_NOT_FOUND", "The table column does not exist.");
        });
    }

    private DmnNodeChange<DmnInputClause> ChangeInput(DmnInputClause input)
    {
        if (Property is DmnTableColumnProperty.InputExpressionText or DmnTableColumnProperty.InputExpressionTypeRef
            or DmnTableColumnProperty.InputExpressionLanguage
            && input.InputExpression?.ImportedValues is not null)
        {
            return DmnNodeChange<DmnInputClause>.Reject("DMN_EXPRESSION_READ_ONLY", "Imported expressions are read-only.");
        }

        var expression = input.InputExpression;
        var values = input.InputValues;
        return Property switch
        {
            DmnTableColumnProperty.Label => DmnNodeChange<DmnInputClause>.Changed(input with { Label = Value }),
            DmnTableColumnProperty.Description => DmnNodeChange<DmnInputClause>.Changed(input with { Description = Value }),
            DmnTableColumnProperty.InputExpressionText => DmnNodeChange<DmnInputClause>.Changed(input with
            {
                InputExpression = UpdateLiteral(expression, DmnExpressionProperty.Text, Value, removeWhenNull: false),
            }),
            DmnTableColumnProperty.InputExpressionTypeRef => DmnNodeChange<DmnInputClause>.Changed(input with
            {
                InputExpression = UpdateLiteral(expression, DmnExpressionProperty.TypeRef, Value, removeWhenNull: false),
            }),
            DmnTableColumnProperty.InputExpressionLanguage => DmnNodeChange<DmnInputClause>.Changed(input with
            {
                InputExpression = UpdateLiteral(expression, DmnExpressionProperty.ExpressionLanguage, Value, removeWhenNull: false),
            }),
            DmnTableColumnProperty.AllowedValuesText => DmnNodeChange<DmnInputClause>.Changed(input with
            {
                InputValues = UpdateUnary(values, DmnExpressionProperty.Text, Value),
            }),
            DmnTableColumnProperty.AllowedValuesTypeRef => DmnNodeChange<DmnInputClause>.Changed(input with
            {
                InputValues = UpdateUnary(values, DmnExpressionProperty.TypeRef, Value),
            }),
            DmnTableColumnProperty.AllowedValuesLanguage => DmnNodeChange<DmnInputClause>.Changed(input with
            {
                InputValues = UpdateUnary(values, DmnExpressionProperty.ExpressionLanguage, Value),
            }),
            _ => DmnNodeChange<DmnInputClause>.Reject("DMN_PROPERTY_UNSUPPORTED", "This property does not apply to an input column."),
        };
    }

    private DmnNodeChange<DmnOutputClause> ChangeOutput(DmnOutputClause output)
    {
        if (Property is DmnTableColumnProperty.DefaultOutputText or DmnTableColumnProperty.DefaultOutputTypeRef
            or DmnTableColumnProperty.DefaultOutputLanguage
            && output.DefaultOutputEntry?.ImportedValues is not null)
        {
            return DmnNodeChange<DmnOutputClause>.Reject("DMN_EXPRESSION_READ_ONLY", "Imported expressions are read-only.");
        }

        var values = output.OutputValues;
        var defaultOutput = output.DefaultOutputEntry;
        return Property switch
        {
            DmnTableColumnProperty.Label => DmnNodeChange<DmnOutputClause>.Changed(output with { Label = Value }),
            DmnTableColumnProperty.Description => DmnNodeChange<DmnOutputClause>.Changed(output with { Description = Value }),
            DmnTableColumnProperty.Name => DmnNodeChange<DmnOutputClause>.Changed(output with { Name = Value }),
            DmnTableColumnProperty.TypeRef => DmnNodeChange<DmnOutputClause>.Changed(output with { TypeRef = Value }),
            DmnTableColumnProperty.AllowedValuesText => DmnNodeChange<DmnOutputClause>.Changed(output with
            {
                OutputValues = UpdateUnary(values, DmnExpressionProperty.Text, Value),
            }),
            DmnTableColumnProperty.AllowedValuesTypeRef => DmnNodeChange<DmnOutputClause>.Changed(output with
            {
                OutputValues = UpdateUnary(values, DmnExpressionProperty.TypeRef, Value),
            }),
            DmnTableColumnProperty.AllowedValuesLanguage => DmnNodeChange<DmnOutputClause>.Changed(output with
            {
                OutputValues = UpdateUnary(values, DmnExpressionProperty.ExpressionLanguage, Value),
            }),
            DmnTableColumnProperty.DefaultOutputText => DmnNodeChange<DmnOutputClause>.Changed(output with
            {
                DefaultOutputEntry = UpdateLiteral(defaultOutput, DmnExpressionProperty.Text, Value, removeWhenNull: true),
            }),
            DmnTableColumnProperty.DefaultOutputTypeRef => DmnNodeChange<DmnOutputClause>.Changed(output with
            {
                DefaultOutputEntry = UpdateLiteral(defaultOutput, DmnExpressionProperty.TypeRef, Value, removeWhenNull: false),
            }),
            DmnTableColumnProperty.DefaultOutputLanguage => DmnNodeChange<DmnOutputClause>.Changed(output with
            {
                DefaultOutputEntry = UpdateLiteral(defaultOutput, DmnExpressionProperty.ExpressionLanguage, Value, removeWhenNull: false),
            }),
            _ => DmnNodeChange<DmnOutputClause>.Reject("DMN_PROPERTY_UNSUPPORTED", "This property does not apply to an output column."),
        };
    }

    private static DmnLiteralExpression? UpdateLiteral(
        DmnLiteralExpression? expression,
        DmnExpressionProperty property,
        string? value,
        bool removeWhenNull)
    {
        if (property == DmnExpressionProperty.Text && value is null && removeWhenNull) return null;
        if (expression is null && value is null) return null;
        expression ??= new DmnLiteralExpression();
        return property switch
        {
            DmnExpressionProperty.Text => expression with { Text = value },
            DmnExpressionProperty.TypeRef => expression with { TypeRef = value },
            DmnExpressionProperty.ExpressionLanguage => expression with { ExpressionLanguage = value },
            _ => expression,
        };
    }

    private static DmnUnaryTests? UpdateUnary(DmnUnaryTests? expression, DmnExpressionProperty property, string? value)
    {
        if (property == DmnExpressionProperty.Text && value is null) return null;
        if (expression is null && value is null) return null;
        expression ??= new DmnUnaryTests();
        return property switch
        {
            DmnExpressionProperty.Text => expression with { Text = value },
            DmnExpressionProperty.TypeRef => expression with { TypeRef = value },
            DmnExpressionProperty.ExpressionLanguage => expression with { ExpressionLanguage = value },
            _ => expression,
        };
    }

    private static DmnNodeChange<DmnDecisionTable> UnsupportedTable() =>
        DmnNodeChange<DmnDecisionTable>.Reject("DMN_PROPERTY_UNSUPPORTED", "This property does not apply to an annotation column.");
}
