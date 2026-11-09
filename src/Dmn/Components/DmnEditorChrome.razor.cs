using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Supplies scope-bound shell behavior without imposing a layout or owning editor state.</summary>
public sealed partial class DmnEditorChrome
{
    /// <summary>The shell markup rendered inside the editor's existing interactive scope.</summary>
    [Parameter, EditorRequired]
    public RenderFragment<DmnEditorChrome> ChildContent { get; set; } = default!;

    /// <summary>The scope's commands and transient notices.</summary>
    public DmnEditorContext EditorContext => Context;

    /// <summary>Whether this composition or its session disables mutation.</summary>
    public bool ReadOnly => IsReadOnly;

    /// <summary>The deletion confirmation element, focused when a confirmation is requested.</summary>
    public ElementReference DeletionDialog { get; set; }

    /// <summary>Resolves an explicit accessible name or a localized default.</summary>
    public string Label(string? value, string key) => string.IsNullOrWhiteSpace(value) ? Text(key) : value;

    /// <summary>Returns localized shell text.</summary>
    public string Localize(string key) => Text(key);

    /// <summary>Routes undo and redo requests through the editor's command policy.</summary>
    public Task HistoryAsync(DmnHistoryAction action) => Context.HistoryAsync(action);

    /// <summary>Confirms a pending guarded deletion.</summary>
    public Task ConfirmDeletionAsync() => Context.ConfirmDeletionAsync();

    /// <summary>Cancels a pending guarded deletion.</summary>
    public void CancelDeletion() => Context.CancelDeletion();

    /// <summary>Creates root attributes while retaining host attribute overrides.</summary>
    public IReadOnlyDictionary<string, object> RootAttributes(
        string? theme, string? contrast, IReadOnlyDictionary<string, object>? additionalAttributes)
    {
        var attributes = new Dictionary<string, object>(StringComparer.Ordinal) { ["data-dmn-editor"] = true };
        if (!string.IsNullOrWhiteSpace(theme)) attributes["data-dmn-theme"] = theme;
        if (!string.IsNullOrWhiteSpace(contrast)) attributes["data-dmn-contrast"] = contrast;
        if (IsReadOnly) attributes["data-dmn-readonly"] = true;
        if (additionalAttributes is not null)
        {
            foreach (var (name, value) in additionalAttributes) attributes[name] = value;
        }

        return attributes;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Context.PendingDeletionSelection is not null && Context.TakeDeletionFocusRequest())
        {
            try
            {
                await DeletionDialog.FocusAsync();
            }
            catch (InvalidOperationException)
            {
                // Prerendering, or a renderer without element focus.
            }
        }
    }
}
