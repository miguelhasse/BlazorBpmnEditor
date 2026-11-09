namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>An immutable clipboard snapshot or an explicit, all-or-nothing capture refusal.</summary>
public sealed record DmnGraphCaptureResult
{
    internal DmnGraphCaptureResult(DmnGraphClipboard? clipboard, string? errorCode = null, string? message = null)
    {
        Clipboard = clipboard;
        ErrorCode = errorCode;
        Message = message;
    }

    /// <summary>The detached snapshot, or null when capture was refused.</summary>
    public DmnGraphClipboard? Clipboard { get; }

    /// <summary>Whether the entire selection was captured.</summary>
    public bool IsSuccess => Clipboard is not null;

    /// <summary>A stable refusal code.</summary>
    public string? ErrorCode { get; }

    /// <summary>The reason no clipboard was produced.</summary>
    public string? Message { get; }
}
