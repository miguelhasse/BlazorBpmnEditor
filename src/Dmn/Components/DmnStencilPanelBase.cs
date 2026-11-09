using Hasseware.AspNetCore.Components.Dmn.Icons;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The logic of the DRD palette; a UI kit supplies the markup and draws each tool's glyph from
/// <see cref="DmnStencilEntry.Icon"/>.
/// </summary>
/// <remarks>
/// It holds no canvas reference. A tool is armed on the session, by click, keyboard or the start of a
/// native drag, and the canvas turns the following click or drop into a command, so nothing but the
/// canvas talks to JavaScript. Each tool element carries <c>data-dmn-stencil</c> with the numeric
/// <see cref="DmnDiagramShapeKind"/> so the canvas can read native drops. Tools use a roving tab index:
/// one tool is the tab stop and the arrow keys, Home and End move focus between them.
/// </remarks>
public abstract class DmnStencilPanelBase : DmnEditorComponentBase
{
    private DmnDiagramShapeKind? _focused;
    private DmnDiagramShapeKind? _pendingFocus;

    /// <summary>Tools available in the DMN 1.6 DRD palette.</summary>
    protected static IReadOnlyList<DmnDiagramShapeKind> Tools { get; } =
        Enum.GetValues<DmnDiagramShapeKind>().Where(kind => kind != DmnDiagramShapeKind.Unknown).ToArray();

    /// <summary>Accessible name of the palette; a localized default when not set.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Shown when no tool is available; a localized default when not set.</summary>
    [Parameter]
    public string? EmptyMessage { get; set; }

    /// <summary>
    /// Whether tool and group labels are visible. Defaults to true; false shows a wrapping icon grid
    /// while retaining accessible names and tooltips.
    /// </summary>
    [Parameter]
    public bool ShowLabels { get; set; } = true;

    /// <summary>The root classes for the selected layout and host styling.</summary>
    protected string StencilClass => CssClass(ShowLabels ? "dmn-stencil" : "dmn-stencil dmn-stencil--icons");

    /// <summary>The accessible name in force.</summary>
    protected string EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel) ? Text("Stencil.Label") : AriaLabel;

    /// <summary>The empty-state text in force.</summary>
    protected string EffectiveEmptyMessage => string.IsNullOrWhiteSpace(EmptyMessage) ? Text("Stencil.Empty") : EmptyMessage;

    /// <summary>The view box of every glyph.</summary>
    protected static string IconViewBox => DmnIconRegistry.Default.ViewBox;

    /// <summary>The localized keyboard placement hint.</summary>
    protected string PlacementHint => Text("Stencil.Hint");

    /// <summary>The rendered tool elements, captured by the kit markup for roving focus.</summary>
    protected Dictionary<DmnDiagramShapeKind, ElementReference> ToolRefs { get; } = [];

    /// <summary>The armed tool, so the palette shows which one awaits placement.</summary>
    protected DmnDiagramShapeKind? Armed => State.ArmedTool;

    /// <summary>Localized node and artifact groups with shared availability and glyphs.</summary>
    protected IReadOnlyList<DmnStencilGroup> Groups =>
    [
        new(Text("Stencil.Nodes"), Tools.Where(kind => kind <= DmnDiagramShapeKind.DecisionService).Select(Entry).ToArray()),
        new(Text("Stencil.Artifacts"), Tools.Where(kind => kind > DmnDiagramShapeKind.DecisionService).Select(Entry).ToArray()),
    ];

    /// <summary>The tooltip for a tool, saying why it is unavailable when it is.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The tooltip.</returns>
    protected string TitleOf(DmnStencilEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsEnabled ? Text("Stencil.Title", entry.Label) : Text("Stencil.Disabled", entry.Label);
    }

    /// <summary>The state modifier for a tool: unavailable, armed, or neither.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>A CSS modifier class, or <see langword="null"/>.</returns>
    protected string? ModifierFor(DmnStencilEntry entry) => entry switch
    {
        { IsEnabled: false } => "dmn-stencil__tool--disabled",
        _ when entry.Kind == Armed => "dmn-stencil__tool--armed",
        _ => null,
    };

    /// <summary>The theme-aware fill for the glyph.</summary>
    /// <param name="icon">The glyph.</param>
    /// <returns>The SVG fill value.</returns>
    protected static string GlyphFill(DmnIcon icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        return icon.Fill switch
        {
            "foreground" => "currentColor",
            "surface" => "var(--dmn-surface-background, #fff)",
            _ => "none",
        };
    }

    /// <summary>Font outlines are already filled; originals retain their foreground stroke.</summary>
    /// <param name="icon">The glyph.</param>
    /// <returns>The SVG stroke value.</returns>
    protected static string GlyphStroke(DmnIcon icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        return icon.Fill == "foreground" ? "none" : "currentColor";
    }

    /// <summary>The glyph stroke width.</summary>
    /// <param name="icon">The glyph.</param>
    /// <returns>The SVG stroke width, invariant.</returns>
    protected static string GlyphStrokeWidth(DmnIcon icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        return (icon.StrokeWidth ?? 1.5d).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Arms a tool, or disarms it when it is already armed.</summary>
    /// <param name="entry">The tool.</param>
    protected void Activate(DmnStencilEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsEnabled && !IsReadOnly) Session.ArmTool(Armed == entry.Kind ? null : entry.Kind);
    }

    /// <summary>Arms a tool for a native drop without toggling it.</summary>
    /// <param name="entry">The tool.</param>
    protected void BeginDrag(DmnStencilEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsEnabled && !IsReadOnly) Session.ArmTool(entry.Kind);
    }

    /// <summary>Disarms the tool when a drag ends, whether or not it landed anywhere.</summary>
    protected void EndDrag()
    {
        if (!Context.IsSessionDisposed) Session.ArmTool(null);
    }

    /// <summary>The roving tab index of a tool: 0 for the single tab stop, -1 for every other tool.</summary>
    /// <param name="entry">The tool.</param>
    /// <returns>The tab index.</returns>
    protected int TabIndexOf(DmnStencilEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsEnabled && entry.Kind == TabStop ? 0 : -1;
    }

    /// <summary>Makes a focused tool the tab stop, so Tab returns to it.</summary>
    /// <param name="entry">The tool.</param>
    protected void HandleFocus(DmnStencilEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsEnabled) _focused = entry.Kind;
    }

    /// <summary>
    /// Arrow keys move focus between tools without wrapping and Home and End jump to the first and last;
    /// Enter and Space arm the focused tool; Escape disarms it.
    /// </summary>
    /// <param name="args">The key event.</param>
    /// <param name="entry">The tool.</param>
    protected void HandleKeyDown(KeyboardEventArgs args, DmnStencilEntry entry)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(entry);
        switch (args.Key)
        {
            case "Enter" or " ":
                Activate(entry);
                break;
            case "Escape" when Armed is not null && !Context.IsSessionDisposed:
                Session.ArmTool(null);
                break;
            case "ArrowDown" or "ArrowRight":
                MoveFocus(entry.Kind, 1);
                break;
            case "ArrowUp" or "ArrowLeft":
                MoveFocus(entry.Kind, -1);
                break;
            case "Home":
                FocusEdge(first: true);
                break;
            case "End":
                FocusEdge(first: false);
                break;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_pendingFocus is not { } kind) return;
        _pendingFocus = null;
        if (!ToolRefs.TryGetValue(kind, out var tool)) return;
        try
        {
            await tool.FocusAsync();
        }
        catch (InvalidOperationException)
        {
            // The element is no longer rendered.
        }
    }

    private DmnDiagramShapeKind? TabStop
    {
        get
        {
            var enabled = EnabledTools;
            if (enabled.Count == 0) return null;
            return _focused is { } focused && enabled.Contains(focused) ? focused : enabled[0];
        }
    }

    private List<DmnDiagramShapeKind> EnabledTools =>
        IsReadOnly ? [] : [.. Groups.SelectMany(group => group.Entries).Where(entry => entry.IsEnabled).Select(entry => entry.Kind)];

    private void MoveFocus(DmnDiagramShapeKind from, int step)
    {
        var enabled = EnabledTools;
        var index = enabled.IndexOf(from);
        if (index < 0) return;
        var next = index + step;
        if (next >= 0 && next < enabled.Count) FocusTool(enabled[next]);
    }

    private void FocusEdge(bool first)
    {
        var enabled = EnabledTools;
        if (enabled.Count > 0) FocusTool(first ? enabled[0] : enabled[^1]);
    }

    private void FocusTool(DmnDiagramShapeKind kind)
    {
        if (!EnabledTools.Contains(kind)) return;
        _focused = kind;
        _pendingFocus = kind;
    }

    private DmnStencilEntry Entry(DmnDiagramShapeKind kind) =>
        new(kind, KindLabel(kind), !IsReadOnly, DmnIconRegistry.Default.ForShape(kind));
}
