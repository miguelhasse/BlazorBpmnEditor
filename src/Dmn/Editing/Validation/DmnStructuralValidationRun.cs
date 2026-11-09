using System.Xml.Schema;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;
using InterchangeSeverity = Hasseware.AspNetCore.Components.Dmn.Serialization.DmnDiagnosticSeverity;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

internal sealed partial class DmnStructuralValidationRun(
    DmnDocument document,
    IDmnImportResolver? importResolver,
    IDmnExpressionValidator? expressionValidator,
    XmlSchemaSet? schemas)
{
    private readonly DmnDocument _document = document;
    private readonly IDmnImportResolver? _importResolver = importResolver;
    private readonly IDmnExpressionValidator? _expressionValidator = expressionValidator;
    private readonly XmlSchemaSet? _schemas = schemas;
    private readonly List<DmnValidationCheck> _checks = [];
    private readonly List<DmnDiagnostic> _diagnostics = [];
    private readonly List<DocumentContext> _contexts = [];
    private readonly Dictionary<DmnElementHandle, DocumentContext?> _importBindings = [];
    private readonly Dictionary<string, ResolvedDocument> _resolvedDocuments = new(StringComparer.Ordinal);
    private bool _importsComplete = true;
    private bool _referencesComplete = true;
    private bool _graphComplete = true;
    private bool _diagramComplete = true;
    private bool _draftComplete = true;

    public async ValueTask<DmnValidationReport> RunAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _contexts.Add(new DocumentContext(_document));
        CheckExportAndSchema(cancellationToken);
        await ResolveImportsAsync(cancellationToken).ConfigureAwait(false);
        CheckStructure(cancellationToken);
        CheckReferencesAndDiagram(cancellationToken);
        await CheckExpressionsAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return new DmnValidationReport(_checks, _diagnostics);
    }

    private void CheckExportAndSchema(CancellationToken cancellationToken)
    {
        var export = DmnXmlWriter.Write(_document);
        foreach (var diagnostic in export.Diagnostics)
        {
            Add(
                diagnostic.Code,
                diagnostic.Severity switch
                {
                    InterchangeSeverity.Error => DmnDiagnosticSeverity.Error,
                    InterchangeSeverity.Warning => DmnDiagnosticSeverity.Warning,
                    _ => DmnDiagnosticSeverity.Information,
                },
                diagnostic.Message,
                handle: diagnostic.Handle);
        }

        _checks.Add(new DmnValidationCheck(
            "export-safety",
            export.Success ? DmnValidationCheckStatus.Completed : DmnValidationCheckStatus.Failed,
            Detail: export.Success ? null : "The current snapshot cannot be exported without loss."));
        if (_schemas is null)
        {
            _checks.Add(new DmnValidationCheck("schema", DmnValidationCheckStatus.NotChecked, Detail: "No offline DMN 1.6 schema set was supplied."));
            return;
        }

        if (!export.Success)
        {
            _checks.Add(new DmnValidationCheck("schema", DmnValidationCheckStatus.NotChecked, Detail: "Export failed before schema validation."));
            return;
        }

        try
        {
            var schemaResult = DmnXmlSchemaValidation.Validate(export.Bytes!.AsMemory(), _schemas, cancellationToken);
            foreach (var diagnostic in schemaResult.Diagnostics)
            {
                _diagnostics.Add(new DmnDiagnostic(
                    "DMN_SCHEMA",
                    diagnostic.Severity == XmlSeverityType.Error ? DmnDiagnosticSeverity.Error : DmnDiagnosticSeverity.Warning,
                    diagnostic.Message)
                {
                    LineNumber = diagnostic.LineNumber > 0 ? diagnostic.LineNumber : null,
                    LinePosition = diagnostic.LinePosition > 0 ? diagnostic.LinePosition : null,
                });
            }

            _checks.Add(new DmnValidationCheck("schema", DmnValidationCheckStatus.Completed, "DMN 1.6 XML Schema"));
        }
        catch (ArgumentException exception)
        {
            Add("DMN_SCHEMA_UNAVAILABLE", DmnDiagnosticSeverity.Warning, exception.Message);
            _checks.Add(new DmnValidationCheck("schema", DmnValidationCheckStatus.Failed, Detail: "The supplied schema set could not be used."));
        }
    }

    private void Add(
        string code,
        DmnDiagnosticSeverity severity,
        string message,
        DmnNode? node = null,
        string? property = null,
        DmnElementHandle? handle = null,
        int? offset = null,
        int? length = null)
    {
        _diagnostics.Add(new DmnDiagnostic(code, severity, message)
        {
            ElementHandle = (handle ?? node?.Handle)?.ToString(),
            ElementId = node is null ? null : GetId(node),
            Property = property,
            Offset = offset,
            Length = length,
        });
    }

    private static string? GetId(DmnNode node) => node switch
    {
        DmnElement element => element.Id,
        DmnDiagramModel diagram => diagram.Id,
        DmnDiagramElement element => element.Id,
        DmnDiagramLabel label => label.Id,
        DmnDividerLine divider => divider.Id,
        _ => null,
    };

    private sealed class DocumentContext
    {
        public DocumentContext(DmnDocument document)
        {
            Document = document;
            SemanticNodes = DmnModelTraversal.SemanticNodes(document).ToArray();
            DiagramNodes = DmnModelTraversal.DiagramNodes(document).ToArray();
            ElementsById = SemanticNodes.OfType<DmnElement>()
                .Where(static item => !string.IsNullOrEmpty(item.Id))
                .GroupBy(static item => item.Id!, StringComparer.Ordinal)
                .ToDictionary(static group => group.Key, static group => group.ToArray(), StringComparer.Ordinal);
            OpaqueSource = InspectOpaqueSource(document, SemanticNodes);
        }

        public DmnDocument Document { get; }

        public DmnNode[] SemanticNodes { get; }

        public DmnNode[] DiagramNodes { get; }

        public Dictionary<string, DmnElement[]> ElementsById { get; }

        public OpaqueSourceIndex OpaqueSource { get; }
    }

    private sealed record ResolvedDocument(string Namespace, string? Revision, byte[] Content, DocumentContext Context);
}
