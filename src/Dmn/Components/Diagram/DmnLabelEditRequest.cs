namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// What the canvas measured for an inline label edit: the element, its current text, and the
/// client box and font metrics the editor opens with so the text stays where it was drawn.
/// </summary>
public sealed record DmnLabelEditRequest
{
    private const int MaximumTextLength = 10000;

    /// <summary>The shape or edge key in the current projection.</summary>
    public string Key { get; init; } = string.Empty;

    /// <summary>0 for a shape, 1 for an edge (<see cref="DmnDiagramElementKind"/>).</summary>
    public int ElementKind { get; init; }

    /// <summary>The text the editor is seeded with.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Left edge of the editor box in client pixels.</summary>
    public double Left { get; init; }

    /// <summary>Top edge of the editor box in client pixels.</summary>
    public double Top { get; init; }

    /// <summary>Width of the editor box in client pixels.</summary>
    public double Width { get; init; }

    /// <summary>Height of the editor box in client pixels.</summary>
    public double Height { get; init; }

    /// <summary>Unscaled font size in diagram units.</summary>
    public double FontSize { get; init; }

    /// <summary>Unscaled line height in diagram units.</summary>
    public double LineHeight { get; init; }

    /// <summary>The canvas zoom factor.</summary>
    public double Scale { get; init; } = 1d;

    /// <summary>Horizontal alignment of the drawn label: <c>left</c> or <c>center</c>.</summary>
    public string TextAlign { get; init; } = "center";

    /// <summary>Whether every measurement is finite and within the bounds a canvas can report.</summary>
    internal bool IsValid =>
        !string.IsNullOrWhiteSpace(Key)
        && ElementKind is 0 or 1
        && Text is { Length: <= MaximumTextLength }
        && double.IsFinite(Left) && double.IsFinite(Top)
        && double.IsFinite(Width) && Width >= 0d
        && double.IsFinite(Height) && Height >= 0d
        && double.IsFinite(FontSize) && FontSize > 0d
        && double.IsFinite(LineHeight) && LineHeight > 0d
        && double.IsFinite(Scale) && Scale > 0d;
}
