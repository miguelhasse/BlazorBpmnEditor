using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Explicitly adds a diagram without generating an XML id, shapes, or layout.</summary>
public sealed record DmnDiagramCreateCommand(DmnDiagramModel Diagram) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (Diagram is null) return DmnEditResult.Reject("DMN_DRD_INVALID", "A diagram is required.");
        if (Diagram.Elements.IsDefault || !Diagram.Elements.IsEmpty)
        {
            return DmnEditResult.Reject("DMN_DRD_DIAGRAM_NOT_EMPTY", "Create the diagram before adding explicit depictions.");
        }

        if (!DiagramCommandSupport.ValidSize(Diagram.Size)
            || Diagram.Resolution is { } resolution && !DiagramCommandSupport.ValidExtent(resolution))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Diagram dimensions and resolution must be finite and nonnegative.");
        }

        var interchange = document.DiagramInterchange ?? new DmnDiagramInterchange();
        if (interchange.Diagrams.IsDefault)
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID", "The diagram collection is not initialized.");
        }

        return DiagramCommandSupport.Commit(document, document with
        {
            DiagramInterchange = interchange with { Diagrams = interchange.Diagrams.Add(Diagram) },
        }, checkAddedIds: true);
    }
}
