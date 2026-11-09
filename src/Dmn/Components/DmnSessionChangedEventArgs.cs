using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A typed, immutable snapshot of a session change.</summary>
public sealed class DmnSessionChangedEventArgs(
    DmnSessionChangeKind kind,
    DmnDocument document,
    string sourceIdentity,
    string? sourceRevision,
    long revision,
    DmnEditorSelection? selection,
    long stateVersion = 0,
    bool isReadOnly = false,
    bool canUndo = false,
    bool canRedo = false) : EventArgs
{
    /// <summary>The change reason.</summary>
    public DmnSessionChangeKind Kind { get; } = kind;

    /// <summary>The immutable current document.</summary>
    public DmnDocument Document { get; } = document;

    /// <summary>The host-owned source identity.</summary>
    public string SourceIdentity { get; } = sourceIdentity;

    /// <summary>The host's opaque source revision.</summary>
    public string? SourceRevision { get; } = sourceRevision;

    /// <summary>The monotonic local revision.</summary>
    public long Revision { get; } = revision;

    /// <summary>The current semantic and diagram selection.</summary>
    public DmnEditorSelection? Selection { get; } = selection;

    /// <summary>The monotonic version including non-document state changes.</summary>
    public long StateVersion { get; } = stateVersion;

    /// <summary>Whether the snapshot is read-only.</summary>
    public bool IsReadOnly { get; } = isReadOnly;

    /// <summary>Whether the snapshot can be undone.</summary>
    public bool CanUndo { get; } = canUndo;

    /// <summary>Whether the snapshot can be redone.</summary>
    public bool CanRedo { get; } = canRedo;
}
