namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Explicit gestures the diagram can report without applying edits.</summary>
public enum DmnDiagramGestureKind
{
    /// <summary>Inspect the element; this is also available in read-only mode.</summary>
    Inspect,
    /// <summary>Request a rename without changing the model.</summary>
    Rename,
    /// <summary>Request deletion without changing the model.</summary>
    Delete,
}
