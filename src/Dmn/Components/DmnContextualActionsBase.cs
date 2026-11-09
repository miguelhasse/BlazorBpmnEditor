using System.Globalization;
using Hasseware.AspNetCore.Components.Dmn.Icons;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Shared selected-shape append toolbar behavior; each UI kit supplies its controls.</summary>
public abstract class DmnContextualActionsBase : DmnEditorComponentBase, IDisposable
{
    private DmnCanvasSurface? _subscribedSurface;
    private bool _disposed;

    /// <summary>Accessible toolbar name; defaults to the localized canvas tools name.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Whether a single current, editable shape offers append commands.</summary>
    protected bool IsOpen => !IsReadOnly && Surface.IsAttached && Context.DrilledDecision is null
        && Surface.ContextualActions is { Guard: { } guard }
        && Session.IsCurrent(guard);

    /// <summary>The single selected shape's transient toolbar state.</summary>
    protected DmnContextualActionsState? Selected => IsOpen ? Surface.ContextualActions : null;

    /// <summary>Append choices provided by the existing canvas command policy.</summary>
    protected IReadOnlyList<DmnDiagramShapeKind> Offered => Selected?.AppendKinds ?? [];

    /// <summary>Localized accessible name.</summary>
    protected string EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel) ? Text("Canvas.Tools") : AriaLabel;

    /// <summary>Top-aligned positioning, with BPMN's fixed 26px clearance for the separate connect handle.</summary>
    protected string PositionStyle => Selected is { } state
        ? string.Create(CultureInfo.InvariantCulture, $"left:{state.X + state.Width + 26d}px;top:{state.Y}px;")
        : string.Empty;

    /// <summary>Shared notation glyph view box.</summary>
    protected static string IconViewBox => DmnIconRegistry.Default.ViewBox;

    /// <summary>The notation glyph for an append choice.</summary>
    protected static DmnIcon? IconFor(DmnDiagramShapeKind kind) => DmnIconRegistry.Default.ForShape(kind);

    /// <summary>Localized action tooltip and accessible name.</summary>
    protected string LabelFor(DmnDiagramShapeKind kind) => Text($"Canvas.Append{(int)kind}");

    /// <summary>Dispatches through the attached canvas's guarded, atomic append pipeline.</summary>
    protected async Task ChooseAsync(DmnDiagramShapeKind kind)
    {
        if (Selected is not { } state || !state.AppendKinds.Contains(kind)) return;
        await Surface.AppendAsync(state, kind);
    }

    /// <summary>Localized label of a common selection action.</summary>
    protected string ActionLabel(string command) => Text(command switch
    {
        "rename" => "Canvas.Rename",
        "delete" => "Canvas.Delete",
        "more" => "Canvas.MoreActions",
        _ => throw new ArgumentOutOfRangeException(nameof(command)),
    });

    /// <summary>Runs a selection action through the canvas's existing command policy.</summary>
    protected async Task ActAsync(string command)
    {
        if (Selected is not { Guard: { } guard } state) return;
        await Surface.MenuActionAsync(state.Key, command, guard);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (ReferenceEquals(_subscribedSurface, Surface))
            return;

        if (_subscribedSurface is not null)
            _subscribedSurface.ContextualActionsChanged -= OnActionsChanged;

        _subscribedSurface = Surface;
        _subscribedSurface.ContextualActionsChanged += OnActionsChanged;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        GC.SuppressFinalize(this);
        _disposed = true;

        if (_subscribedSurface is not null)
            _subscribedSurface.ContextualActionsChanged -= OnActionsChanged;
    }

    private void OnActionsChanged(object? sender, EventArgs args) => _ = InvokeAsync(() =>
    {
        if (!_disposed)
            StateHasChanged();
    });
}
