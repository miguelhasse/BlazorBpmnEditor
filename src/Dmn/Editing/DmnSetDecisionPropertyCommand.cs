using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes one decision metadata value without replacing its logic or requirements.</summary>
public sealed record DmnSetDecisionPropertyCommand(
    DmnElementHandle Decision,
    DmnDecisionProperty Property,
    string? Value) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        if (!Enum.IsDefined(Property))
        {
            return DmnEditResult.Reject("DMN_PROPERTY_UNKNOWN", "The decision property is not supported.");
        }

        return DmnDocumentEdits.ChangeDrg<DmnDecision>(document, Decision, decision =>
        {
            var variable = decision.Variable;
            var replacement = Property switch
            {
                DmnDecisionProperty.Name => decision with { Name = Value },
                DmnDecisionProperty.Label => decision with { Label = Value },
                DmnDecisionProperty.Description => decision with { Description = Value },
                DmnDecisionProperty.Question => decision with { Question = Value },
                DmnDecisionProperty.AllowedAnswers => decision with { AllowedAnswers = Value },
                DmnDecisionProperty.VariableName when variable is not null => decision with { Variable = variable with { Name = Value } },
                DmnDecisionProperty.VariableType when variable is not null => decision with { Variable = variable with { TypeRef = Value } },
                DmnDecisionProperty.VariableName when Value is not null => decision with { Variable = new DmnInformationItem { Name = Value } },
                DmnDecisionProperty.VariableType when Value is not null => decision with { Variable = new DmnInformationItem { TypeRef = Value } },
                _ => decision,
            };
            return DmnNodeChange<DmnDecision>.Changed(replacement);
        });
    }
}
