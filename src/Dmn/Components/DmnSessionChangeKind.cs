namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>The reason the editor session changed.</summary>
public enum DmnSessionChangeKind
{
    /// <summary>An edit was committed.</summary>
    Edit,

    /// <summary>An earlier snapshot was restored.</summary>
    Undo,

    /// <summary>A later snapshot was restored.</summary>
    Redo,

    /// <summary>A source was opened or reset.</summary>
    Reset,

    /// <summary>The selection changed.</summary>
    Selection,

    /// <summary>Read-only access changed.</summary>
    ReadOnly,

    /// <summary>The host's opaque source revision changed.</summary>
    SourceRevision,

    /// <summary>The editor navigated between the DRD and a decision's logic.</summary>
    Navigation,

    /// <summary>The session was disposed.</summary>
    Disposed,
}
