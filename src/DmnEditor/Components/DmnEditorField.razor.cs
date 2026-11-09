using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A native text control that associates drafts with their originating session state.</summary>
public sealed partial class DmnEditorField : ComponentBase
{
    private DmnEditorSession? _origin;
    private DmnSessionGuard? _guard;
    private DmnSessionGuard _renderGuard = default!;
    private string? _draft;
    private bool _editing;
    private bool _accessChanged;
    private bool? _previousReadOnly;
    private bool _reverted;

    /// <summary>The host-owned editing session.</summary>
    [Parameter, EditorRequired]
    public DmnEditorSession Session { get; set; } = default!;

    /// <summary>The accessible field label.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = string.Empty;

    /// <summary>The current model value.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Disables mutation while retaining the visible value.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Whether to render a multiline text area.</summary>
    [Parameter]
    public bool Multiline { get; set; }

    /// <summary>Permitted values, or null for a free-text control.</summary>
    [Parameter]
    public IReadOnlyList<DmnPropertyOption>? Options { get; set; }

    /// <summary>Whether the optional value can be removed explicitly.</summary>
    [Parameter]
    public bool CanClear { get; set; }

    /// <summary>Localized clear action label.</summary>
    [Parameter]
    public string ClearText { get; set; } = "Remove";

    /// <summary>The number of visible lines for multiline text.</summary>
    [Parameter]
    public int Rows { get; set; } = 3;

    /// <summary>Localized warning displayed when an in-progress draft becomes stale.</summary>
    [Parameter]
    public string StaleText { get; set; } = "This draft is stale. Review the current value before editing again.";

    /// <summary>Receives a draft with its original guard; the owner must apply it through the session.</summary>
    [Parameter]
    public EventCallback<DmnEditorFieldChange> Changed { get; set; }

    private bool EffectiveReadOnly => ReadOnly || Session.IsReadOnly || Session.State.IsDisposed;

    private bool DraftIsStale => _editing && _guard is not null
        && (_accessChanged || !ReferenceEquals(_origin, Session) || !Session.IsCurrent(_guard) || EffectiveReadOnly);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Session);
        try
        {
            _renderGuard = Session.CaptureGuard();
        }
        catch (ObjectDisposedException) when (Session.State.IsDisposed)
        {
            if (!_editing)
            {
                _draft = Value;
            }

            return;
        }
        if (_editing && _previousReadOnly is { } previous && previous != EffectiveReadOnly)
        {
            _accessChanged = true;
        }

        _previousReadOnly = EffectiveReadOnly;
        if (!_editing)
        {
            _draft = Value;
        }
    }

    private void BeginDraft(FocusEventArgs _)
    {
        if (EffectiveReadOnly || _editing)
        {
            return;
        }

        _origin = Session;
        _guard = _renderGuard;
        _accessChanged = false;
        _reverted = false;
        _draft = Value;
        _editing = true;
    }

    private void UpdateDraft(ChangeEventArgs args)
    {
        if (EffectiveReadOnly)
        {
            return;
        }

        if (!_editing)
        {
            BeginDraft(new FocusEventArgs());
        }

        _draft = args.Value as string;
        _reverted = false;
    }

    private void Revert(KeyboardEventArgs args)
    {
        if (args.Key != "Escape" || !_editing)
        {
            return;
        }

        _origin = null;
        _guard = null;
        _editing = false;
        _accessChanged = false;
        _draft = Value;
        _reverted = true;
    }

    private async Task CommitAsync(ChangeEventArgs args)
    {
        if (_reverted)
        {
            // A change event raised by the browser after Escape belongs to the discarded draft.
            _reverted = false;
            return;
        }

        if (!_editing && !EffectiveReadOnly)
        {
            BeginDraft(new FocusEventArgs());
        }

        DmnEditorFieldChange? change = null;
        if (_origin is { } origin && _guard is { } guard)
        {
            _draft = args.Value as string;
            change = new DmnEditorFieldChange(origin, guard, _draft, DraftIsStale);
        }

        _origin = null;
        _guard = null;
        _editing = false;
        _accessChanged = false;
        _draft = Value;
        if (change is not null)
        {
            await Changed.InvokeAsync(change);
        }
    }

    private Task ClearAsync()
    {
        if (EffectiveReadOnly) return Task.CompletedTask;
        if (!_editing) BeginDraft(new FocusEventArgs());
        return CommitAsync(new ChangeEventArgs { Value = null });
    }
}
