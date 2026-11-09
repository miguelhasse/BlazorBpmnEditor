using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes the hit policy and optional collect aggregation together.</summary>
/// <remarks>Null hit policy retains the DMN default; aggregation requires COLLECT and one output.</remarks>
public sealed record DmnSetTablePolicyCommand(
    DmnElementHandle Table,
    string? HitPolicy,
    string? Aggregation) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        if (HitPolicy is not null and not "UNIQUE" and not "FIRST" and not "PRIORITY" and not "ANY"
            and not "COLLECT" and not "RULE ORDER" and not "OUTPUT ORDER")
        {
            return DmnEditResult.Reject("DMN_HIT_POLICY_INVALID", "The requested hit policy is not a DMN 1.6 hit policy.");
        }

        if (Aggregation is not null and not "SUM" and not "COUNT" and not "MIN" and not "MAX")
        {
            return DmnEditResult.Reject("DMN_AGGREGATION_INVALID", "The requested collect aggregation is not supported.");
        }

        if (Aggregation is not null && HitPolicy != "COLLECT")
        {
            return DmnEditResult.Reject("DMN_AGGREGATION_POLICY", "An aggregation requires the COLLECT hit policy.");
        }

        return DmnDocumentEdits.ChangeTable(document, Table, table =>
        {
            if (Aggregation is not null && table.Outputs.Length != 1)
            {
                return DmnNodeChange<DmnDecisionTable>.Reject(
                    "DMN_AGGREGATION_OUTPUTS",
                    "A collect aggregation requires exactly one output column.");
            }

            return DmnNodeChange<DmnDecisionTable>.Changed(table with { HitPolicy = HitPolicy, Aggregation = Aggregation });
        });
    }
}
