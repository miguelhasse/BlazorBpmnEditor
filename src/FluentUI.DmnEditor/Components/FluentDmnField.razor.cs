using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.FluentUI.AspNetCore.Components.Dmn.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;

namespace Hasseware.FluentUI.AspNetCore.Components.Dmn;

/// <summary>A guarded draft for one source-preserving DMN command, committed on blur or Enter and reverted by Escape.</summary>
public sealed partial class FluentDmnField
{
    private DmnSessionGuard? _guard;
    private DmnSessionGuard? _renderGuard;
    private string _draft = string.Empty;
    private bool _editing;
    private bool _inputChanged;
    private bool _accessChanged;
    private bool _lastReadOnly;
    private bool _parametersInitialized;

    [Inject] private IStringLocalizer<FluentDmnEditorStrings> Localizer { get; set; } = default!;

    /// <summary>The owning editing session.</summary>
    [Parameter, EditorRequired] public DmnEditorSession Session { get; set; } = default!;

    /// <summary>Accessible field label.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = string.Empty;

    /// <summary>Stable field identifier for host styling and tests.</summary>
    [Parameter] public string? Identifier { get; set; }

    /// <summary>Current model value, with null retained separately from an empty string.</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>Whether the control is read-only.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>Whether to use a multiline Fluent input.</summary>
    [Parameter] public bool Multiline { get; set; }

    /// <summary>Whether an optional value can be removed.</summary>
    [Parameter] public bool CanClear { get; set; }

    /// <summary>Permitted values, or null for a free-text control.</summary>
    [Parameter]
    public IReadOnlyList<DmnPropertyOption>? Options { get; set; }

    /// <summary>Notifies a containing form immediately before the guarded edit executes.</summary>
    [Parameter]
    public EventCallback EditStarted { get; set; }

    /// <summary>Creates the shared Core command for a new value.</summary>
    [Parameter, EditorRequired] public Func<string?, IDmnEditCommand> Command { get; set; } = default!;

    /// <summary>Reports committed or rejected operations to the editor.</summary>
    [Parameter] public EventCallback<DmnEditResult> Result { get; set; }

    private bool HasChanges => _editing
        && (!string.Equals(_draft, Value ?? string.Empty, StringComparison.Ordinal)
            || (Value is null && _inputChanged));

    private bool IsStale => _editing && (_accessChanged || (_guard is not null && !Session.IsCurrent(_guard)));

    private IEnumerable<DmnPropertyOption> SelectorOptions => Options is { } options
        && !options.Any(option => option.Value == _draft)
            ? new[] { new DmnPropertyOption(_draft, Value ?? string.Empty) }.Concat(options)
            : Options ?? [];

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Session);
        ArgumentNullException.ThrowIfNull(Command);
        if (_parametersInitialized && _lastReadOnly != ReadOnly && _editing) _accessChanged = true;
        _lastReadOnly = ReadOnly;
        _parametersInitialized = true;
        if (!_editing)
        {
            _draft = Value ?? string.Empty;
            _inputChanged = false;
            _renderGuard = Session.State.IsDisposed ? null : Session.CaptureGuard();
        }
    }

    private void BeginDraft()
    {
        if (ReadOnly || _editing) return;
        _guard = _renderGuard;
        _editing = true;
    }

    private void ChangeDraft(string? value)
    {
        if (ReadOnly) return;
        if (!_editing)
        {
            _guard = _renderGuard;
            _editing = true;
        }

        _draft = value ?? string.Empty;
        _inputChanged = true;
    }

    private async Task CommitAsync()
    {
        if (!HasChanges) return;
        await ExecuteAsync(_draft);
    }

    private async Task ClearAsync()
    {
        if (!_editing)
        {
            _guard = _renderGuard;
            _editing = true;
        }

        await ExecuteAsync(null);
    }

    private async Task ExecuteAsync(string? value)
    {
        await EditStarted.InvokeAsync();
        var result = ReadOnly
            ? DmnEditResult.Reject("DMN_READ_ONLY", "The editor is read-only.")
            : _accessChanged || _guard is null
                ? DmnEditResult.Reject("DMN_STALE_STATE", "The edit draft no longer belongs to the current session.")
                : Session.Execute(Command(value), _guard);

        if (result.IsSuccess)
        {
            _editing = false;
            _guard = null;
            _inputChanged = false;
            _accessChanged = false;
        }

        await Result.InvokeAsync(result);
    }

    private async Task ChangeSelectionAsync(string? value)
    {
        ChangeDraft(value);
        await CommitAsync();
    }

    private void Cancel()
    {
        _editing = false;
        _guard = null;
        _inputChanged = false;
        _accessChanged = false;
        _draft = Value ?? string.Empty;
        _renderGuard = Session.State.IsDisposed ? null : Session.CaptureGuard();
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key == "Escape")
        {
            Cancel();
        }
        else if (args.Key == "Enter" && !Multiline)
        {
            await CommitAsync();
        }
    }

    private string Text(string key, params object[] arguments) =>
        arguments.Length == 0 ? Localizer[key].Value : Localizer[key, arguments].Value;
}
