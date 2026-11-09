using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Bpmn.Fluent.Demo.Client.Dmn;

/// <summary>Asks before a sample or file replaces a model with unsaved changes.</summary>
public sealed partial class DemoDmnReplaceConfirmation : ComponentBase
{
    private ElementReference _dialog;
    private string? _focused;

    /// <summary>The name of the sample or file waiting to replace the model, or null when nothing is pending.</summary>
    [Parameter]
    public string? Pending { get; set; }

    /// <summary>Raised when the user discards the unsaved changes.</summary>
    [Parameter]
    public EventCallback Confirmed { get; set; }

    /// <summary>Raised when the user keeps the current model.</summary>
    [Parameter]
    public EventCallback Cancelled { get; set; }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Pending is null)
        {
            _focused = null;
            return;
        }

        if (_focused == Pending) return;
        _focused = Pending;
        await _dialog.FocusAsync();
    }

    private Task OnKeyDown(KeyboardEventArgs args) =>
        args.Key == "Escape" ? Cancelled.InvokeAsync() : Task.CompletedTask;
}
