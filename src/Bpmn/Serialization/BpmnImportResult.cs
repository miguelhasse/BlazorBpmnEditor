using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.AspNetCore.Components.Bpmn.Serialization;

/// <summary>The result of reading a BPMN document.</summary>
/// <param name="Document">The document as this library's semantic model.</param>
/// <param name="Diagnostics">
/// Every finding, in the order the reader produced them. Surfaced rather than thrown: a document
/// that is partly unreadable is still worth showing, and the specification's import pipeline
/// (section 5.5) explicitly wants all issues retained instead of stopping at the first.
/// </param>
/// <param name="SchemaValidationStatus">Whether validation ran against the supplied schema set.</param>
public sealed record BpmnImportResult(
    BpmnDocument Document,
    IReadOnlyList<BpmnImportDiagnostic> Diagnostics,
    BpmnSchemaValidationStatus SchemaValidationStatus = BpmnSchemaValidationStatus.NotRun)
{
    /// <summary>True when nothing was dropped, so the document round-trips without loss.</summary>
    public bool IsLossless => !Diagnostics.Any(d => d.Severity == BpmnImportSeverity.Dropped);
}
