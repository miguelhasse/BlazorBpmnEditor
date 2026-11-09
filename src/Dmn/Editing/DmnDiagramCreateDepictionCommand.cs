using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Explicitly depicts an existing semantic element in a chosen diagram.</summary>
/// <remarks>Only the supplied geometry is written; existing diagrams and depictions are not moved.</remarks>
public sealed record DmnDiagramCreateDepictionCommand(
    DmnElementHandle Diagram,
    DmnElementHandle Element,
    DmnDiagramElement Depiction) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var semantic = DiagramCommandSupport.FindSemantic(document, Element);
        if (semantic is null || !DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        var reference = Depiction?.DmnElementRef ?? DiagramCommandSupport.CreateReference(document, diagram, semantic.Id);
        if (!DiagramCommandSupport.RefersTo(reference, semantic.Id, document.Definitions.Namespace))
        {
            return DmnEditResult.Reject("DMN_DRD_ID_REQUIRED", "A depiction requires a valid semantic XML id and model namespace.");
        }

        var export = DmnXmlWriter.Write(document);
        if (!export.Success) return DmnEditResult.Unsafe(export.Diagnostics);
        if (!DiagramReferenceSafety.HasSingleId(export.Bytes!, semantic.Id!))
        {
            return DmnEditResult.Reject("DMN_DRD_AMBIGUOUS_ID", "The depicted semantic XML id must be unique.");
        }

        if (Depiction is not null && !DiagramCommandSupport.ValidDepiction(Depiction))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Depiction geometry must be finite with nonnegative dimensions.");
        }

        DmnDiagramElement updated;
        if (Depiction is DmnShape shape && semantic is DmnDrgElement or DmnTextAnnotation)
        {
            if (shape.IsListedInputData == true && semantic is not DmnInputData
                || (shape.DividerLine is not null || shape.IsCollapsed == true) && semantic is not DmnDecisionService)
            {
                return DmnEditResult.Reject("DMN_DRD_SHAPE_KIND", "The shape's listed-input or divider data does not match the semantic node.");
            }

            updated = shape with { DmnElementRef = reference };
        }
        else if (Depiction is DmnEdge edge && semantic is DmnRequirement or DmnAssociation)
        {
            var (source, target) = DiagramCommandSupport.RelationshipEndpoints(document, semantic);
            var idCounts = DiagramReferenceSafety.CountIds(export.Bytes!);
            if (edge.SourceElement is not null && (source is null
                || !DiagramCommandSupport.ValidEndpoint(diagram, edge.SourceElement, source, document.Definitions.Namespace, idCounts))
                || edge.TargetElement is not null && (target is null
                    || !DiagramCommandSupport.ValidEndpoint(diagram, edge.TargetElement, target, document.Definitions.Namespace, idCounts)))
            {
                return DmnEditResult.Reject("DMN_DRD_EDGE_ENDPOINT", "An edge endpoint is unresolved or does not match the semantic relationship.");
            }

            updated = edge with { DmnElementRef = reference };
        }
        else
        {
            return DmnEditResult.Reject("DMN_DRD_DEPICTION_KIND", "Nodes require shapes and relationships require edges.");
        }

        var candidate = DiagramCommandSupport.ReplaceDiagram(
            document, diagramIndex, diagram with { Elements = diagram.Elements.Add(updated) });
        return DiagramCommandSupport.Commit(document, candidate, checkAddedIds: true);
    }
}
