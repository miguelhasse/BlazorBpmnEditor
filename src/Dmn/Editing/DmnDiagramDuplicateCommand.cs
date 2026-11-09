using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Captures and duplicates a closed semantic selection in its diagram as one history entry.</summary>
public sealed record DmnDiagramDuplicateCommand : IDmnEditCommand
{
    /// <summary>Copies the selection and requested geometry offset.</summary>
    public DmnDiagramDuplicateCommand(
        DmnElementHandle diagram,
        IEnumerable<DmnElementHandle> elements,
        double offsetX = 20,
        double offsetY = 20)
    {
        ArgumentNullException.ThrowIfNull(elements);
        Diagram = diagram;
        Elements = elements.ToImmutableArray();
        OffsetX = offsetX;
        OffsetY = offsetY;
    }

    /// <summary>The source and destination diagram.</summary>
    public DmnElementHandle Diagram { get; }

    /// <summary>The semantic selection, copied at construction.</summary>
    public ImmutableArray<DmnElementHandle> Elements { get; }

    /// <summary>The horizontal offset.</summary>
    public double OffsetX { get; }

    /// <summary>The vertical offset.</summary>
    public double OffsetY { get; }

    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        var capture = DmnGraphClipboard.Capture(document, Diagram, Elements);
        return capture.Clipboard is { } clipboard
            ? new DmnDiagramPasteCommand(clipboard, Diagram, OffsetX, OffsetY).Apply(document)
            : DmnEditResult.Reject(capture.ErrorCode!, capture.Message!);
    }
}
