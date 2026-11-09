using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The logic of the zoom, history, document and validation controls; a UI kit supplies the controls.
/// </summary>
/// <remarks>
/// Viewport commands go to the cascaded <see cref="DmnCanvasSurface"/>, history and document actions to
/// the <see cref="DmnEditorContext"/>, so the toolbar needs no host wiring. Zoom controls are disabled
/// while a decision's logic replaces the DRD.
/// </remarks>
public abstract class DmnToolbarBase : DmnEditorComponentBase
{
    /// <summary>Whether zoom controls, the zoom readout, reset and fit are shown. Shown by default.</summary>
    [Parameter]
    public bool ShowZoom { get; set; } = true;

    /// <summary>Whether undo and redo controls are shown. Shown by default.</summary>
    [Parameter]
    public bool ShowUndoRedo { get; set; } = true;

    /// <summary>Whether import, export and validate controls are shown. Shown by default.</summary>
    [Parameter]
    public bool ShowDocumentActions { get; set; } = true;

    /// <summary>Whether the diagram navigator is shown. Shown by default.</summary>
    [Parameter]
    public bool ShowDiagrams { get; set; } = true;

    /// <summary>Accessible name of the toolbar; a localized default when not set.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Extra controls appended to the toolbar.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The accessible name in force.</summary>
    protected string EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel) ? Text("Toolbar.AriaLabel") : AriaLabel;

    /// <summary>The zoom readout, such as <c>100%</c>.</summary>
    protected string ZoomLabel => string.Create(CultureInfo.InvariantCulture, $"{Math.Round(Surface.Zoom * 100d):0}%");

    /// <summary>Whether viewport commands apply: a canvas is attached and the DRD is shown.</summary>
    protected bool CanZoom => Surface.IsAttached && Context.DrilledDecision is null;

    /// <summary>Whether there is an edit to undo.</summary>
    protected bool CanUndo => !IsReadOnly && State.CanUndo;

    /// <summary>Whether there is an edit to redo.</summary>
    protected bool CanRedo => !IsReadOnly && State.CanRedo;

    /// <summary>Whether the host can import a document.</summary>
    protected bool CanImport => Context.CanImport;

    /// <summary>Whether the host receives exports.</summary>
    protected bool CanExport => Context.CanExport;

    /// <summary>Whether validation can run now.</summary>
    protected bool CanValidate => !Context.IsSessionDisposed && !Context.IsValidating;

    /// <summary>The validate control's text.</summary>
    protected string ValidateLabel => Context.IsValidating ? Text("Toolbar.Validating") : Text("Toolbar.Validate");

    /// <summary>Zooms in one step.</summary>
    /// <returns>A task that completes once the canvas has acted.</returns>
    protected Task ZoomInAsync() => CanZoom ? Surface.ZoomInAsync() : Task.CompletedTask;

    /// <summary>Zooms out one step.</summary>
    /// <returns>A task that completes once the canvas has acted.</returns>
    protected Task ZoomOutAsync() => CanZoom ? Surface.ZoomOutAsync() : Task.CompletedTask;

    /// <summary>Restores scale 1.</summary>
    /// <returns>A task that completes once the canvas has acted.</returns>
    protected Task ResetZoomAsync() => CanZoom ? Surface.ResetZoomAsync() : Task.CompletedTask;

    /// <summary>Fits the diagram into view.</summary>
    /// <returns>A task that completes once the canvas has acted.</returns>
    protected Task FitAsync() => CanZoom ? Surface.FitToContentAsync() : Task.CompletedTask;

    /// <summary>Undoes the last edit.</summary>
    /// <returns>A task that completes once the edit is undone.</returns>
    protected Task UndoAsync() => Context.UndoAsync();

    /// <summary>Redoes the last undone edit.</summary>
    /// <returns>A task that completes once the edit is redone.</returns>
    protected Task RedoAsync() => Context.RedoAsync();

    /// <summary>Asks the host to import a document.</summary>
    /// <returns>A task that completes once the host has handled the request.</returns>
    protected Task ImportAsync() => Context.ImportAsync();

    /// <summary>Exports the document to the host.</summary>
    /// <returns>A task that completes once the host has received the result.</returns>
    protected Task ExportAsync() => Context.ExportAsync();

    /// <summary>Validates the document.</summary>
    /// <returns>A task that completes once a report is available.</returns>
    protected Task ValidateAsync() => Context.ValidateAsync();
}
