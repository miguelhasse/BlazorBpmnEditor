using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

internal static class DmnSelectionSupport
{
    public static bool Exists(DmnDocument document, DmnEditorSelection selection)
    {
        if (selection.Element is { } element
            && DmnModelTraversal.SemanticNodes(document).Count(node => node.Handle == element) != 1)
        {
            return false;
        }

        if (selection.DiagramElement is not null && selection.Diagram is null) return false;
        if (selection.Diagram is not { } diagramHandle) return true;

        var matches = document.DiagramInterchange?.Diagrams.Where(item => item.Handle == diagramHandle).ToArray() ?? [];
        return matches.Length == 1
            && (selection.DiagramElement is null || matches[0].Elements.Count(item => item.Handle == selection.DiagramElement) == 1);
    }
}
