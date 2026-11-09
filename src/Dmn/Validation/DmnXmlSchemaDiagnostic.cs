using System.Xml.Schema;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>A schema or well-formedness finding in a DMN XML document.</summary>
/// <param name="Severity">Whether the finding is an error or a warning.</param>
/// <param name="Message">The schema validator's message.</param>
/// <param name="LineNumber">The one-based line number, or zero when unavailable.</param>
/// <param name="LinePosition">The one-based position in the line, or zero when unavailable.</param>
public sealed record DmnXmlSchemaDiagnostic(
    XmlSeverityType Severity,
    string Message,
    int LineNumber,
    int LinePosition);
