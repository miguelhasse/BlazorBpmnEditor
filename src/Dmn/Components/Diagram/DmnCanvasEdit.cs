namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A bounded, completed canvas gesture. All keys resolve through the managed projection.</summary>
public sealed record DmnCanvasEdit
{
    /// <summary>Operation discriminator; unknown operations are rejected.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Selected shape or edge keys.</summary>
    public string[] Keys { get; init; } = [];

    /// <summary>Optional source depiction key for connections.</summary>
    public string? Source { get; init; }

    /// <summary>Optional target depiction key for connections.</summary>
    public string? Target { get; init; }

    /// <summary>New node kind.</summary>
    public DmnDiagramShapeKind NodeKind { get; init; }

    /// <summary>Relationship kind using the shared managed enum.</summary>
    public Editing.DmnRelationshipKind RelationshipKind { get; init; }

    /// <summary>Final top-left X for create/append/resize; translation delta for move/paste/duplicate.</summary>
    public double X { get; init; }

    /// <summary>Final top-left Y for create/append/resize; translation delta for move/paste/duplicate; absolute divider Y.</summary>
    public double Y { get; init; }

    /// <summary>Explicit width for resize.</summary>
    public double Width { get; init; }

    /// <summary>Explicit height for resize.</summary>
    public double Height { get; init; }

    /// <summary>Ordered explicit edge waypoints.</summary>
    public DmnCanvasPoint[] Points { get; init; } = [];

    /// <summary>Incident edges a move or resize re-attaches to the changed shape outlines.</summary>
    public DmnCanvasEdgeEdit[] Edges { get; init; } = [];

    /// <summary>Updated name or annotation text.</summary>
    public string? Text { get; init; }
}
