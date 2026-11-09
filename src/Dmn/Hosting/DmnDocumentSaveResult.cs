namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>A host's response to a conditional DMN document save.</summary>
/// <param name="Status">Whether the write happened.</param>
/// <param name="Revision">The new revision after a save, or the current revision after a conflict when known.</param>
/// <param name="Detail">Optional host-provided failure detail.</param>
public sealed record DmnDocumentSaveResult(
    DmnDocumentSaveStatus Status,
    string? Revision = null,
    string? Detail = null);
