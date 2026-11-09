using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

internal sealed partial class DmnStructuralValidationRun
{
    private async ValueTask ResolveImportsAsync(CancellationToken cancellationToken)
    {
        var overall = DmnValidationCheckStatus.Completed;
        foreach (var import in _document.Imports)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var status = DmnValidationCheckStatus.NotChecked;
            var detail = "The import could not be resolved.";
            DocumentContext? resolved = null;
            if (string.IsNullOrWhiteSpace(import.Namespace))
            {
                Add("DMN_IMPORT_NAMESPACE_MISSING", DmnDiagnosticSeverity.Error, "An import must declare its namespace.", import, "namespace");
            }
            else
            {
                try
                {
                    var result = await DmnImportResolution.ReadAsync(
                        new DmnImportReference(import.Namespace, import.LocationUri, import.ImportType, import.Name),
                        _importResolver,
                        cancellationToken).ConfigureAwait(false);
                    if (result.Status == DmnImportReadStatus.Read)
                    {
                        (resolved, status, detail) = ReadResolvedImport(result, import);
                    }
                    else
                    {
                        status = result.Status switch
                        {
                            DmnImportReadStatus.UnsupportedVersion => DmnValidationCheckStatus.Unsupported,
                            DmnImportReadStatus.InvalidXml or DmnImportReadStatus.NamespaceMismatch => DmnValidationCheckStatus.Failed,
                            _ when result.Resolution.Status == DmnImportResolutionStatus.Unsupported => DmnValidationCheckStatus.Unsupported,
                            _ => DmnValidationCheckStatus.NotChecked,
                        };
                        detail = result.Detail ?? $"Import resolution returned {result.Resolution.Status}.";
                        var code = result.Status switch
                        {
                            DmnImportReadStatus.InvalidXml => "DMN_IMPORT_INVALID",
                            DmnImportReadStatus.UnsupportedVersion => "DMN_IMPORT_VERSION_UNSUPPORTED",
                            DmnImportReadStatus.NamespaceMismatch => "DMN_IMPORT_NAMESPACE_MISMATCH",
                            _ => "DMN_IMPORT_UNRESOLVED",
                        };
                        Add(code, DmnDiagnosticSeverity.Warning, detail, import, "namespace");
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    status = DmnValidationCheckStatus.Failed;
                    detail = $"The import resolver failed: {exception.Message}";
                    Add("DMN_IMPORT_RESOLVER_FAILED", DmnDiagnosticSeverity.Warning, detail, import, "namespace");
                }
            }

            _importBindings[import.Handle] = resolved;
            _checks.Add(new DmnValidationCheck($"import:{import.Handle}", status, Detail: status == DmnValidationCheckStatus.Completed ? null : detail));
            overall = Combine(overall, status);
            if (status != DmnValidationCheckStatus.Completed)
            {
                _importsComplete = false;
                _graphComplete = false;
            }
        }

        foreach (var context in _contexts.Skip(1))
        {
            if (context.Document.Imports.IsEmpty) continue;
            _importsComplete = false;
            _graphComplete = false;
            overall = Combine(overall, DmnValidationCheckStatus.NotChecked);
            Add(
                "DMN_TRANSITIVE_IMPORTS_UNCHECKED",
                DmnDiagnosticSeverity.Warning,
                "A resolved import contains further imports; their closure has not been resolved.",
                context.Document.Definitions,
                "imports");
        }

        _checks.Add(new DmnValidationCheck(
            "imports",
            overall,
            Detail: overall == DmnValidationCheckStatus.Completed ? null : "One or more imports remain unresolved or unchecked."));
    }

    private (DocumentContext? Context, DmnValidationCheckStatus Status, string Detail) ReadResolvedImport(
        DmnImportReadResult result,
        DmnImport import)
    {
        var resolved = result.Resolution.Document!;
        var bytes = resolved.Content.ToArray();
        if (_resolvedDocuments.TryGetValue(resolved.DocumentId, out var existing))
        {
            if (!string.Equals(existing.Namespace, resolved.NamespaceUri, StringComparison.Ordinal)
                || !string.Equals(existing.Revision, resolved.Revision, StringComparison.Ordinal)
                || !existing.Content.AsSpan().SequenceEqual(bytes))
            {
                const string collision = "The resolver returned different documents for the same host identity.";
                Add("DMN_IMPORT_ID_COLLISION", DmnDiagnosticSeverity.Warning, collision, import, "namespace");
                return (null, DmnValidationCheckStatus.Failed, collision);
            }

            return (existing.Context, DmnValidationCheckStatus.Completed, string.Empty);
        }

        var imported = result.Import!;
        var context = new DocumentContext(imported.Document);
        _contexts.Add(context);
        _resolvedDocuments.Add(resolved.DocumentId, new ResolvedDocument(resolved.NamespaceUri, resolved.Revision, bytes, context));
        foreach (var diagnostic in imported.Diagnostics)
        {
            Add("DMN_IMPORT_CONTENT_NOTICE", DmnDiagnosticSeverity.Warning, diagnostic.Message, import, "namespace");
        }

        return (context, DmnValidationCheckStatus.Completed, string.Empty);
    }

    private static DmnValidationCheckStatus Combine(DmnValidationCheckStatus first, DmnValidationCheckStatus second)
    {
        if (first == DmnValidationCheckStatus.Failed || second == DmnValidationCheckStatus.Failed) return DmnValidationCheckStatus.Failed;
        if (first == DmnValidationCheckStatus.Unsupported || second == DmnValidationCheckStatus.Unsupported) return DmnValidationCheckStatus.Unsupported;
        if (first == DmnValidationCheckStatus.NotChecked || second == DmnValidationCheckStatus.NotChecked) return DmnValidationCheckStatus.NotChecked;
        return DmnValidationCheckStatus.Completed;
    }
}
