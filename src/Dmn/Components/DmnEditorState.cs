using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>An immutable, typed snapshot suitable for cascading to editor parts.</summary>
/// <param name="Document">The immutable document currently being edited.</param>
/// <param name="SourceIdentity">The host's document identity.</param>
/// <param name="SourceRevision">The host's opaque revision.</param>
/// <param name="Revision">The monotonic document revision.</param>
/// <param name="StateVersion">The monotonic version including selection and access changes.</param>
/// <param name="Selection">The distinct semantic and diagram selection.</param>
/// <param name="IsReadOnly">Whether edits and history changes are disabled.</param>
/// <param name="CanUndo">Whether an earlier snapshot is available.</param>
/// <param name="CanRedo">Whether a later snapshot is available.</param>
/// <param name="IsDisposed">Whether the session has ended.</param>
/// <param name="DrilledElement">The decision whose logic replaces the DRD view, or null while the DRD is shown.</param>
/// <param name="ArmedTool">The stencil tool armed for placement.</param>
public sealed record DmnEditorState(
    DmnDocument Document,
    string SourceIdentity,
    string? SourceRevision,
    long Revision,
    long StateVersion,
    DmnEditorSelection? Selection,
    bool IsReadOnly,
    bool CanUndo,
    bool CanRedo,
    bool IsDisposed,
    DmnElementHandle? DrilledElement = null,
    DmnDiagramShapeKind? ArmedTool = null);
