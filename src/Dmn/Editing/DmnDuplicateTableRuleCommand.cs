using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Duplicates a rule and its supported cell content with new transient and XML identities.</summary>
public sealed record DmnDuplicateTableRuleCommand(
    DmnElementHandle Table,
    DmnElementHandle Rule,
    int Index) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document) =>
        DmnDocumentEdits.ChangeTable(document, Table, table =>
        {
            if (!DmnTableSafety.HasConsistentDimensions(table))
            {
                return DmnTableCollections.Dimensions();
            }

            var sourceIndex = DmnTableCollections.IndexOf(table.Rules, Rule);
            if (sourceIndex < 0)
            {
                return DmnTableCollections.Missing();
            }

            if (Index < 0 || Index > table.Rules.Length)
            {
                return DmnTableCollections.Index();
            }

            var source = table.Rules[sourceIndex];
            if (source.OutputEntries.Any(expression => expression.ImportedValues is not null))
            {
                return DmnTableCollections.ReadOnly();
            }

            var duplicate = source with
            {
                Handle = DmnElementHandle.Create(),
                SourceIdentity = null,
                SourceHandle = null,
                Id = null,
                InputEntries = source.InputEntries.Select(CloneInputEntry).ToImmutableArray(),
                OutputEntries = source.OutputEntries.Select(CloneOutputEntry).ToImmutableArray(),
                AnnotationEntries = source.AnnotationEntries.Select(CloneAnnotationEntry).ToImmutableArray(),
            };

            return DmnNodeChange<DmnDecisionTable>.Changed(table with { Rules = table.Rules.Insert(Index, duplicate) });
        });

    private static DmnUnaryTests CloneInputEntry(DmnUnaryTests entry) =>
        entry with
        {
            Handle = DmnElementHandle.Create(),
            SourceIdentity = null,
            SourceHandle = null,
            Id = null,
        };

    private static DmnLiteralExpression CloneOutputEntry(DmnLiteralExpression entry) =>
        entry with
        {
            Handle = DmnElementHandle.Create(),
            SourceIdentity = null,
            SourceHandle = null,
            Id = null,
        };

    private static DmnRuleAnnotation CloneAnnotationEntry(DmnRuleAnnotation entry) =>
        entry with
        {
            Handle = DmnElementHandle.Create(),
            SourceIdentity = null,
            SourceHandle = null,
        };
}
