using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The logic of the drill-down view that takes the canvas region while a decision's logic is open:
/// the breadcrumb back to the DRD, and the decision table, literal expression or preserved logic.
/// A UI kit supplies the markup and its table editor.
/// </summary>
public abstract class DmnLogicViewBase : DmnEditorComponentBase
{
    /// <summary>The decision whose logic is open, or null when the DRD is shown.</summary>
    protected DmnDecision? Decision => Context.DrilledDecision;

    /// <summary>The open decision table, when the logic is one.</summary>
    protected DmnDecisionTable? Table => Decision?.Logic as DmnDecisionTable;

    /// <summary>The open literal expression, when the logic is one.</summary>
    protected DmnLiteralExpression? Literal => Decision?.Logic as DmnLiteralExpression;

    /// <summary>Whether the open literal expression carries preserved imported values and cannot be edited.</summary>
    protected bool IsLiteralImported => Literal?.ImportedValues is not null;

    /// <summary>The source of logic the editor preserves but cannot edit.</summary>
    protected string? OpaqueSource => Decision?.Logic is DmnOpaqueExpression opaque ? opaque.SourceXml : null;

    /// <summary>The display name of the open decision.</summary>
    protected string DecisionName => Decision is { } decision
        ? decision.Name is { Length: > 0 } name ? name : decision.Id ?? Text("Properties.Unnamed", Text("Diagram.Decision"))
        : string.Empty;

    /// <summary>The accessible name of the logic region.</summary>
    protected string RegionLabel => Text("Logic.Region", DecisionName);

    /// <summary>The accessible name of the breadcrumb navigation.</summary>
    protected string BreadcrumbLabel => Text("Logic.Breadcrumb");

    /// <summary>The breadcrumb text of the DRD.</summary>
    protected string DrdLabel => Text("Logic.Drd");

    /// <summary>The accessible name of the back command.</summary>
    protected string BackLabel => Text("Logic.Back");

    /// <summary>The kind of logic on show, localized.</summary>
    protected string LogicLabel => Decision?.Logic switch
    {
        DmnDecisionTable => Text("Logic.Table"),
        DmnLiteralExpression => Text("Logic.Literal"),
        null => Text("Logic.None"),
        _ => Text("Logic.Label"),
    };

    /// <summary>The editable properties of the open literal expression.</summary>
    protected IReadOnlyList<DmnPropertyField> LiteralFields => Literal is { } literal
        ?
        [
            Field(literal, DmnExpressionProperty.Text, "Logic.Text", literal.Text, false, true),
            Field(literal, DmnExpressionProperty.TypeRef, "Logic.Type", literal.TypeRef, true, false),
            Field(literal, DmnExpressionProperty.ExpressionLanguage, "Logic.Language", literal.ExpressionLanguage, true, false),
        ]
        : [];

    /// <summary>Whether a field of the literal expression can be edited.</summary>
    protected bool CanEditLiteral => !IsReadOnly && !IsLiteralImported;

    /// <summary>Returns to the DRD and puts focus back on the canvas.</summary>
    protected void Back() => Context.CloseLogic();


    /// <summary>Applies a literal-expression field against the state its draft began from.</summary>
    /// <param name="field">The field.</param>
    /// <param name="value">The new value.</param>
    /// <param name="guard">The session state the draft began from.</param>
    /// <returns>The edit outcome.</returns>
    /// <param name="isStale">Whether the field saw the editor change while the draft was open.</param>
    protected async Task<DmnEditResult> ApplyAsync(DmnPropertyField field, string? value, DmnSessionGuard? guard, bool isStale = false)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.Command is not { } command || !CanEditLiteral)
        {
            var refused = DmnEditResult.Reject("DMN_READ_ONLY", Text("Editor.ReadOnly"));
            await Context.ReportAsync(refused);
            return refused;
        }

        if (isStale)
        {
            var stale = DmnEditResult.Reject("DMN_STALE_STATE", Text("Editor.StaleOperation"));
            await Context.ReportAsync(stale);
            return stale;
        }

        return await Context.ExecuteAsync(command(field.CanClear && string.IsNullOrEmpty(value) ? null : value), guard);
    }

    /// <summary>Records the outcome of an edit a nested editor applied itself.</summary>
    /// <param name="result">The outcome.</param>
    /// <returns>A task that completes once a refusal has been reported.</returns>
    protected Task ReportAsync(DmnEditResult result) => Context.ReportAsync(result);

    private DmnPropertyField Field(DmnLiteralExpression literal, DmnExpressionProperty property, string label, string? value, bool canClear, bool multiline) =>
        new($"{literal.Handle}:{property}", Text(label), value,
            IsLiteralImported ? null : updated => new DmnSetExpressionPropertyCommand(literal.Handle, property, updated),
            CanClear: canClear, Multiline: multiline);
}
