namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Transient selected-shape placement and append choices; never persisted as DMNDI.</summary>
public sealed record DmnContextualActionsState
{
    /// <summary>The selected depiction's canvas key.</summary>
    public string Key { get; init; } = string.Empty;

    /// <summary>The left edge relative to the diagram surface, in CSS pixels.</summary>
    public double X { get; init; }

    /// <summary>The top edge relative to the diagram surface, in CSS pixels.</summary>
    public double Y { get; init; }

    /// <summary>The displayed width in CSS pixels.</summary>
    public double Width { get; init; }

    /// <summary>The displayed height in CSS pixels.</summary>
    public double Height { get; init; }

    /// <summary>The existing append choices for the selected shape.</summary>
    public DmnDiagramShapeKind[] AppendKinds { get; init; } = [];

    /// <summary>The session snapshot that owns these actions.</summary>
    public DmnSessionGuard? Guard { get; init; }
}
