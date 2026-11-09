using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Projects an immutable DMN document into the shared, view-only DRD contract.</summary>
public static class DmnDiagramProjector
{
    /// <summary>Projects one diagram without changing the document or creating geometry.</summary>
    /// <param name="document">The semantic document and optional DMNDI.</param>
    /// <param name="diagramHandle">
    /// The desired diagram handle. Null selects the first diagram, if any; an unknown
    /// explicit handle is diagnosed instead of falling back to another diagram.
    /// </param>
    /// <param name="selection">
    /// The selected semantic or diagram element. A diagram-element selection takes
    /// precedence over a semantic selection and is scoped to its diagram.
    /// </param>
    /// <returns>The view, source-handle mapping, active diagram, and diagnostics.</returns>
    public static DmnDiagramProjection Project(
        DmnDocument document,
        DmnElementHandle? diagramHandle = null,
        DmnEditorSelection? selection = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new DmnDiagramProjectionBuilder(document, diagramHandle, selection).Build();
    }
}
