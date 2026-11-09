using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Deletes a semantic DRD element with its depictions and every connector or membership that depends on it.</summary>
/// <remarks>
/// Attached requirements and associations, decision-service membership references, and their depictions
/// are removed in the same edit. References from preserved or unknown content still cause refusal.
/// </remarks>
public sealed record DmnDiagramDeleteElementCommand(DmnElementHandle Element) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new DmnDiagramDeleteElementsCommand([Element]).Apply(document);
    }
}
