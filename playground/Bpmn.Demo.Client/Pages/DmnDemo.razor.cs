using System.Diagnostics.CodeAnalysis;
using System.Text;
using Bpmn.Demo.Shared.Dmn;
using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace Bpmn.Demo.Client.Pages;

/// <summary>
/// Opens a sample or local DMN 1.6 file in the DMN editor, with the same host chrome as the BPMN editor page:
/// files, settings, a properties switch and a status line.
/// </summary>
public sealed partial class DmnDemo : ComponentBase, IDisposable
{
    private const string SamplePrefix = "samples/";
    private const string FilePrefix = "files/";

    private readonly CancellationTokenSource _lifetime = new();
    private readonly DemoDmnDocumentHost _host = new();
    private readonly string _filesButtonId = $"demo-dmn-files-{Guid.NewGuid():N}";
    private readonly string _settingsButtonId = $"demo-dmn-settings-{Guid.NewGuid():N}";
    private ElementReference _filesButton;
    private ElementReference _settingsButton;
    private InputFile? _openFileButton;
    private ElementReference _contrastSwitch;
    private ElementReference? _controlToFocus;
    private bool _focusPanel;
    private bool _filesOpened;
    private bool _settingsOpened;
    private bool _showProperties;
    private bool _highContrast;
    private bool _readOnly;
    private bool _busy;
    private bool _disposed;
    private long _loadGeneration;
    private DemoDmnWorkspace? _workspace;
    private IReadOnlyList<DmnInterchangeDiagnostic> _diagnostics = [];
    private string _selectedSample = "loan-approval.dmn";
    private string _status = string.Empty;
    private string _editStatus = string.Empty;
    private string? _exportedXml;
    private string? _downloadUrl;
    private string? _pendingReplacement;
    private Func<Task>? _pendingAction;

    [Inject]
    private HttpClient Http { get; init; } = default!;


    /// <summary>Demonstrates the stencil panel's label-free layout with <c>?stencilLabels=false</c>.</summary>
    [SupplyParameterFromQuery(Name = "stencilLabels")]
    public bool? StencilLabels { get; set; }

    /// <summary>The DMN files staged in the host application's wwwroot/samples folder.</summary>
    private static string[] SampleFiles { get; } =
    [
        "loan-approval.dmn",
        "discount.dmn",
        "ticket-routing.dmn",
        "eligibility.dmn",
    ];


    private string? Contrast => _highContrast ? "high" : null;

    private string DownloadName =>
        _workspace?.Session.SourceIdentity is { } identity ? Path.GetFileName(identity) : "decision.dmn";

    private RenderFragment? DemoStencilContent => _readOnly ? null : builder =>
    {
        builder.OpenComponent(0, typeof(DmnStencilPanel));
        builder.AddAttribute(1, nameof(DmnStencilPanel.ShowLabels), StencilLabels ?? true);
        builder.CloseComponent();
    };

    /// <summary>Where the workspace stands: a save result, unsaved edits, or the stored revision.</summary>
    [AllowNull]
    private string SaveStatus
    {
        get => field ?? (_workspace is not { } workspace
            ? string.Empty
            : workspace.IsDirty
                ? Localizer["Editor.Unsaved"].Value
                : workspace.Session.SourceRevision is { } revision
                    ? Localizer["Editor.Saved", revision.Length > 8 ? revision[..8] : revision].Value
                    : string.Empty);
        set;
    }

    /// <inheritdoc />
    protected override Task OnInitializedAsync()
    {
        _editStatus = Localizer["Editor.NothingSelected"];
        return LoadSampleAsync(_selectedSample);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusPanel)
        {
            _focusPanel = false;
            _controlToFocus = _filesOpened ? _openFileButton?.Element : _contrastSwitch;
        }

        if (_controlToFocus is { } control && !_disposed)
        {
            _controlToFocus = null;
            await control.FocusAsync();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _lifetime.Cancel();
        ReleaseWorkspace();
        _lifetime.Dispose();
    }

    private void ToggleFiles()
    {
        _settingsOpened = false;
        _filesOpened = !_filesOpened;
        _focusPanel = _filesOpened;
        _controlToFocus = _filesButton;
    }

    private void ToggleSettings()
    {
        _filesOpened = false;
        _settingsOpened = !_settingsOpened;
        _focusPanel = _settingsOpened;
        _controlToFocus = _settingsButton;
    }

    private void CloseFiles()
    {
        if (!_filesOpened) return;
        _filesOpened = false;
        _controlToFocus = _filesButton;
    }

    private void OnPopoverKeyDown(KeyboardEventArgs args, ElementReference trigger)
    {
        if (args.Key != "Escape") return;
        _controlToFocus = trigger;
        _filesOpened = false;
        _settingsOpened = false;
    }

    private void ClosePanels()
    {
        _controlToFocus = _settingsOpened ? _settingsButton : _filesButton;
        _filesOpened = false;
        _settingsOpened = false;
    }

    /// <summary>The toolbar's import button opens the page's own file chooser rather than a second one.</summary>
    private void OpenFilesFromToolbar()
    {
        _settingsOpened = false;
        _filesOpened = true;
        _focusPanel = true;
    }

    private void OnShowPropertiesChanged(bool enabled) => _showProperties = enabled;

    private void OnStencilLabelsChanged(bool enabled) => StencilLabels = enabled;

    private void OnContrastChanged(bool enabled) => _highContrast = enabled;

    private void OnReadOnlyChanged(bool enabled)
    {
        _readOnly = enabled;
        if (enabled) CancelReplacement();
    }

    private Task SelectSampleAsync(string sample)
    {
        // Clearing the picker happens when an opened file takes over; it is not a request to load anything.
        if (string.IsNullOrEmpty(sample)
            || sample == _selectedSample && _workspace?.Session.SourceIdentity == SamplePrefix + sample)
        {
            _selectedSample = sample;
            return Task.CompletedTask;
        }

        return ReplaceAsync(sample, () => LoadSampleAsync(sample));
    }

    private async Task OpenFileAsync(InputFileChangeEventArgs args)
    {
        if (_readOnly) return;
        var name = args.File.Name;
        try
        {
            await using var stream = args.File.OpenReadStream(DmnXmlReader.MaximumBytes, _lifetime.Token);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, _lifetime.Token);
            var bytes = buffer.ToArray();
            await ReplaceAsync(name, () => OpenFileContentAsync(name, bytes));
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (IOException failure)
        {
            _status = Localizer["CouldNotOpen", name, failure.Message];
            CloseFiles();
        }
    }

    /// <summary>Runs a replacement at once, or holds it for confirmation while the model has unsaved changes.</summary>
    private async Task ReplaceAsync(string name, Func<Task> replace)
    {
        CloseFiles();
        if (_workspace?.IsDirty == true)
        {
            _pendingReplacement = name;
            _pendingAction = replace;
            return;
        }

        CancelReplacement();
        await replace();
    }

    private async Task ConfirmReplacementAsync()
    {
        var action = _pendingAction;
        CancelReplacement();
        if (action is not null) await action();
    }

    private void CancelReplacement()
    {
        _pendingReplacement = null;
        _pendingAction = null;
    }

    private async Task LoadSampleAsync(string sample)
    {
        var generation = ++_loadGeneration;
        var identity = SamplePrefix + sample;
        _selectedSample = sample;
        _status = Localizer["Editor.Reading", sample];
        try
        {
            // Samples are copied into the page's host the first time they are chosen, so edits saved to one
            // survive switching to another sample and back.
            var stored = await DmnDocumentHosting.OpenAsync(_host, identity, _lifetime.Token);
            if (stored.Status == DmnDocumentReadStatus.NotFound)
            {
                var bytes = await Http.GetByteArrayAsync(identity, _lifetime.Token);
                if (generation != _loadGeneration) return;
                await DmnDocumentHosting.SaveAsync(_host, identity, bytes, null, _lifetime.Token);
                stored = await DmnDocumentHosting.OpenAsync(_host, identity, _lifetime.Token);
            }

            if (generation != _loadGeneration) return;
            if (stored.Status != DmnDocumentReadStatus.Found
                || stored.Content is not { } content
                || stored.Revision is not { } revision)
            {
                _status = Localizer["CouldNotFetch", sample, stored.Detail ?? stored.Status.ToString()];
                return;
            }

            Show(DmnXmlReader.Read(content), identity, revision);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (HttpRequestException failure)
        {
            if (generation == _loadGeneration) _status = Localizer["CouldNotFetch", sample, failure.Message];
        }
        catch (DmnXmlException failure)
        {
            if (generation == _loadGeneration) _status = Localizer["CouldNotRead", sample, failure.Message];
        }
    }

    private async Task OpenFileContentAsync(string name, byte[] bytes)
    {
        var generation = ++_loadGeneration;
        var identity = FilePrefix + name;
        try
        {
            var imported = DmnXmlReader.Read(bytes.AsMemory());
            var existing = await DmnDocumentHosting.OpenAsync(_host, identity, _lifetime.Token);
            var expectedRevision = existing.Status == DmnDocumentReadStatus.Found ? existing.Revision : null;
            var saved = await DmnDocumentHosting.SaveAsync(_host, identity, bytes, expectedRevision, _lifetime.Token);
            if (generation != _loadGeneration) return;
            if (saved.Status != DmnDocumentSaveStatus.Saved || saved.Revision is not { } revision)
            {
                _status = Localizer["CouldNotOpen", name, saved.Detail ?? saved.Status.ToString()];
                return;
            }

            // The picker does not list opened files, so it no longer describes what is on screen.
            _selectedSample = string.Empty;
            Show(imported, identity, revision);
            _status = Localizer["Editor.Opened", name];
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (DmnXmlException failure)
        {
            if (generation == _loadGeneration) _status = Localizer["CouldNotRead", name, failure.Message];
        }
    }

    private void Show(DmnImportResult imported, string identity, string revision)
    {
        ReleaseWorkspace();
        _workspace = new DemoDmnWorkspace(_host, imported.Document, identity, revision);
        _workspace.Session.SetReadOnly(_readOnly);
        _workspace.Session.Changed += OnSessionChanged;
        _diagnostics = imported.Diagnostics;
        _exportedXml = null;
        _downloadUrl = null;
        SaveStatus = null;
        _editStatus = Localizer["Editor.NothingSelected"];
        var elements = imported.Document.DrgElements;
        _status = Localizer[
            "DmnEditor.Summary",
            Path.GetFileName(identity),
            elements.OfType<DmnDecision>().Count(),
            elements.OfType<DmnInputData>().Count(),
            imported.Document.DiagramInterchange?.Diagrams.Length ?? 0];
    }

    private void ReleaseWorkspace()
    {
        if (_workspace is not { } workspace) return;
        workspace.Session.Changed -= OnSessionChanged;
        workspace.Dispose();
        _workspace = null;
    }

    private void OnSessionChanged(object? sender, DmnSessionChangedEventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _workspace?.Session)) return;
        _ = InvokeAsync(() =>
        {
            if (_disposed || _workspace is not { } workspace || !ReferenceEquals(sender, workspace.Session)) return;
            SaveStatus = null;
            _editStatus = DescribeSelection(workspace.Session);
            StateHasChanged();
        });
    }

    private string DescribeSelection(DmnEditorSession session)
    {
        if (session.DrilledDecision is { } drilled)
        {
            return Localizer["DmnEditor.EditingLogic", drilled.Name ?? drilled.Id ?? string.Empty];
        }

        if (session.Selection?.Element is not { } handle) return Localizer["Editor.NothingSelected"];
        var element = session.Document.DrgElements.FirstOrDefault(candidate => candidate.Handle == handle);
        return element is null
            ? Localizer["Editor.NothingSelected"]
            : Localizer["Editor.SelectedElement", element.Name ?? element.Id ?? string.Empty];
    }

    private void OnDocumentChanged(DmnDocument document)
    {
        _exportedXml = null;
        _downloadUrl = null;
        SaveStatus = null;
    }

    private void OnEditRejected(DmnEditResult result) =>
        _status = Localizer["Editor.EditRejected", result.ErrorCode ?? string.Empty, result.Message ?? string.Empty];

    private void ExportXml()
    {
        if (_workspace is not { } workspace) return;
        ReceiveExport(DmnXmlWriter.Write(workspace.Session.Document));
    }

    private void ReceiveExport(DmnExportResult result)
    {
        _diagnostics = result.Diagnostics;
        if (result.Bytes is not { } bytes)
        {
            _exportedXml = null;
            _downloadUrl = null;
            _status = Localizer["Dmn.ExportFailed", DiagnosticText(result)];
            return;
        }

        _exportedXml = Encoding.UTF8.GetString(bytes);
        _downloadUrl = $"data:application/xml;base64,{Convert.ToBase64String(bytes)}";
        _status = Localizer["Dmn.Exported"];
    }

    private async Task SaveAsync()
    {
        if (_workspace is not { } workspace || _busy) return;
        _busy = true;
        try
        {
            var outcome = await workspace.SaveAsync(_lifetime.Token);
            if (outcome.Export is { } export) _diagnostics = export.Diagnostics;
            SaveStatus = outcome.Status switch
            {
                DemoDmnSaveStatus.Saved => (string?)null,
                DemoDmnSaveStatus.SavedEarlierSnapshot => Localizer["Dmn.SavedEarlier"],
                DemoDmnSaveStatus.SavedDetached => Localizer["Dmn.SavedDetached"],
                DemoDmnSaveStatus.Conflict => Localizer["Editor.SaveConflict"],
                DemoDmnSaveStatus.NotFound => Localizer["Dmn.SourceNotFound"],
                DemoDmnSaveStatus.Forbidden => Localizer["Dmn.SourceForbidden"],
                DemoDmnSaveStatus.Unavailable => Localizer["Dmn.SourceUnavailable"],
                DemoDmnSaveStatus.ReadOnly => Localizer["Dmn.OperationReadOnly"],
                DemoDmnSaveStatus.Stale => Localizer["Dmn.OperationStale"],
                DemoDmnSaveStatus.Busy => Localizer["Dmn.OperationBusy"],
                _ => Localizer["Dmn.ExportFailed", DiagnosticText(outcome.Export)],
            };
            CloseFiles();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (Exception failure) when (failure is IOException or InvalidOperationException)
        {
            SaveStatus = Localizer["Dmn.SaveFailed", failure.Message];
        }
        finally
        {
            _busy = false;
        }
    }

    private string DiagnosticText(DmnExportResult? result) =>
        result is null || result.Diagnostics.IsEmpty
            ? Localizer["Dmn.NoOutput"].Value
            : string.Join(" ", result.Diagnostics.Select(diagnostic => diagnostic.Message));
}
