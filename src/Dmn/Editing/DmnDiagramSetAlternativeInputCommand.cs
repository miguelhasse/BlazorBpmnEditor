using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes a diagram's explicit alternative input-data notation flag.</summary>
public sealed record DmnDiagramSetAlternativeInputCommand(DmnElementHandle Diagram, bool? Value) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var index)) return DiagramCommandSupport.Missing();
        if (diagram.UseAlternativeInputDataShape == Value) return DmnEditResult.NoChange(document);
        var candidate = DiagramCommandSupport.ReplaceDiagram(document, index, diagram with { UseAlternativeInputDataShape = Value });
        return DiagramCommandSupport.Commit(document, candidate);
    }
}
