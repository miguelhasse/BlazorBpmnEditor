using Bpmn.Demo.Shared.Dmn;
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Bpmn.Fluent.Demo.Client.Pages;

/// <summary>Demonstrates BPMN business rule tasks linked to a host-managed DMN decision catalog.</summary>
public sealed partial class DmnIntegrationDemo : ComponentBase, IDisposable, IBpmnDecisionNavigator
{
    private const string DocumentId = "eligibility";
    private readonly CancellationTokenSource _lifetime = new();
    private readonly BpmnOptions _decisionOptions = CreateDecisionOptions();
    private DemoDmnWorkspace? _workspace;
    private DemoDmnDecisionCatalog? _catalog;
    private FluentBpmnDecisionContext? _fluentDecisionContext;
    private BpmnDocument? _bpmnDocument;
    private FluentBpmnEditor? _fluentEditor;
    private BpmnEditorSession? _initializedBpmnSession;
    private ElementReference _modelHeading;
    private ElementReference _importHeading;
    private FluentButton? _reloadButton;
    private DmnImportResult? _importOffer;
    private DmnSessionGuard? _importGuard;
    private IReadOnlyList<DmnInterchangeDiagnostic> _diagnostics = [];
    private string? _importFileName;
    private string? _downloadUrl;
    private string? _status;
    private string _catalogRevision = Guid.NewGuid().ToString("N");
    private long _importGeneration;
    private bool _showImport;
    private bool _focusImport;
    private bool _focusReload;
    private bool _offerReload;
    private bool _readOnly;
    private bool _busy;
    private bool _hasError;
    private bool _disposed;

    [Inject]
    private HttpClient Http { get; set; } = default!;

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        try
        {
            var dmnBytes = await Http.GetByteArrayAsync("samples/eligibility.dmn", _lifetime.Token);
            var bpmnXml = await Http.GetStringAsync("samples/eligibility-process.bpmn", _lifetime.Token);
            var imported = DmnXmlReader.Read(dmnBytes.AsMemory());
            var bpmn = BpmnXmlReader.Read(bpmnXml);
            var host = new DemoDmnDocumentHost(DocumentId, dmnBytes);
            var opened = await DmnDocumentHosting.OpenAsync(host, DocumentId, _lifetime.Token);
            if (opened.Status != DmnDocumentReadStatus.Found)
            {
                throw new InvalidOperationException(opened.Detail ?? opened.Status.ToString());
            }

            _workspace = new DemoDmnWorkspace(host, imported.Document, DocumentId, opened.Revision!);
            _catalog = new DemoDmnDecisionCatalog(host, DocumentId);
            _bpmnDocument = bpmn.Document;
            _diagnostics = imported.Diagnostics;
            RefreshDecisionContext();
            SelectSampleDecision();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or DmnXmlException
            or BpmnXmlException or InvalidOperationException)
        {
            SetStatus(Localizer["Dmn.LoadFailed", exception.Message], isError: true);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var session = _fluentEditor?.Session;
        if (session is not null && !ReferenceEquals(session, _initializedBpmnSession))
        {
            _initializedBpmnSession = session;
            await session.SetSelectionAsync(["check_eligibility"]);
        }

        if (_focusImport && _showImport && !_disposed)
        {
            _focusImport = false;
            await _importHeading.FocusAsync();
        }
        else if (_focusReload && !_disposed)
        {
            _focusReload = false;
            if (_reloadButton?.Element is { } reload) await reload.FocusAsync();
        }
    }

    /// <inheritdoc />
    public async Task OpenAsync(BpmnDecisionNavigationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (!request.IsCurrent) return;
        if (_workspace is not { } workspace
            || request.Decision.DocumentId != workspace.Session.SourceIdentity
            || request.Decision.ModelNamespace != workspace.Session.Document.Definitions.Namespace)
        {
            throw new InvalidOperationException(Localizer["Dmn.OpenDecisionFailed"]);
        }

        var matches = workspace.Session.Document.DrgElements.OfType<DmnDecision>()
            .Where(decision => decision.Id == request.Decision.DecisionId).Take(2).ToArray();
        if (matches.Length != 1 || !request.IsCurrent)
        {
            throw new InvalidOperationException(Localizer["Dmn.OpenDecisionFailed"]);
        }

        if (request.IsBpmnReadOnly) workspace.Session.SetReadOnly(true);
        var diagram = workspace.Session.Selection?.Diagram
            ?? workspace.Session.Document.DiagramInterchange?.Diagrams.FirstOrDefault()?.Handle;
        var alreadyOpen = workspace.Session.DrilledElement == matches[0].Handle;
        if (!workspace.Session.Select(new DmnEditorSelection(matches[0].Handle, diagram))
            || !workspace.Session.OpenLogic(matches[0].Handle))
        {
            throw new InvalidOperationException(Localizer["Dmn.OpenDecisionFailed"]);
        }

        SetStatus(Localizer["Dmn.OpenedDecision", matches[0].Name ?? request.Decision.DecisionId], isError: false);
        await InvokeAsync(StateHasChanged);
        cancellationToken.ThrowIfCancellationRequested();

        // Opening the logic moves focus into it; an already open logic view leaves focus here.
        if (alreadyOpen && request.IsCurrent) await _modelHeading.FocusAsync();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        _lifetime.Cancel();
        _workspace?.Dispose();
        _lifetime.Dispose();
    }

    private static BpmnOptions CreateDecisionOptions()
    {
        var options = new BpmnOptions();
        options.Extensions.AlwaysOfferRegisteredSchemas = false;
        options.UseDecisionProfile(new ZeebeDecisionBindingAdapter());
        return options;
    }

    private void RefreshDecisionContext()
    {
        _catalogRevision = Guid.NewGuid().ToString("N");
        _fluentDecisionContext = new FluentBpmnDecisionContext
        {
            Catalog = _catalog,
            Resolver = _catalog,
            Navigator = this,
            CatalogRevision = _catalogRevision,
        };
    }

    private void SelectSampleDecision()
    {
        if (_workspace is not { } workspace) return;
        var decision = workspace.Session.Document.DrgElements.OfType<DmnDecision>()
            .SingleOrDefault(item => item.Id == "eligibility_decision");
        if (decision is null) return;
        var diagram = workspace.Session.Document.DiagramInterchange?.Diagrams.FirstOrDefault()?.Handle;
        workspace.Session.Select(new DmnEditorSelection(decision.Handle, diagram));
        workspace.Session.OpenLogic(decision.Handle);
    }

    private string StatusText => _status ?? (_workspace is null ? Localizer["Dmn.Loading"] : string.Empty);

    private void BpmnChanged(BpmnDocument document) => _bpmnDocument = document;

    private void DmnChanged(DmnDocument document)
    {
        if (_disposed) return;
        _downloadUrl = null;
    }

    private void ChangeReadOnly(bool value)
    {
        _readOnly = value;
        _workspace?.Session.SetReadOnly(_readOnly);
        if (_readOnly) CancelImport();
    }

    private async Task SaveAsync()
    {
        if (_workspace is not { } workspace || _busy) return;
        _busy = true;
        try
        {
            var outcome = await workspace.SaveAsync(_lifetime.Token);
            if (outcome.Export is { } export) _diagnostics = export.Diagnostics;
            if (outcome.Status is DemoDmnSaveStatus.Saved or DemoDmnSaveStatus.SavedEarlierSnapshot
                or DemoDmnSaveStatus.SavedDetached)
            {
                RefreshDecisionContext();
            }

            var (key, error) = outcome.Status switch
            {
                DemoDmnSaveStatus.Saved => ("Dmn.Saved", false),
                DemoDmnSaveStatus.SavedEarlierSnapshot => ("Dmn.SavedEarlier", false),
                DemoDmnSaveStatus.SavedDetached => ("Dmn.SavedDetached", true),
                DemoDmnSaveStatus.Conflict => ("Dmn.SaveConflict", true),
                DemoDmnSaveStatus.NotFound => ("Dmn.SourceNotFound", true),
                DemoDmnSaveStatus.Forbidden => ("Dmn.SourceForbidden", true),
                DemoDmnSaveStatus.Unavailable => ("Dmn.SourceUnavailable", true),
                DemoDmnSaveStatus.ReadOnly => ("Dmn.OperationReadOnly", true),
                DemoDmnSaveStatus.Stale => ("Dmn.OperationStale", true),
                DemoDmnSaveStatus.Busy => ("Dmn.OperationBusy", true),
                _ => ("Dmn.ExportFailed", true),
            };
            var message = key == "Dmn.ExportFailed"
                ? Localizer[key, DiagnosticText(outcome.Export)] : Localizer[key];
            SetStatus(WithDetail(message, outcome.Detail), error);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or InvalidOperationException)
        {
            SetStatus(Localizer["Dmn.SaveFailed", exception.Message], isError: true);
        }
        finally
        {
            _busy = false;
        }
    }

    private void OfferReload() => _offerReload = true;

    private async Task CancelReloadAsync()
    {
        _offerReload = false;
        if (_reloadButton?.Element is { } reload) await reload.FocusAsync();
    }

    private async Task ReloadAsync()
    {
        if (_workspace is not { } workspace || _busy) return;
        _busy = true;
        try
        {
            var outcome = await workspace.ReloadAsync(_lifetime.Token);
            if (outcome.IsStale)
            {
                SetStatus(Localizer["Dmn.OperationStale"], isError: true);
            }
            else if (outcome.Import is { } imported)
            {
                _diagnostics = imported.Diagnostics;
                _downloadUrl = null;
                _offerReload = false;
                _focusReload = true;
                CancelImport();
                RefreshDecisionContext();
                SelectSampleDecision();
                SetStatus(Localizer["Dmn.Reloaded"], isError: false);
            }
            else
            {
                var key = outcome.Status switch
                {
                    DmnDocumentReadStatus.NotFound => "Dmn.SourceNotFound",
                    DmnDocumentReadStatus.Forbidden => "Dmn.SourceForbidden",
                    _ => "Dmn.SourceUnavailable",
                };
                SetStatus(WithDetail(Localizer[key], outcome.Detail), isError: true);
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or DmnXmlException or InvalidOperationException)
        {
            SetStatus(Localizer["Dmn.LoadFailed", exception.Message], isError: true);
        }
        finally
        {
            _busy = false;
        }
    }

    private void ShowImport()
    {
        _importGeneration++;
        _showImport = true;
        _focusImport = true;
        _importOffer = null;
        _importGuard = null;
    }

    private async Task CancelImportFromButtonAsync()
    {
        CancelImport();
        await _modelHeading.FocusAsync();
    }

    private async Task ReadImportAsync(InputFileChangeEventArgs args)
    {
        if (_workspace is not { } workspace || _readOnly || _busy) return;
        var guard = workspace.Session.CaptureGuard();
        var generation = ++_importGeneration;
        _importOffer = null;
        _importGuard = null;
        try
        {
            await using var stream = args.File.OpenReadStream(DmnXmlReader.MaximumBytes, _lifetime.Token);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, _lifetime.Token);
            if (_disposed || !_showImport || generation != _importGeneration) return;
            var imported = DmnXmlReader.Read(buffer.ToArray().AsMemory());
            if (!workspace.Session.IsCurrent(guard))
            {
                SetStatus(Localizer["Dmn.OperationStale"], isError: true);
                return;
            }

            _importOffer = imported;
            _importGuard = guard;
            _importFileName = args.File.Name;
            _diagnostics = imported.Diagnostics;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is IOException or DmnXmlException or InvalidOperationException or JSException)
        {
            if (_showImport && generation == _importGeneration)
            {
                SetStatus(Localizer["Dmn.ImportFailed", exception.Message], isError: true);
            }
        }
    }

    private async Task AcceptImportAsync()
    {
        if (_workspace is not { } workspace || _importOffer is not { } imported || _importGuard is not { } guard) return;
        if (!workspace.ReplaceDraft(imported, guard))
        {
            SetStatus(Localizer["Dmn.OperationStale"], isError: true);
            return;
        }

        _downloadUrl = null;
        CancelImport();
        SetStatus(Localizer["Dmn.Imported"], isError: false);
        await _modelHeading.FocusAsync();
    }

    private void CancelImport()
    {
        _importGeneration++;
        _showImport = false;
        _importOffer = null;
        _importGuard = null;
        _importFileName = null;
    }

    private void ReceiveExport(DmnExportResult result)
    {
        _diagnostics = result.Diagnostics;
        if (result.Bytes is not { } bytes)
        {
            _downloadUrl = null;
            SetStatus(Localizer["Dmn.ExportFailed", DiagnosticText(result)], isError: true);
            return;
        }

        _downloadUrl = $"data:application/xml;base64,{Convert.ToBase64String(bytes)}";
        SetStatus(Localizer["Dmn.Exported"], isError: false);
    }

    private string DiagnosticText(DmnExportResult? result) =>
        result is null || result.Diagnostics.IsEmpty
            ? Localizer["Dmn.NoOutput"]
            : string.Join(" ", result.Diagnostics.Select(diagnostic => diagnostic.Message));

    private static string WithDetail(string message, string? detail) =>
        string.IsNullOrWhiteSpace(detail) ? message : $"{message} {detail}";

    private void SetStatus(string status, bool isError)
    {
        if (_disposed) return;
        _status = status;
        _hasError = isError;
    }
}
