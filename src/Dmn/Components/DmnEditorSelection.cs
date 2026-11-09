using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Selection identities remain distinct for semantic and diagram elements.</summary>
/// <param name="Element">Selected semantic element, including an element without an XML id.</param>
/// <param name="Diagram">Selected diagram, when applicable.</param>
/// <param name="DiagramElement">Selected shape or edge in the selected diagram, when applicable.</param>
public sealed record DmnEditorSelection(
    DmnElementHandle? Element = null,
    DmnElementHandle? Diagram = null,
    DmnElementHandle? DiagramElement = null);
