using System.Xml;
using System.Xml.Schema;

using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>Validates DMN 1.6 XML against a caller-supplied, precompiled offline schema set.</summary>
public static class DmnXmlSchemaValidation
{
    /// <summary>Checks XML well-formedness, the DMN version, and XML Schema constraints without changing the document.</summary>
    /// <param name="content">The original XML bytes, including any encoding declaration.</param>
    /// <param name="schemas">A compiled schema set containing the DMN 1.6 definitions element and its imports.</param>
    /// <param name="cancellationToken">Cancels validation of obsolete documents.</param>
    /// <returns>Schema findings; semantic and expression validation must run separately.</returns>
    /// <exception cref="ArgumentException">The schema set is uncompiled or does not define DMN 1.6 definitions.</exception>
    public static DmnXmlSchemaValidationResult Validate(
        ReadOnlyMemory<byte> content,
        XmlSchemaSet schemas,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(schemas);
        cancellationToken.ThrowIfCancellationRequested();

        var definitionsName = new XmlQualifiedName("definitions", Dmn16SchemaSet.ModelNamespace);
        if (!schemas.IsCompiled || schemas.GlobalElements[definitionsName] is not XmlSchemaElement)
        {
            throw new ArgumentException("A compiled schema set containing the DMN 1.6 definitions element is required.", nameof(schemas));
        }

        if (content.Length > DmnXmlReader.MaximumBytes)
        {
            return new DmnXmlSchemaValidationResult(Array.AsReadOnly<DmnXmlSchemaDiagnostic>(
            [
                new DmnXmlSchemaDiagnostic(XmlSeverityType.Error, "The DMN document exceeds the input size limit.", 0, 0),
            ]));
        }

        var diagnostics = new List<DmnXmlSchemaDiagnostic>();
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = DmnXmlReader.MaximumBytes,
            ValidationType = ValidationType.Schema,
            ValidationFlags = XmlSchemaValidationFlags.ProcessIdentityConstraints | XmlSchemaValidationFlags.ReportValidationWarnings,
            Schemas = schemas,
        };
        settings.ValidationEventHandler += (_, args) =>
        {
            var exception = args.Exception;
            diagnostics.Add(new DmnXmlSchemaDiagnostic(args.Severity, args.Message, exception.LineNumber, exception.LinePosition));
        };

        using var stream = new MemoryStream(content.ToArray(), writable: false);
        using var reader = XmlReader.Create(stream, settings);
        var foundRoot = false;
        try
        {
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!foundRoot && reader.NodeType == XmlNodeType.Element && reader.Depth == 0)
                {
                    foundRoot = true;
                    if (reader.LocalName != definitionsName.Name || reader.NamespaceURI != definitionsName.Namespace)
                    {
                        var line = (IXmlLineInfo)reader;
                        diagnostics.Add(new DmnXmlSchemaDiagnostic(
                            XmlSeverityType.Error,
                            "The document root must be a DMN 1.6 definitions element.",
                            line.HasLineInfo() ? line.LineNumber : 0,
                            line.HasLineInfo() ? line.LinePosition : 0));
                    }
                }
            }
        }
        catch (XmlException exception)
        {
            diagnostics.Add(new DmnXmlSchemaDiagnostic(
                XmlSeverityType.Error,
                exception.Message,
                exception.LineNumber,
                exception.LinePosition));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DmnXmlSchemaValidationResult(diagnostics.AsReadOnly());
    }
}
