using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Explicitly creates, removes, or replaces supported decision logic.</summary>
/// <param name="Decision">The decision's transient handle.</param>
/// <param name="Kind">The requested supported form.</param>
/// <param name="ReplaceExisting">Explicitly permits removal of an existing supported form.</param>
public sealed record DmnSetDecisionLogicCommand(
    DmnElementHandle Decision,
    DmnDecisionLogicKind Kind,
    bool ReplaceExisting = false) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        if (!Enum.IsDefined(Kind))
        {
            return DmnEditResult.Reject("DMN_LOGIC_UNKNOWN", "The requested decision logic is not supported.");
        }

        return DmnDocumentEdits.ChangeDrg<DmnDecision>(document, Decision, decision =>
        {
            var current = decision.Logic;
            if (current is DmnOpaqueExpression or DmnLiteralExpression { ImportedValues: not null })
            {
                return DmnNodeChange<DmnDecision>.Reject("DMN_LOGIC_READ_ONLY", "Unsupported or imported decision logic is read-only.");
            }

            if (current is null && Kind == DmnDecisionLogicKind.None
                || current is DmnLiteralExpression && Kind == DmnDecisionLogicKind.LiteralExpression
                || current is DmnDecisionTable && Kind == DmnDecisionLogicKind.DecisionTable)
            {
                return DmnNodeChange<DmnDecision>.Changed(decision);
            }

            if (current is not null && !ReplaceExisting)
            {
                return DmnNodeChange<DmnDecision>.Reject("DMN_LOGIC_EXISTS", "Replacing existing decision logic requires an explicit request.");
            }

            if (current is DmnDecisionTable table && DmnTableSafety.ContainsImportedValues(table))
            {
                return DmnNodeChange<DmnDecision>.Reject("DMN_LOGIC_READ_ONLY", "A table containing imported values cannot be discarded.");
            }

            DmnExpression? replacement = Kind switch
            {
                DmnDecisionLogicKind.None => null,
                DmnDecisionLogicKind.LiteralExpression => new DmnLiteralExpression { Text = string.Empty },
                DmnDecisionLogicKind.DecisionTable => new DmnDecisionTable { Outputs = [new DmnOutputClause()] },
                _ => throw new InvalidOperationException("The requested decision logic was not validated."),
            };
            return DmnNodeChange<DmnDecision>.Changed(decision with { Logic = replacement });
        });
    }
}
