using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Renders encoded text in SVG without Razor's special text tag syntax.</summary>
public sealed class DmnSvgText : ComponentBase
{
    /// <summary>SVG horizontal position.</summary>
    [Parameter]
    public string? X { get; set; }

    /// <summary>SVG vertical position.</summary>
    [Parameter]
    public string? Y { get; set; }

    /// <summary>Text content; it is encoded by the renderer.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>SVG text anchor.</summary>
    [Parameter]
    public string Anchor { get; set; } = "middle";

    /// <summary>SVG dominant baseline.</summary>
    [Parameter]
    public string Baseline { get; set; } = "middle";

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "text");
        builder.AddAttribute(1, "class", "dmn-diagram__text");
        builder.AddAttribute(2, "x", X);
        builder.AddAttribute(3, "y", Y);
        builder.AddAttribute(4, "text-anchor", Anchor);
        builder.AddAttribute(5, "dominant-baseline", Baseline);
        builder.AddAttribute(6, "aria-hidden", "true");
        builder.AddContent(7, Value);
        builder.CloseElement();
    }
}
