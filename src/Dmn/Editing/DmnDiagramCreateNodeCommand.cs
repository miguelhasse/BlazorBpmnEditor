using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Adds an explicitly supplied DRD node or artifact, optionally with one depiction.</summary>
/// <param name="Element">A new decision, input, business knowledge model, knowledge source, service, or annotation.</param>
/// <param name="Diagram">The destination diagram when a shape is supplied.</param>
/// <param name="Shape">Explicit shape and optional geometry; its semantic reference is filled when absent.</param>
public sealed record DmnDiagramCreateNodeCommand(
    DmnElement Element,
    DmnElementHandle? Diagram = null,
    DmnShape? Shape = null) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (Element is not (DmnDecision or DmnInputData or DmnBusinessKnowledgeModel
            or DmnKnowledgeSource or DmnDecisionService or DmnTextAnnotation))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_NODE", "The supplied element is not an authorable DRD node or artifact.");
        }

        if ((Diagram is null) != (Shape is null))
        {
            return DmnEditResult.Reject("DMN_DRD_DIAGRAM_REQUIRED", "A shape and its destination diagram must be supplied together.");
        }

        if (Element is DmnDrgElement node && (node.Requirements.IsDefault || !node.Requirements.IsEmpty)
            || Element is DmnDecisionService service && (service.OutputDecisions.IsDefault || !service.OutputDecisions.IsEmpty
                || service.EncapsulatedDecisions.IsDefault || !service.EncapsulatedDecisions.IsEmpty
                || service.InputDecisions.IsDefault || !service.InputDecisions.IsEmpty
                || service.InputData.IsDefault || !service.InputData.IsEmpty))
        {
            return DmnEditResult.Reject("DMN_DRD_NODE_NOT_EMPTY", "Create the node before adding requirements or service members.");
        }

        var candidate = Element is DmnDrgElement drg
            ? document with { DrgElements = document.DrgElements.Add(drg) }
            : document with { Artifacts = document.Artifacts.Add((DmnArtifact)Element) };
        if (Shape is null) return DiagramCommandSupport.Commit(document, candidate, checkAddedIds: true);
        if (!DiagramCommandSupport.TryDiagram(candidate, Diagram!.Value, out var diagram, out var index))
        {
            return DiagramCommandSupport.Missing();
        }

        if (!DiagramCommandSupport.ValidDepiction(Shape))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Shape geometry must be finite with nonnegative dimensions.");
        }

        if (Shape.IsListedInputData == true && Element is not DmnInputData
            || (Shape.DividerLine is not null || Shape.IsCollapsed == true) && Element is not DmnDecisionService)
        {
            return DmnEditResult.Reject("DMN_DRD_SHAPE_KIND", "The shape's listed-input or divider data does not match the semantic node.");
        }

        var reference = Shape.DmnElementRef ?? DiagramCommandSupport.CreateReference(candidate, diagram, Element.Id);
        if (!DiagramCommandSupport.RefersTo(reference, Element.Id, candidate.Definitions.Namespace))
        {
            return DmnEditResult.Reject("DMN_DRD_ID_REQUIRED", "A depiction requires a valid semantic XML id and model namespace.");
        }

        var shape = Shape with { DmnElementRef = reference };
        candidate = DiagramCommandSupport.ReplaceDiagram(candidate, index, diagram with { Elements = diagram.Elements.Add(shape) });
        return DiagramCommandSupport.Commit(document, candidate, checkAddedIds: true);
    }
}
