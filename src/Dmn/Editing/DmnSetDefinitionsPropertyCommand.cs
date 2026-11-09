using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes document metadata without rewriting its namespace or references.</summary>
public sealed record DmnSetDefinitionsPropertyCommand(
    DmnDefinitionsProperty Property,
    string? Value) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Enum.IsDefined(Property))
        {
            return DmnEditResult.Reject("DMN_PROPERTY_UNKNOWN", "The definitions property is not supported.");
        }

        var definitions = document.Definitions;
        var replacement = Property switch
        {
            DmnDefinitionsProperty.Name => definitions with { Name = Value },
            DmnDefinitionsProperty.Label => definitions with { Label = Value },
            DmnDefinitionsProperty.Description => definitions with { Description = Value },
            DmnDefinitionsProperty.ExpressionLanguage => definitions with { ExpressionLanguage = Value },
            DmnDefinitionsProperty.TypeLanguage => definitions with { TypeLanguage = Value },
            _ => definitions,
        };
        return replacement == definitions
            ? DmnEditResult.NoChange(document)
            : DmnEditResult.Success(document with { Definitions = replacement });
    }
}
