using Hasseware.AspNetCore.Components.Dmn.Icons;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A localized DMN tool description shared by editor-kit stencil markup.</summary>
/// <param name="Kind">The node or artifact the tool creates.</param>
/// <param name="Label">The localized tool name.</param>
/// <param name="IsEnabled">Whether the tool can be armed.</param>
/// <param name="Icon">The notation glyph from the shared icon manifest, when one is assigned.</param>
public sealed record DmnStencilEntry(DmnDiagramShapeKind Kind, string Label, bool IsEnabled, DmnIcon? Icon = null);
