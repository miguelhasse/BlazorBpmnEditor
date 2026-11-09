using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Inserts a table clause and a corresponding empty cell in every existing rule.</summary>
public sealed record DmnAddTableColumnCommand(
    DmnElementHandle Table,
    DmnTableColumnKind Kind,
    int Index) : IDmnEditCommand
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
            var count = Kind switch
            {
                DmnTableColumnKind.Input => table.Inputs.Length,
                DmnTableColumnKind.Output => table.Outputs.Length,
                _ => table.Annotations.Length,
            };
            if (Index < 0 || Index > count) return DmnTableCollections.Index();
            if (Kind == DmnTableColumnKind.Output && table.Aggregation is not null && count != 0)
            {
                return DmnTableCollections.AggregationOutputs();
            }

            return DmnNodeChange<DmnDecisionTable>.Changed(Kind switch
            {
                DmnTableColumnKind.Input => table with
                {
                    Inputs = table.Inputs.Insert(Index, new DmnInputClause
                    {
                        InputExpression = new DmnLiteralExpression { Text = string.Empty },
                    }),
                    Rules = table.Rules.Select(rule => rule with
                    {
                        InputEntries = rule.InputEntries.Insert(Index, new DmnUnaryTests { Text = string.Empty }),
                    }).ToImmutableArray(),
                },
                DmnTableColumnKind.Output => table with
                {
                    Outputs = table.Outputs.Insert(Index, new DmnOutputClause()),
                    Rules = table.Rules.Select(rule => rule with
                    {
                        OutputEntries = rule.OutputEntries.Insert(Index, new DmnLiteralExpression { Text = string.Empty }),
                    }).ToImmutableArray(),
                },
                _ => table with
                {
                    Annotations = table.Annotations.Insert(Index, new DmnAnnotationClause()),
                    Rules = table.Rules.Select(rule => rule with
                    {
                        AnnotationEntries = rule.AnnotationEntries.Insert(Index, new DmnRuleAnnotation { Text = string.Empty }),
                    }).ToImmutableArray(),
                },
            });
        });
    }
}
