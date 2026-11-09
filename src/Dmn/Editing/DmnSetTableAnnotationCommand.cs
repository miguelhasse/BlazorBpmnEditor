using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Sets the exact text of an existing annotation cell.</summary>
public sealed record DmnSetTableAnnotationCommand(
    DmnElementHandle Table,
    DmnElementHandle Annotation,
    string? Text) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document) =>
        DmnDocumentEdits.ChangeTable(document, Table, table =>
        {
            for (var ruleIndex = 0; ruleIndex < table.Rules.Length; ruleIndex++)
            {
                var rule = table.Rules[ruleIndex];
                for (var entryIndex = 0; entryIndex < rule.AnnotationEntries.Length; entryIndex++)
                {
                    var entry = rule.AnnotationEntries[entryIndex];
                    if (entry.Handle != Annotation) continue;
                    if (entry.Text == Text) return DmnNodeChange<DmnDecisionTable>.Changed(table);
                    var updated = rule with { AnnotationEntries = rule.AnnotationEntries.SetItem(entryIndex, entry with { Text = Text }) };
                    return DmnNodeChange<DmnDecisionTable>.Changed(table with { Rules = table.Rules.SetItem(ruleIndex, updated) });
                }
            }

            return DmnNodeChange<DmnDecisionTable>.Reject("DMN_ELEMENT_NOT_FOUND", "The annotation cell does not exist.");
        });
}
