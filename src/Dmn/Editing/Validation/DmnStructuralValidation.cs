using System.Xml.Schema;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>Coordinates structural, reference, diagram, schema, import, and optional syntax checks.</summary>
public static class DmnStructuralValidation
{
    /// <summary>Validates an immutable document without executing expressions or fetching imports directly.</summary>
    /// <param name="document">The exact document snapshot to validate.</param>
    /// <param name="importResolver">An optional host-controlled import resolver.</param>
    /// <param name="expressionValidator">An optional language and dialect-aware expression validator.</param>
    /// <param name="schemas">An optional precompiled offline DMN 1.6 schema set.</param>
    /// <param name="cancellationToken">Cancels obsolete work.</param>
    /// <returns>Diagnostics and explicit completion status for every configured check.</returns>
    public static ValueTask<DmnValidationReport> ValidateAsync(
        DmnDocument document,
        IDmnImportResolver? importResolver = null,
        IDmnExpressionValidator? expressionValidator = null,
        XmlSchemaSet? schemas = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new DmnStructuralValidationRun(document, importResolver, expressionValidator, schemas)
            .RunAsync(cancellationToken);
    }
}
