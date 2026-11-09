using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Updates supported DRD metadata while retaining all unrelated source content.</summary>
public sealed record DmnDiagramSetElementPropertyCommand(
    DmnElementHandle Element,
    DiagramElementProperty Property,
    string? Value) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Enum.IsDefined(Property))
        {
            return DmnEditResult.Reject("DMN_DRD_PROPERTY_KIND", "The requested metadata property is not supported.");
        }

        var element = DiagramCommandSupport.FindSemantic(document, Element);
        if (element is null) return DiagramCommandSupport.Missing();
        if (Property == DiagramElementProperty.AssociationDirection && Value is not (null or "None" or "One" or "Both"))
        {
            return DmnEditResult.Reject("DMN_DRD_PROPERTY_VALUE", "Association direction must be None, One, or Both.");
        }

        var updated = Change(element);
        if (updated is null)
        {
            return DmnEditResult.Reject("DMN_DRD_PROPERTY_KIND", "The requested property does not apply to this DRD element.");
        }

        if (Equals(element, updated)) return DmnEditResult.NoChange(document);
        var candidate = DiagramCommandSupport.ReplaceSemantic(document, updated);
        return candidate is null ? DiagramCommandSupport.Missing() : DiagramCommandSupport.Commit(document, candidate);
    }

    private DmnElement? Change(DmnElement element)
    {
        if (Property == DiagramElementProperty.Label) return element with { Label = Value };
        if (Property == DiagramElementProperty.Description) return element with { Description = Value };
        if (Property is DiagramElementProperty.VariableName or DiagramElementProperty.VariableType)
        {
            return ChangeVariable(element);
        }

        return (Property, element) switch
        {
            (DiagramElementProperty.Name, DmnDecision item) => item with { Name = Value },
            (DiagramElementProperty.Name, DmnInputData item) => item with { Name = Value },
            (DiagramElementProperty.Name, DmnBusinessKnowledgeModel item) => item with { Name = Value },
            (DiagramElementProperty.Name, DmnKnowledgeSource item) => item with { Name = Value },
            (DiagramElementProperty.Name, DmnDecisionService item) => item with { Name = Value },
            (DiagramElementProperty.KnowledgeSourceType, DmnKnowledgeSource item) => item with { Type = Value },
            (DiagramElementProperty.KnowledgeSourceLocation, DmnKnowledgeSource item) => item with { LocationUri = Value },
            (DiagramElementProperty.AnnotationText, DmnTextAnnotation item) => item with { Text = Value },
            (DiagramElementProperty.AnnotationFormat, DmnTextAnnotation item) => item with { TextFormat = Value },
            (DiagramElementProperty.AssociationDirection, DmnAssociation item) => item with { AssociationDirection = Value },
            _ => null,
        };
    }

    private DmnElement? ChangeVariable(DmnElement element)
    {
        var variable = element switch
        {
            DmnDecision item => item.Variable,
            DmnInputData item => item.Variable,
            DmnBusinessKnowledgeModel item => item.Variable,
            DmnDecisionService item => item.Variable,
            _ => null,
        };
        if (element is not (DmnDecision or DmnInputData or DmnBusinessKnowledgeModel or DmnDecisionService)) return null;
        if (variable is null && Value is null) return element;
        variable ??= new DmnInformationItem();
        var updated = Property == DiagramElementProperty.VariableName
            ? variable with { Name = Value }
            : variable with { TypeRef = Value };
        return element switch
        {
            DmnDecision item => item with { Variable = updated },
            DmnInputData item => item with { Variable = updated },
            DmnBusinessKnowledgeModel item => item with { Variable = updated },
            DmnDecisionService item => item with { Variable = updated },
            _ => null,
        };
    }
}
