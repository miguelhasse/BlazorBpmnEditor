using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Explicitly removes a clause and its corresponding rule cells.</summary>
public sealed record DmnRemoveTableColumnCommand(
    DmnElementHandle Table,
    DmnTableColumnKind Kind,
    DmnElementHandle Column) : IDmnEditCommand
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
            var index = Kind switch
            {
                DmnTableColumnKind.Input => DmnTableCollections.IndexOf(table.Inputs, Column),
                DmnTableColumnKind.Output => DmnTableCollections.IndexOf(table.Outputs, Column),
                _ => DmnTableCollections.IndexOf(table.Annotations, Column),
            };
            if (index < 0) return DmnTableCollections.Missing();
            if (Kind == DmnTableColumnKind.Input && table.Inputs[index].InputExpression?.ImportedValues is not null)
            {
                return DmnTableCollections.ReadOnly();
            }

            if (Kind == DmnTableColumnKind.Output)
            {
                if (table.Outputs[index].DefaultOutputEntry?.ImportedValues is not null
                    || table.Rules.Any(rule => rule.OutputEntries[index].ImportedValues is not null))
                {
                    return DmnTableCollections.ReadOnly();
                }

                if (table.Aggregation is not null && table.Outputs.Length != 2)
                {
                    return DmnTableCollections.AggregationOutputs();
                }
            }

            return DmnNodeChange<DmnDecisionTable>.Changed(Kind switch
            {
                DmnTableColumnKind.Input => table with
                {
                    Inputs = table.Inputs.RemoveAt(index),
                    Rules = table.Rules.Select(rule => rule with { InputEntries = rule.InputEntries.RemoveAt(index) }).ToImmutableArray(),
                },
                DmnTableColumnKind.Output => table with
                {
                    Outputs = table.Outputs.RemoveAt(index),
                    Rules = table.Rules.Select(rule => rule with { OutputEntries = rule.OutputEntries.RemoveAt(index) }).ToImmutableArray(),
                },
                _ => table with
                {
                    Annotations = table.Annotations.RemoveAt(index),
                    Rules = table.Rules.Select(rule => rule with { AnnotationEntries = rule.AnnotationEntries.RemoveAt(index) }).ToImmutableArray(),
                },
            });
        });
    }
}
