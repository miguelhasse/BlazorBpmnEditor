using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Inserts an empty rule with one cell per existing clause.</summary>
public sealed record DmnAddTableRuleCommand(DmnElementHandle Table, int Index) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document) =>
        DmnDocumentEdits.ChangeTable(document, Table, table =>
        {
            if (Index < 0 || Index > table.Rules.Length) return DmnTableCollections.Index();
            var rule = new DmnDecisionRule
            {
                InputEntries = table.Inputs.Select(static _ => new DmnUnaryTests { Text = string.Empty }).ToImmutableArray(),
                OutputEntries = table.Outputs.Select(static _ => new DmnLiteralExpression { Text = string.Empty }).ToImmutableArray(),
                AnnotationEntries = table.Annotations.Select(static _ => new DmnRuleAnnotation { Text = string.Empty }).ToImmutableArray(),
            };
            return DmnNodeChange<DmnDecisionTable>.Changed(table with { Rules = table.Rules.Insert(Index, rule) });
        });
}
