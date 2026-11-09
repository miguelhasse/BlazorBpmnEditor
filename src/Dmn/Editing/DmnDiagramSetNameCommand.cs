using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes one diagram's name without modifying semantics or geometry.</summary>
public sealed record DmnDiagramSetNameCommand(DmnElementHandle Diagram, string? Name) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var index))
        {
            return DiagramCommandSupport.Missing();
        }

        if (diagram.Name == Name) return DmnEditResult.NoChange(document);
        return DiagramCommandSupport.Commit(
            document, DiagramCommandSupport.ReplaceDiagram(document, index, diagram with { Name = Name }));
    }
}
