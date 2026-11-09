using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Explicitly removes a rule without discarding imported expression alternatives.</summary>
public sealed record DmnRemoveTableRuleCommand(DmnElementHandle Table, DmnElementHandle Rule) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document) =>
        DmnDocumentEdits.ChangeTable(document, Table, table =>
        {
            var index = DmnTableCollections.IndexOf(table.Rules, Rule);
            if (index < 0) return DmnTableCollections.Missing();
            if (table.Rules[index].OutputEntries.Any(expression => expression.ImportedValues is not null))
            {
                return DmnTableCollections.ReadOnly();
            }

            return DmnNodeChange<DmnDecisionTable>.Changed(table with { Rules = table.Rules.RemoveAt(index) });
        });
}
