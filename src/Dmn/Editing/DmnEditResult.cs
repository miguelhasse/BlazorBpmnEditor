using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>The immutable outcome of a DMN command or guarded session operation.</summary>
public sealed record DmnEditResult
{
    private DmnEditResult(
        DmnDocument? document,
        bool isChanged,
        string? errorCode,
        string? message,
        ImmutableArray<DmnInterchangeDiagnostic> diagnostics)
    {
        Document = document;
        IsChanged = isChanged;
        ErrorCode = errorCode;
        Message = message;
        Diagnostics = diagnostics;
    }

    /// <summary>The candidate or committed document, or null when the operation was refused.</summary>
    public DmnDocument? Document { get; }

    /// <summary>Whether the operation succeeded.</summary>
    public bool IsSuccess => Document is not null;

    /// <summary>Whether the operation changed the document.</summary>
    public bool IsChanged { get; }

    /// <summary>Stable refusal code, when unsuccessful.</summary>
    public string? ErrorCode { get; }

    /// <summary>Explanation of a refusal, when unsuccessful.</summary>
    public string? Message { get; }

    /// <summary>Loss-awareness or normalization notices from the export safety check.</summary>
    public ImmutableArray<DmnInterchangeDiagnostic> Diagnostics { get; }

    /// <summary>Returns a changed candidate.</summary>
    public static DmnEditResult Success(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new DmnEditResult(document, true, null, null, []);
    }

    /// <summary>Returns an unchanged candidate.</summary>
    public static DmnEditResult NoChange(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new DmnEditResult(document, false, null, null, []);
    }

    /// <summary>Refuses an edit without exposing a partial candidate.</summary>
    public static DmnEditResult Reject(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new DmnEditResult(null, false, code, message, []);
    }

    internal static DmnEditResult Committed(
        DmnDocument document,
        ImmutableArray<DmnInterchangeDiagnostic> diagnostics) =>
        new(document, true, null, null, diagnostics);

    internal static DmnEditResult Unsafe(ImmutableArray<DmnInterchangeDiagnostic> diagnostics) =>
        new(null, false, "DMN_EDIT_UNSAFE", "The edit cannot be exported without losing preserved content.", diagnostics);
}
