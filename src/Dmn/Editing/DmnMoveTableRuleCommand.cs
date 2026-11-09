using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Moves a complete rule to a zero-based final position.</summary>
public sealed record DmnMoveTableRuleCommand(DmnElementHandle Table, DmnElementHandle Rule, int NewIndex) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document) =>
        DmnDocumentEdits.ChangeTable(document, Table, table =>
        {
            var index = DmnTableCollections.IndexOf(table.Rules, Rule);
            if (index < 0) return DmnTableCollections.Missing();
            if (NewIndex < 0 || NewIndex >= table.Rules.Length) return DmnTableCollections.Index();
            if (index == NewIndex) return DmnNodeChange<DmnDecisionTable>.Changed(table);
            return DmnNodeChange<DmnDecisionTable>.Changed(table with { Rules = DmnTableCollections.Move(table.Rules, index, NewIndex) });
        });
}
