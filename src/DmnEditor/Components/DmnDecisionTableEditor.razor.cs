using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Native controls for an existing decision table, backed by shared DMN commands.</summary>
public sealed partial class DmnDecisionTableEditor : ComponentBase
{
    private DmnSessionGuard _renderGuard = default!;
    private DmnEditorLocalizer _localizer = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    /// <summary>The host-owned editing session.</summary>
    [Parameter, EditorRequired]
    public DmnEditorSession Session { get; set; } = default!;

    /// <summary>The current immutable table snapshot.</summary>
    [Parameter, EditorRequired]
    public DmnDecisionTable Table { get; set; } = default!;

    /// <summary>Prevents modifications.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Receives every command outcome, including refusals and export notices.</summary>
    [Parameter]
    public EventCallback<DmnEditResult> OperationCompleted { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Session);
        ArgumentNullException.ThrowIfNull(Table);
        _localizer ??= new DmnEditorLocalizer(Services);
        try
        {
            _renderGuard = Session.CaptureGuard();
        }
        catch (ObjectDisposedException) when (Session.State.IsDisposed)
        {
            return;
        }
    }

    private string Text(string key, params object[] arguments) => _localizer.Text(key, arguments);

    private string PolicyHelpText() => Text(Table.HitPolicy switch
    {
        null or "UNIQUE" => "Table.PolicyHelp.Unique",
        "FIRST" => "Table.PolicyHelp.First",
        "PRIORITY" => "Table.PolicyHelp.Priority",
        "ANY" => "Table.PolicyHelp.Any",
        "COLLECT" => "Table.PolicyHelp.Collect",
        "RULE ORDER" => "Table.PolicyHelp.RuleOrder",
        "OUTPUT ORDER" => "Table.PolicyHelp.OutputOrder",
        _ => "Table.PolicyHelp.Unsupported",
    });

    private string AggregationHelpText() => Text(Table.Aggregation switch
    {
        null => "Table.AggregationHelp.None",
        "SUM" => "Table.AggregationHelp.Sum",
        "COUNT" => "Table.AggregationHelp.Count",
        "MIN" => "Table.AggregationHelp.Min",
        "MAX" => "Table.AggregationHelp.Max",
        _ => "Table.AggregationHelp.Unsupported",
    });

    private bool HasExtraCells(DmnDecisionRule rule) =>
        rule.InputEntries.Length > Table.Inputs.Length
        || rule.OutputEntries.Length > Table.Outputs.Length
        || rule.AnnotationEntries.Length > Table.Annotations.Length;

    private async Task ExecuteAsync(IDmnEditCommand command, DmnSessionGuard guard)
    {
        var result = ReadOnly
            ? DmnEditResult.Reject("DMN_READ_ONLY", Text("Editor.ReadOnly"))
            : Session.Execute(command, guard);
        await OperationCompleted.InvokeAsync(result);
    }

    private async Task ExecuteFieldAsync(DmnEditorFieldChange change, IDmnEditCommand command)
    {
        var result = change.IsStale || !ReferenceEquals(change.Session, Session)
            ? DmnEditResult.Reject("DMN_STALE_STATE", Text("Editor.StaleOperation"))
            : ReadOnly
                ? DmnEditResult.Reject("DMN_READ_ONLY", Text("Editor.ReadOnly"))
                : Session.Execute(command, change.Guard);
        await OperationCompleted.InvokeAsync(result);
    }

    private Task SetPolicyAsync(DmnEditorFieldChange change, bool policy) =>
        ExecuteFieldAsync(change, new DmnSetTablePolicyCommand(
            Table.Handle,
            policy ? Optional(change.Value) : Table.HitPolicy,
            policy ? Table.Aggregation : Optional(change.Value)));

    private Task SetTablePropertyAsync(DmnEditorFieldChange change, DmnTableProperty property) =>
        ExecuteFieldAsync(change, new DmnSetTablePropertyCommand(Table.Handle, property, Optional(change.Value)));

    private Task SetColumnAsync(
        DmnEditorFieldChange change,
        DmnElementHandle column,
        DmnTableColumnProperty property,
        bool optional = true) =>
        ExecuteFieldAsync(change, new DmnSetTableColumnPropertyCommand(
            Table.Handle, column, property, optional ? Optional(change.Value) : change.Value));

    private Task SetExpressionAsync(DmnEditorFieldChange change, DmnElementHandle expression, DmnExpressionProperty property) =>
        ExecuteFieldAsync(change, new DmnSetExpressionPropertyCommand(
            expression, property, property == DmnExpressionProperty.Text ? change.Value : Optional(change.Value)));

    private Task SetAnnotationAsync(DmnEditorFieldChange change, DmnElementHandle entry) =>
        ExecuteFieldAsync(change, new DmnSetTableAnnotationCommand(Table.Handle, entry, change.Value));

    private Task AddColumnAsync(DmnTableColumnKind kind, int index) =>
        ExecuteAsync(new DmnAddTableColumnCommand(Table.Handle, kind, index), _renderGuard);

    private Task RemoveColumnAsync(DmnTableColumnKind kind, DmnElementHandle column) =>
        ExecuteAsync(new DmnRemoveTableColumnCommand(Table.Handle, kind, column), _renderGuard);

    private Task MoveColumnAsync(DmnTableColumnKind kind, DmnElementHandle column, int index) =>
        ExecuteAsync(new DmnMoveTableColumnCommand(Table.Handle, kind, column, index), _renderGuard);

    private Task AddRuleAsync() => InsertRuleAsync(Table.Rules.Length);

    private Task InsertRuleAsync(int index) =>
        ExecuteAsync(new DmnAddTableRuleCommand(Table.Handle, index), _renderGuard);

    private Task RemoveRuleAsync(DmnElementHandle rule) =>
        ExecuteAsync(new DmnRemoveTableRuleCommand(Table.Handle, rule), _renderGuard);

    private Task DuplicateRuleAsync(DmnElementHandle rule, int index) =>
        ExecuteAsync(new DmnDuplicateTableRuleCommand(Table.Handle, rule, index), _renderGuard);

    private Task MoveRuleAsync(DmnElementHandle rule, int index) =>
        ExecuteAsync(new DmnMoveTableRuleCommand(Table.Handle, rule, index), _renderGuard);

    private static string? Optional(string? value) => string.IsNullOrEmpty(value) ? null : value;
}
