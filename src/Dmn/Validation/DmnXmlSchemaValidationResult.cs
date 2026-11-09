using System.Xml.Schema;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>The result of XML Schema validation, not a complete semantic or FEEL validation.</summary>
public sealed class DmnXmlSchemaValidationResult
{
    internal DmnXmlSchemaValidationResult(IReadOnlyList<DmnXmlSchemaDiagnostic> diagnostics)
    {
        Diagnostics = diagnostics;
    }

    /// <summary>Schema, well-formedness, and namespace findings.</summary>
    public IReadOnlyList<DmnXmlSchemaDiagnostic> Diagnostics { get; }

    /// <summary>Whether XML Schema validation found no errors.</summary>
    public bool IsSchemaValid => !Diagnostics.Any(diagnostic => diagnostic.Severity == XmlSeverityType.Error);
}
