using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Keyboard-accessible actions for one decision-table column.</summary>
public sealed partial class DmnTableColumnActions : ComponentBase
{
    private DmnEditorLocalizer _localizer = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    /// <summary>Whether mutations are disabled.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>The column's zero-based position.</summary>
    [Parameter]
    public int Position { get; set; }

    /// <summary>The number of columns in this group.</summary>
    [Parameter]
    public int Count { get; set; }

    /// <summary>The localized column name.</summary>
    [Parameter]
    public string Label { get; set; } = string.Empty;

    /// <summary>Requests a zero-based final position.</summary>
    [Parameter]
    public EventCallback<int> MoveRequested { get; set; }

    /// <summary>Requests explicit removal.</summary>
    [Parameter]
    public EventCallback RemoveRequested { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized() => _localizer = new DmnEditorLocalizer(Services);

    private string Text(string key, params object[] arguments) => _localizer.Text(key, arguments);

    private Task MoveEarlierAsync() => ReadOnly || Position <= 0
        ? Task.CompletedTask
        : MoveRequested.InvokeAsync(Position - 1);

    private Task MoveLaterAsync() => ReadOnly || Position >= Count - 1
        ? Task.CompletedTask
        : MoveRequested.InvokeAsync(Position + 1);

    private Task RemoveAsync() => ReadOnly ? Task.CompletedTask : RemoveRequested.InvokeAsync();
}
