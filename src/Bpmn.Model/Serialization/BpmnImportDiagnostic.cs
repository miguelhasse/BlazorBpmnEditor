namespace Hasseware.AspNetCore.Components.Bpmn.Serialization;

/// <summary>How much of an element survived a read.</summary>
public enum BpmnImportSeverity
{
    /// <summary>Nothing was lost; the finding is informational.</summary>
    Info,

    /// <summary>The element was read, but some of its content could not be represented.</summary>
    Degraded,

    /// <summary>The element could not be read at all.</summary>
    Dropped,

    /// <summary>The XML parsed, but it failed a supplied BPMN XML Schema validation set.</summary>
    SchemaError,
}

/// <summary>One element-scoped finding from reading a document.</summary>
/// <param name="Severity">How much was lost.</param>
/// <param name="Message">What the document said and what the reader did about it.</param>
/// <param name="ElementId">The element the finding is about, when it is about one.</param>
/// <param name="ContainerId">The Process or Collaboration it occurred in, when scoped to one.</param>
public sealed record BpmnImportDiagnostic(
    BpmnImportSeverity Severity,
    string Message,
    string? ElementId = null,
    string? ContainerId = null);
