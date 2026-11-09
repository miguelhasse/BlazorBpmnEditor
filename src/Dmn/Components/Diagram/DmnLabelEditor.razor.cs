using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The inline label editor drawn over a DMN diagram label, mirroring the BPMN label editor.
/// </summary>
/// <remarks>
/// Enter commits and Shift+Enter inserts a line break, because a DMN label legitimately contains
/// them. Escape abandons the edit and blur commits it, since a user who clicks away has finished
/// typing rather than changed their mind.
/// </remarks>
public partial class DmnLabelEditor : ComponentBase
{
    private ElementReference _input;
    private DmnLabelEditRequest? _openedFor;
    private bool _focusPending;
    private bool _closed;

    /// <summary>What the canvas measured; <see langword="null"/> while no label is being edited.</summary>
    [Parameter]
    public DmnLabelEditRequest? Request { get; set; }

    /// <summary>Accessible name of the text box.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Raised once with the edited text when the edit is committed.</summary>
    [Parameter]
    public EventCallback<string> OnCommit { get; set; }

    /// <summary>Raised once when the edit is abandoned.</summary>
    [Parameter]
    public EventCallback OnCancel { get; set; }

    /// <summary>The text being edited.</summary>
    protected string EditText { get; set; } = string.Empty;

    /// <summary>The measured box in client pixels; the canvas keeps it current while editing.</summary>
    protected string BoxStyle => Request is null
        ? string.Empty
        : string.Create(
            CultureInfo.InvariantCulture,
            $"left:{Request.Left:0.##}px;top:{Request.Top:0.##}px;width:{Request.Width:0.##}px;height:{Request.Height:0.##}px");

    /// <summary>The canvas's own text metrics, scaled to what is on screen.</summary>
    protected string TextStyle => Request is null
        ? string.Empty
        : string.Create(
            CultureInfo.InvariantCulture,
            $"font-size:{Request.FontSize * Request.Scale:0.##}px;line-height:{Request.LineHeight * Request.Scale:0.##}px;"

            + $"text-align:{Alignment}");

    private string Alignment => Request?.TextAlign is "left" ? "left" : "center";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Request is null)
        {
            _openedFor = null;
            return;
        }

        // Seeded once per opening so an unrelated parent render does not overwrite what is being typed.
        if (ReferenceEquals(_openedFor, Request))
        {
            return;
        }

        _openedFor = Request;
        _closed = false;
        _focusPending = true;
        EditText = Request.Text;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_focusPending || Request is null)
        {
            return;
        }

        _focusPending = false;
        await _input.FocusAsync();
    }

    /// <summary>Commits the text being edited.</summary>
    /// <returns>A task that completes once the edit is committed.</returns>
    protected Task CommitAsync()
    {
        if (!TryClose())
        {
            return Task.CompletedTask;
        }

        return OnCommit.InvokeAsync(EditText.ReplaceLineEndings("\n"));
    }

    /// <summary>Enter commits, Shift+Enter is a line break, Escape cancels.</summary>
    /// <param name="args">The key event.</param>
    /// <returns>A task that completes once the key has been handled.</returns>
    protected Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Key == "Enter" && !args.ShiftKey)
        {
            return CommitAsync();
        }

        if (args.Key == "Escape" && TryClose())
        {
            return OnCancel.InvokeAsync();
        }

        return Task.CompletedTask;
    }

    private bool TryClose()
    {
        if (Request is null || _closed)
        {
            return false;
        }

        _closed = true;
        return true;
    }
}
