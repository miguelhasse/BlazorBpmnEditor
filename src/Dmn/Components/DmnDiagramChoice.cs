using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>One diagram of the document the user can show.</summary>
/// <param name="Handle">The diagram's handle.</param>
/// <param name="Label">The diagram's display name.</param>
/// <param name="IsShown">Whether the canvas shows the diagram.</param>
public sealed record DmnDiagramChoice(DmnElementHandle Handle, string Label, bool IsShown);
