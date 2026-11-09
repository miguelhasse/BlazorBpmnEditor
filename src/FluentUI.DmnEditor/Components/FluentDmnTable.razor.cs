using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.FluentUI.AspNetCore.Components.Dmn.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Hasseware.FluentUI.AspNetCore.Components.Dmn;

/// <summary>Fluent, loss-aware editing of a decision table through shared Core commands.</summary>
public sealed partial class FluentDmnTable
{
    private DmnSessionGuard? _renderGuard;

    [Inject] private IStringLocalizer<FluentDmnEditorStrings> Localizer { get; set; } = default!;

    /// <summary>The owning editing session.</summary>
    [Parameter, EditorRequired] public DmnEditorSession Session { get; set; } = default!;

    /// <summary>The current immutable table snapshot.</summary>
    [Parameter, EditorRequired] public DmnDecisionTable Table { get; set; } = default!;

    /// <summary>Whether this editor may mutate the session.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>Reports every command outcome.</summary>
    [Parameter] public EventCallback<DmnEditResult> Result { get; set; }

    private bool HasConsistentDimensions => Table.Rules.All(rule =>
        rule.InputEntries.Length == Table.Inputs.Length
        && rule.OutputEntries.Length == Table.Outputs.Length
        && rule.AnnotationEntries.Length == Table.Annotations.Length);

    private int InputCellCount => Math.Max(Table.Inputs.Length, Table.Rules.Select(rule => rule.InputEntries.Length).DefaultIfEmpty().Max());
    private int OutputCellCount => Math.Max(Table.Outputs.Length, Table.Rules.Select(rule => rule.OutputEntries.Length).DefaultIfEmpty().Max());
    private int AnnotationCellCount => Math.Max(Table.Annotations.Length, Table.Rules.Select(rule => rule.AnnotationEntries.Length).DefaultIfEmpty().Max());

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Session);
        ArgumentNullException.ThrowIfNull(Table);
        _renderGuard = Session.CaptureGuard();
    }

    private IEnumerable<FluentDmnFieldSpec> TableFields()
    {
        var table = Table;
        yield return new(FieldKey(table.Handle, "hit-policy"), Text("HitPolicy"), table.HitPolicy,
            value => new DmnSetTablePolicyCommand(table.Handle, value, table.Aggregation));
        yield return new(FieldKey(table.Handle, "aggregation"), Text("Aggregation"), table.Aggregation,
            value => new DmnSetTablePolicyCommand(table.Handle, table.HitPolicy, value));
        yield return TableField(table, DmnTableProperty.PreferredOrientation, Text("PreferredOrientation"), table.PreferredOrientation);
        yield return TableField(table, DmnTableProperty.OutputLabel, Text("OutputLabel"), table.OutputLabel);
        yield return TableField(table, DmnTableProperty.TypeRef, Text("TypeReference"), table.TypeRef);
    }

    private string PolicyHelpText() => Text(Table.HitPolicy switch
    {
        null or "UNIQUE" => "PolicyHelpUnique",
        "FIRST" => "PolicyHelpFirst",
        "PRIORITY" => "PolicyHelpPriority",
        "ANY" => "PolicyHelpAny",
        "COLLECT" => "PolicyHelpCollect",
        "RULE ORDER" => "PolicyHelpRuleOrder",
        "OUTPUT ORDER" => "PolicyHelpOutputOrder",
        _ => "PolicyHelpUnsupported",
    });

    private string AggregationHelpText() => Text(Table.Aggregation switch
    {
        null => "AggregationHelpNone",
        "SUM" => "AggregationHelpSum",
        "COUNT" => "AggregationHelpCount",
        "MIN" => "AggregationHelpMin",
        "MAX" => "AggregationHelpMax",
        _ => "AggregationHelpUnsupported",
    });

    private IEnumerable<FluentDmnFieldSpec> InputFields(DmnInputClause input, int index)
    {
        var label = Text("InputNumber", index + 1);
        yield return ColumnField(input.Handle, DmnTableColumnProperty.Label, Text("FieldOf", Text("Label"), label), input.Label);
        yield return ColumnField(input.Handle, DmnTableColumnProperty.Description, Text("FieldOf", Text("Description"), label), input.Description, multiline: true);
        var imported = input.InputExpression?.ImportedValues is not null;
        yield return ColumnField(input.Handle, DmnTableColumnProperty.InputExpressionText, Text("FieldOf", Text("Expression"), label), input.InputExpression?.Text, multiline: true, isReadOnly: imported);
        yield return ColumnField(input.Handle, DmnTableColumnProperty.InputExpressionTypeRef, Text("FieldOf", Text("TypeReference"), label), input.InputExpression?.TypeRef, isReadOnly: imported);
        yield return ColumnField(input.Handle, DmnTableColumnProperty.InputExpressionLanguage, Text("FieldOf", Text("ExpressionLanguage"), label), input.InputExpression?.ExpressionLanguage, isReadOnly: imported);
        yield return ColumnField(input.Handle, DmnTableColumnProperty.AllowedValuesText, Text("FieldOf", Text("AllowedValues"), label), input.InputValues?.Text, multiline: true);
        yield return ColumnField(input.Handle, DmnTableColumnProperty.AllowedValuesTypeRef, Text("FieldOf", Text("AllowedValuesType"), label), input.InputValues?.TypeRef);
        yield return ColumnField(input.Handle, DmnTableColumnProperty.AllowedValuesLanguage, Text("FieldOf", Text("AllowedValuesLanguage"), label), input.InputValues?.ExpressionLanguage);
    }

    private IEnumerable<FluentDmnFieldSpec> OutputFields(DmnOutputClause output, int index)
    {
        var label = Text("OutputNumber", index + 1);
        yield return ColumnField(output.Handle, DmnTableColumnProperty.Label, Text("FieldOf", Text("Label"), label), output.Label);
        yield return ColumnField(output.Handle, DmnTableColumnProperty.Description, Text("FieldOf", Text("Description"), label), output.Description, multiline: true);
        yield return ColumnField(output.Handle, DmnTableColumnProperty.Name, Text("FieldOf", Text("Name"), label), output.Name);
        yield return ColumnField(output.Handle, DmnTableColumnProperty.TypeRef, Text("FieldOf", Text("TypeReference"), label), output.TypeRef);
        yield return ColumnField(output.Handle, DmnTableColumnProperty.AllowedValuesText, Text("FieldOf", Text("AllowedValues"), label), output.OutputValues?.Text, multiline: true);
        yield return ColumnField(output.Handle, DmnTableColumnProperty.AllowedValuesTypeRef, Text("FieldOf", Text("AllowedValuesType"), label), output.OutputValues?.TypeRef);
        yield return ColumnField(output.Handle, DmnTableColumnProperty.AllowedValuesLanguage, Text("FieldOf", Text("AllowedValuesLanguage"), label), output.OutputValues?.ExpressionLanguage);
        var imported = output.DefaultOutputEntry?.ImportedValues is not null;
        yield return ColumnField(output.Handle, DmnTableColumnProperty.DefaultOutputText, Text("FieldOf", Text("DefaultOutput"), label), output.DefaultOutputEntry?.Text, multiline: true, isReadOnly: imported);
        yield return ColumnField(output.Handle, DmnTableColumnProperty.DefaultOutputTypeRef, Text("FieldOf", Text("DefaultOutputType"), label), output.DefaultOutputEntry?.TypeRef, isReadOnly: imported);
        yield return ColumnField(output.Handle, DmnTableColumnProperty.DefaultOutputLanguage, Text("FieldOf", Text("DefaultOutputLanguage"), label), output.DefaultOutputEntry?.ExpressionLanguage, isReadOnly: imported);
    }

    private IEnumerable<FluentDmnFieldSpec> ExpressionFields(DmnExpression expression, string label)
    {
        var text = expression switch
        {
            DmnLiteralExpression literal => literal.Text,
            DmnUnaryTests unary => unary.Text,
            _ => null,
        };
        var language = expression switch
        {
            DmnLiteralExpression literal => literal.ExpressionLanguage,
            DmnUnaryTests unary => unary.ExpressionLanguage,
            _ => null,
        };
        yield return ExpressionField(expression, DmnExpressionProperty.Text, label, text, multiline: true, canClear: false);
        yield return ExpressionField(expression, DmnExpressionProperty.TypeRef, Text("FieldOf", Text("TypeReference"), label), expression.TypeRef);
        yield return ExpressionField(expression, DmnExpressionProperty.ExpressionLanguage, Text("FieldOf", Text("ExpressionLanguage"), label), language);
    }

    private static FluentDmnFieldSpec TableField(DmnDecisionTable table, DmnTableProperty property, string label, string? value) =>
        new(FieldKey(table.Handle, property.ToString()), label, value,
            updated => new DmnSetTablePropertyCommand(table.Handle, property, updated));

    private FluentDmnFieldSpec ColumnField(
        DmnElementHandle column, DmnTableColumnProperty property, string label, string? value,
        bool multiline = false, bool isReadOnly = false) =>
        new(FieldKey(column, property.ToString()), label, value,
            updated => new DmnSetTableColumnPropertyCommand(Table.Handle, column, property, updated),
            Multiline: multiline, IsReadOnly: isReadOnly);

    private static FluentDmnFieldSpec ExpressionField(
        DmnExpression expression, DmnExpressionProperty property, string label, string? value,
        bool multiline = false, bool canClear = true) =>
        new(FieldKey(expression.Handle, property.ToString()), label, value,
            updated => new DmnSetExpressionPropertyCommand(expression.Handle, property, updated),
            CanClear: canClear, Multiline: multiline);

    private Task AddColumnAsync(DmnTableColumnKind kind)
    {
        var index = kind switch
        {
            DmnTableColumnKind.Input => Table.Inputs.Length,
            DmnTableColumnKind.Output => Table.Outputs.Length,
            _ => Table.Annotations.Length,
        };
        return ExecuteAsync(new DmnAddTableColumnCommand(Table.Handle, kind, index));
    }

    private Task RemoveColumnAsync(DmnTableColumnKind kind, DmnElementHandle column) =>
        ExecuteAsync(new DmnRemoveTableColumnCommand(Table.Handle, kind, column));

    private Task MoveColumnAsync(DmnTableColumnKind kind, DmnElementHandle column, int index) =>
        ExecuteAsync(new DmnMoveTableColumnCommand(Table.Handle, kind, column, index));

    private Task AddRuleAsync() => InsertRuleAsync(Table.Rules.Length);

    private Task InsertRuleAsync(int index) =>
        ExecuteAsync(new DmnAddTableRuleCommand(Table.Handle, index));

    private Task DuplicateRuleAsync(DmnElementHandle rule, int index) =>
        ExecuteAsync(new DmnDuplicateTableRuleCommand(Table.Handle, rule, index));
    private Task RemoveRuleAsync(DmnElementHandle rule) => ExecuteAsync(new DmnRemoveTableRuleCommand(Table.Handle, rule));
    private Task MoveRuleAsync(DmnElementHandle rule, int index) => ExecuteAsync(new DmnMoveTableRuleCommand(Table.Handle, rule, index));

    private async Task ExecuteAsync(IDmnEditCommand command)
    {
        var result = ReadOnly
            ? DmnEditResult.Reject("DMN_READ_ONLY", "The editor is read-only.")
            : _renderGuard is null
                ? DmnEditResult.Reject("DMN_STALE_STATE", "The table view no longer belongs to the current session.")
                : Session.Execute(command, _renderGuard);
        await Result.InvokeAsync(result);
    }

    private static string FieldKey(DmnElementHandle handle, string property) => $"{handle}:{property}";

    private string Text(string key, params object[] arguments) =>
        arguments.Length == 0 ? Localizer[key].Value : Localizer[key, arguments].Value;
}
