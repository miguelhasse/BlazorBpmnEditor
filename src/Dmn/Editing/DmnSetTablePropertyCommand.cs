using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes decision-table metadata without converting its rule layout.</summary>
public sealed record DmnSetTablePropertyCommand(
    DmnElementHandle Table,
    DmnTableProperty Property,
    string? Value) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        if (!Enum.IsDefined(Property))
        {
            return DmnEditResult.Reject("DMN_PROPERTY_UNKNOWN", "The table property is not supported.");
        }

        if (Property == DmnTableProperty.PreferredOrientation
            && Value is not null and not "Rule-as-Row" and not "Rule-as-Column" and not "CrossTable")
        {
            return DmnEditResult.Reject("DMN_ORIENTATION_INVALID", "The requested decision-table orientation is not a DMN 1.6 orientation.");
        }

        return DmnDocumentEdits.ChangeTable(document, Table, table =>
            DmnNodeChange<DmnDecisionTable>.Changed(Property switch
            {
                DmnTableProperty.PreferredOrientation => table with { PreferredOrientation = Value },
                DmnTableProperty.OutputLabel => table with { OutputLabel = Value },
                DmnTableProperty.TypeRef => table with { TypeRef = Value },
                _ => table,
            }));
    }
}
