using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>An immutable, side-effect-free edit of an immutable DMN document.</summary>
/// <remarks>
/// Implementations must preserve source provenance and return a refusal instead of partially
/// applying an edit. The session checks export safety before committing the returned document.
/// </remarks>
public interface IDmnEditCommand
{
    /// <summary>Produces a candidate document or an explicit refusal.</summary>
    public DmnEditResult Apply(DmnDocument document);
}
