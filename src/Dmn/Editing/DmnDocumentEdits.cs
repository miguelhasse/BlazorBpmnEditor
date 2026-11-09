using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DmnDocumentEdits
{
    public static DmnEditResult ChangeDrg<T>(
        DmnDocument document,
        DmnElementHandle handle,
        Func<T, DmnNodeChange<T>> edit)
        where T : DmnDrgElement
    {
        ArgumentNullException.ThrowIfNull(document);
        for (var index = 0; index < document.DrgElements.Length; index++)
        {
            if (document.DrgElements[index] is not T current || current.Handle != handle) continue;
            var change = edit(current);
            if (change.Value is not { } replacement)
            {
                return DmnEditResult.Reject(change.Code ?? "DMN_EDIT_INVALID", change.Message ?? "The edit was refused.");
            }

            if (Equals(current, replacement)) return DmnEditResult.NoChange(document);
            return DmnEditResult.Success(document with { DrgElements = document.DrgElements.SetItem(index, replacement) });
        }

        return NotFound();
    }

    public static DmnEditResult ChangeTable(
        DmnDocument document,
        DmnElementHandle handle,
        Func<DmnDecisionTable, DmnNodeChange<DmnDecisionTable>> edit)
    {
        ArgumentNullException.ThrowIfNull(document);
        for (var index = 0; index < document.DrgElements.Length; index++)
        {
            if (document.DrgElements[index] is not DmnDecision { Logic: DmnDecisionTable table } decision
                || table.Handle != handle) continue;
            var change = edit(table);
            if (change.Value is not { } replacement)
            {
                return DmnEditResult.Reject(change.Code ?? "DMN_EDIT_INVALID", change.Message ?? "The edit was refused.");
            }

            if (Equals(table, replacement)) return DmnEditResult.NoChange(document);
            return DmnEditResult.Success(document with
            {
                DrgElements = document.DrgElements.SetItem(index, decision with { Logic = replacement }),
            });
        }

        return NotFound();
    }

    public static DmnEditResult NotFound() =>
        DmnEditResult.Reject("DMN_ELEMENT_NOT_FOUND", "The requested element does not exist in this document.");
}
