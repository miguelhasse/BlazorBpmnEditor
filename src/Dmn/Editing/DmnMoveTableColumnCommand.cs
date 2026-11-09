using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Moves a clause and every corresponding rule cell to a zero-based final position.</summary>
public sealed record DmnMoveTableColumnCommand(
    DmnElementHandle Table,
    DmnTableColumnKind Kind,
    DmnElementHandle Column,
    int NewIndex) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        if (!Enum.IsDefined(Kind))
        {
            return DmnEditResult.Reject("DMN_COLUMN_KIND_UNKNOWN", "The table column kind is not supported.");
        }

        return DmnDocumentEdits.ChangeTable(document, Table, table =>
        {
            if (!DmnTableSafety.HasConsistentDimensions(table)) return DmnTableCollections.Dimensions();
            var (index, count) = Kind switch
            {
                DmnTableColumnKind.Input => (DmnTableCollections.IndexOf(table.Inputs, Column), table.Inputs.Length),
                DmnTableColumnKind.Output => (DmnTableCollections.IndexOf(table.Outputs, Column), table.Outputs.Length),
                _ => (DmnTableCollections.IndexOf(table.Annotations, Column), table.Annotations.Length),
            };
            if (index < 0) return DmnTableCollections.Missing();
            if (NewIndex < 0 || NewIndex >= count) return DmnTableCollections.Index();
            if (index == NewIndex) return DmnNodeChange<DmnDecisionTable>.Changed(table);

            return DmnNodeChange<DmnDecisionTable>.Changed(Kind switch
            {
                DmnTableColumnKind.Input => table with
                {
                    Inputs = DmnTableCollections.Move(table.Inputs, index, NewIndex),
                    Rules = table.Rules.Select(rule => rule with
                    {
                        InputEntries = DmnTableCollections.Move(rule.InputEntries, index, NewIndex),
                    }).ToImmutableArray(),
                },
                DmnTableColumnKind.Output => table with
                {
                    Outputs = DmnTableCollections.Move(table.Outputs, index, NewIndex),
                    Rules = table.Rules.Select(rule => rule with
                    {
                        OutputEntries = DmnTableCollections.Move(rule.OutputEntries, index, NewIndex),
                    }).ToImmutableArray(),
                },
                _ => table with
                {
                    Annotations = DmnTableCollections.Move(table.Annotations, index, NewIndex),
                    Rules = table.Rules.Select(rule => rule with
                    {
                        AnnotationEntries = DmnTableCollections.Move(rule.AnnotationEntries, index, NewIndex),
                    }).ToImmutableArray(),
                },
            });
        });
    }
}
