using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes one input-data metadata value without replacing its requirements.</summary>
public sealed record DmnSetInputDataPropertyCommand(
    DmnElementHandle InputData,
    DmnInputDataProperty Property,
    string? Value) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        if (!Enum.IsDefined(Property))
        {
            return DmnEditResult.Reject("DMN_PROPERTY_UNKNOWN", "The input-data property is not supported.");
        }

        return DmnDocumentEdits.ChangeDrg<DmnInputData>(document, InputData, input =>
        {
            var variable = input.Variable;
            var replacement = Property switch
            {
                DmnInputDataProperty.Name => input with { Name = Value },
                DmnInputDataProperty.Label => input with { Label = Value },
                DmnInputDataProperty.Description => input with { Description = Value },
                DmnInputDataProperty.VariableName when variable is not null => input with { Variable = variable with { Name = Value } },
                DmnInputDataProperty.VariableType when variable is not null => input with { Variable = variable with { TypeRef = Value } },
                DmnInputDataProperty.VariableName when Value is not null => input with { Variable = new DmnInformationItem { Name = Value } },
                DmnInputDataProperty.VariableType when Value is not null => input with { Variable = new DmnInformationItem { TypeRef = Value } },
                _ => input,
            };
            return DmnNodeChange<DmnInputData>.Changed(replacement);
        });
    }
}
