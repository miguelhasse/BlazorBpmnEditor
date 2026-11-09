namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A localized group of DMN stencil entries.</summary>
public sealed record DmnStencilGroup(string Title, IReadOnlyList<DmnStencilEntry> Entries);
