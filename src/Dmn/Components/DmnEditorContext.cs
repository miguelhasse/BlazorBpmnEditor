using System.Xml.Schema;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Validation;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The editor commands and read models shared by every part inside one <see cref="DmnEditorScope"/>:
/// host callbacks, validation, export, history, diagram events, keyboard deletion and drill-down navigation.
/// </summary>
/// <remarks>
/// Parts receive the context as a cascade and never need host wiring of their own. Every edit is guarded
/// by the session state the parts rendered, so a delayed gesture against a changed document is rejected
/// rather than applied to the wrong element.
/// </remarks>
public sealed class DmnEditorContext : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Func<string, object[], string> _text;
    private DmnDiagramProjection? _projection;
    private DmnDocument? _projectedDocument;
    private DmnEditorSelection? _projectedSelection;
    private DmnSessionGuard? _renderGuard;
    private DmnValidationReport? _observedReport;
    private DmnValidationReport? _hostReport;
    private DmnValidationReport? _internalReport;
    private DmnEditorSession? _reportSession;
    private DmnEditorSession? _internalReportSession;
    private long _reportRevision;
    private long _internalReportRevision;
    private DmnEditorSession? _pendingReportSession;
    private long _pendingReportRevision;
    private PendingDeletion? _pendingDeletion;
    private bool? _previousReadOnly;
    private long _accessVersion;
    private bool _readOnly;
    private bool _canvasFocusRequested;
    private bool _deletionFocusRequested;
    private bool _disposed;
    private IReadOnlyList<DmnInterchangeDiagnostic> _operationDiagnostics = [];

    internal DmnEditorContext(DmnEditorSession session, Func<string, object[], string> text)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(text);
        Session = session;
        _text = text;
    }

    /// <summary>Raised when context state that is not part of the session changes, such as an error or a pending deletion.</summary>
    public event EventHandler? Changed;

    /// <summary>The host-owned session the scope edits.</summary>
    public DmnEditorSession Session { get; private set; }

    /// <summary>Whether edits are disabled by the scope, the session, or the end of the session.</summary>
    public bool IsReadOnly => _readOnly || Session.IsReadOnly || Session.State.IsDisposed;

    /// <summary>Whether the session has ended; parts show a notice instead of content.</summary>
    public bool IsSessionDisposed => Session.State.IsDisposed;

    /// <summary>The DRD projection of the current document and selected diagram; null once the session has ended.</summary>
    public DmnDiagramProjection? Projection => _projection;

    /// <summary>The decision whose logic replaces the DRD, or null while the DRD is shown.</summary>
    public DmnDecision? DrilledDecision => IsSessionDisposed ? null : Session.DrilledDecision;

    /// <summary>The selected semantic element, or null when the document itself is selected.</summary>
    public DmnElement? SelectedElement => Session.Selection?.Element is { } handle ? Find(handle) : null;

    /// <summary>The host-supplied report, or the editor's own structural report when the host supplies none.</summary>
    public DmnValidationReport? ValidationReport => _hostReport ?? _internalReport;

    /// <summary>Whether the current report describes an earlier revision.</summary>
    public bool IsValidationStale => _hostReport is not null
        ? !ReferenceEquals(_reportSession, Session) || _reportRevision != Session.Revision
        : _internalReport is not null
            && (!ReferenceEquals(_internalReportSession, Session) || _internalReportRevision != Session.Revision);

    /// <summary>Whether the editor's own validation is running.</summary>
    public bool IsValidating { get; private set; }

    /// <summary>The latest refused operation, formatted as <c>CODE: message</c>.</summary>
    public string? OperationError { get; private set; }

    /// <summary>Opening/reset findings and diagnostics reported by the latest operation.</summary>
    public IReadOnlyList<DmnInterchangeDiagnostic> OperationDiagnostics
    {
        get => Session.LoadDiagnostics.IsEmpty ? _operationDiagnostics
            : Session.LoadDiagnostics.Concat(_operationDiagnostics).Distinct().ToArray();
        private set => _operationDiagnostics = value;
    }

    /// <summary>Whether the host can import a document.</summary>
    public bool CanImport => !IsReadOnly && XmlImportRequested.HasDelegate;

    /// <summary>Whether the host receives exports.</summary>
    public bool CanExport => !IsSessionDisposed && XmlExported.HasDelegate;

    /// <summary>The selection a keyboard deletion awaits confirmation for.</summary>
    public DmnEditorSelection? PendingDeletionSelection => _pendingDeletion?.Selection;

    /// <summary>Whether the pending keyboard deletion no longer matches the session.</summary>
    public bool IsPendingDeletionStale => _pendingDeletion is { } pending && IsStale(pending);

    internal EventCallback XmlImportRequested { get; set; }

    internal EventCallback<DmnExportResult> XmlExported { get; set; }

    internal EventCallback<DmnEditorSelection> NavigationRequested { get; set; }

    internal EventCallback ValidationRequested { get; set; }

    internal EventCallback<DmnEditResult> EditRejected { get; set; }

    internal EventCallback<DmnDocument> DocumentChanged { get; set; }

    internal IDmnImportResolver? ImportResolver { get; set; }

    internal IDmnExpressionValidator? ExpressionValidator { get; set; }

    internal XmlSchemaSet? Schemas { get; set; }

    /// <summary>Whether the editor's own report follows every document change, as the BPMN editor does.</summary>
    /// <remarks>Ignored while the host supplies a report or owns validation through a callback.</remarks>
    internal bool ValidateOnChange { get; set; } = true;

    /// <summary>Asks the host to open XML; the host resets or replaces the session.</summary>
    /// <returns>A task that completes once the host has handled the request.</returns>
    public Task ImportAsync() => CanImport
        ? InvokeHostAsync(() => XmlImportRequested.InvokeAsync(), "DMN_IMPORT_CALLBACK_FAILED")
        : Task.CompletedTask;

    /// <summary>Writes loss-aware XML and hands the result, including a refused export, to the host.</summary>
    /// <returns>A task that completes once the host has received the result.</returns>
    public async Task ExportAsync()
    {
        if (!XmlExported.HasDelegate) return;
        var session = Session;
        if (Capture(session) is not { } guard)
        {
            await ReportAsync(DmnEditResult.Reject("DMN_SESSION_DISPOSED", Text("Editor.SessionDisposed")));
            return;
        }

        var result = DmnXmlWriter.Write(session.Document);
        if (!ReferenceEquals(session, Session) || !session.IsCurrent(guard))
        {
            await ReportAsync(DmnEditResult.Reject("DMN_STALE_STATE", Text("Editor.StaleOperation")));
            return;
        }

        OperationDiagnostics = result.Diagnostics;
        OperationError = result.Success ? null : Text("Editor.ExportFailed");
        NotifyChanged();
        await InvokeHostAsync(() => XmlExported.InvokeAsync(result), "DMN_EXPORT_CALLBACK_FAILED");
    }

    /// <summary>Asks the host to validate, or runs structural validation when the host does not.</summary>
    /// <returns>A task that completes once a report is available.</returns>
    public async Task ValidateAsync()
    {
        if (ValidationRequested.HasDelegate)
        {
            await InvokeHostAsync(() => ValidationRequested.InvokeAsync(), "DMN_VALIDATION_CALLBACK_FAILED");
            return;
        }

        var session = Session;
        if (Capture(session) is not { } guard)
        {
            await ReportAsync(DmnEditResult.Reject("DMN_SESSION_DISPOSED", Text("Editor.SessionDisposed")));
            return;
        }

        IsValidating = true;
        NotifyChanged();
        try
        {
            var report = await DmnStructuralValidation.ValidateAsync(
                session.Document, ImportResolver, ExpressionValidator, Schemas, _lifetime.Token);
            if (_disposed) return;
            if (!ReferenceEquals(session, Session) || !session.IsCurrent(guard))
            {
                await ReportAsync(DmnEditResult.Reject("DMN_STALE_STATE", Text("Editor.StaleOperation")));
                return;
            }

            _internalReport = report;
            _internalReportSession = session;
            _internalReportRevision = guard.Revision;
            OperationError = null;
            OperationDiagnostics = [];
        }
        catch (Exception exception) when (!_disposed)
        {
            await ReportAsync(DmnEditResult.Reject("DMN_VALIDATION_FAILED", exception.Message));
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsValidating = false;
            NotifyChanged();
        }
    }

    /// <summary>Runs the editor's own validation when the current document has no report yet.</summary>
    /// <returns>A task that completes once the report is current or the run became obsolete.</returns>
    /// <remarks>
    /// Unlike <see cref="ValidateAsync"/>, an obsolete run is dropped silently: a newer change
    /// starts its own run, so there is nothing to report to the user.
    /// </remarks>
    internal async Task ValidateIfOutdatedAsync()
    {
        if (!ValidateOnChange || _disposed || _hostReport is not null || ValidationRequested.HasDelegate) return;
        var session = Session;
        if (Capture(session) is not { } guard) return;
        if (ReferenceEquals(_internalReportSession, session) && _internalReportRevision == guard.Revision
            && _internalReport is not null) return;
        if (ReferenceEquals(_pendingReportSession, session) && _pendingReportRevision == guard.Revision) return;

        _pendingReportSession = session;
        _pendingReportRevision = guard.Revision;
        try
        {
            var report = await DmnStructuralValidation.ValidateAsync(
                session.Document, ImportResolver, ExpressionValidator, Schemas, _lifetime.Token);
            if (_disposed || _hostReport is not null || !ReferenceEquals(session, Session)
                || session.State.IsDisposed || session.Revision != guard.Revision) return;
            _internalReport = report;
            _internalReportSession = session;
            _internalReportRevision = guard.Revision;
            NotifyChanged();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception) when (!_disposed)
        {
            await ReportAsync(DmnEditResult.Reject("DMN_VALIDATION_FAILED", exception.Message));
        }
        finally
        {
            if (ReferenceEquals(_pendingReportSession, session) && _pendingReportRevision == guard.Revision)
            {
                _pendingReportSession = null;
            }
        }
    }

    /// <summary>Restores the previous document snapshot.</summary>
    /// <returns>A task that completes once the outcome has been reported.</returns>
    public Task UndoAsync() => IsReadOnly
        ? ReportAsync(DmnEditResult.Reject("DMN_READ_ONLY", Text("Editor.ReadOnly")))
        : ReportAsync(Session.Undo(_renderGuard));

    /// <summary>Restores the next document snapshot.</summary>
    /// <returns>A task that completes once the outcome has been reported.</returns>
    public Task RedoAsync() => IsReadOnly
        ? ReportAsync(DmnEditResult.Reject("DMN_READ_ONLY", Text("Editor.ReadOnly")))
        : ReportAsync(Session.Redo(_renderGuard));

    /// <summary>Handles an undo or redo keyboard shortcut, ignoring it when unavailable.</summary>
    /// <param name="action">The requested history action.</param>
    /// <returns>A task that completes once the shortcut has been handled.</returns>
    public Task HistoryAsync(DmnHistoryAction action) => action switch
    {
        DmnHistoryAction.Undo when !IsReadOnly && Session.CanUndo => UndoAsync(),
        DmnHistoryAction.Redo when !IsReadOnly && Session.CanRedo => RedoAsync(),
        _ => Task.CompletedTask,
    };

    /// <summary>Selects a semantic element in the shown diagram, also in read-only mode.</summary>
    /// <param name="element">The element to select.</param>
    /// <returns>A task that completes once the selection has been applied or refused.</returns>
    public Task SelectAsync(DmnElementHandle element) =>
        TrySelect(new DmnEditorSelection(element, _projection?.DiagramHandle))
            ? Task.CompletedTask
            : ReportStaleAsync();

    /// <summary>Selects a semantic element and asks the host to navigate to it.</summary>
    /// <param name="element">The element to open.</param>
    /// <returns>A task that completes once the host has handled the navigation.</returns>
    public async Task OpenAsync(DmnElementHandle element)
    {
        var selection = new DmnEditorSelection(element, _projection?.DiagramHandle);
        if (!TrySelect(selection))
        {
            await ReportStaleAsync();
            return;
        }

        await NavigateAsync(selection);
    }

    /// <summary>Clears the element selection so the document's own properties are shown.</summary>
    /// <returns>A task that completes once the selection has been applied or refused.</returns>
    public Task SelectDocumentAsync() =>
        TrySelect(new DmnEditorSelection(Diagram: _projection?.DiagramHandle)) ? Task.CompletedTask : ReportStaleAsync();

    /// <summary>Shows another diagram of the document, or the first one when null.</summary>
    /// <param name="diagram">The diagram to show.</param>
    /// <returns>A task that completes once the selection has been applied or refused.</returns>
    public Task SelectDiagramAsync(DmnElementHandle? diagram) =>
        TrySelect(diagram is { } handle ? new DmnEditorSelection(Diagram: handle) : null) ? Task.CompletedTask : ReportStaleAsync();

    /// <summary>Applies a selection requested by the canvas or its accessible fallback.</summary>
    /// <param name="request">The canvas request.</param>
    /// <returns>A task that completes once the selection has been applied or refused.</returns>
    public async Task SelectFromDiagramAsync(DmnDiagramSelectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Element is null)
        {
            TrySelect(null);
            return;
        }

        if (SelectionFor(request.Element) is not { } selection)
        {
            await ReportStaleAsync();
            return;
        }

        if (request.Mode == DmnDiagramSelectionMode.Toggle && selection == Session.Selection)
        {
            TrySelect(null);
            return;
        }

        if (!TrySelect(selection)) await ReportStaleAsync();
    }

    /// <summary>Handles an inspect, rename or delete gesture from the canvas or its accessible fallback.</summary>
    /// <param name="request">The canvas request.</param>
    /// <returns>A task that completes once the gesture has been handled.</returns>
    public async Task GestureAsync(DmnDiagramGestureRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_renderGuard is null || !Session.IsCurrent(_renderGuard)
            || SelectionFor(request.Element) is not { } selection || !TrySelect(selection))
        {
            await ReportStaleAsync();
            return;
        }

        if (request.Kind == DmnDiagramGestureKind.Inspect)
        {
            await NavigateAsync(selection);
        }
        else if (request.Kind == DmnDiagramGestureKind.Delete && selection.Element is not null)
        {
            if (IsReadOnly)
            {
                await ReportAsync(DmnEditResult.Reject("DMN_READ_ONLY", Text("Editor.ReadOnly")));
                return;
            }

            if (Capture(Session) is not { } guard)
            {
                await ReportAsync(DmnEditResult.Reject("DMN_SESSION_DISPOSED", Text("Editor.SessionDisposed")));
                return;
            }

            _pendingDeletion = new PendingDeletion(Session, guard, selection, _accessVersion);
            _deletionFocusRequested = true;
            NotifyChanged();
        }
    }

    /// <summary>Deletes the element a keyboard deletion awaits confirmation for.</summary>
    /// <returns>A task that completes once the outcome has been reported.</returns>
    public async Task ConfirmDeletionAsync()
    {
        if (_pendingDeletion is not { Selection.Element: { } element } pending)
        {
            await ReportAsync(DmnEditResult.Reject("DMN_CONFIRMATION_REQUIRED", Text("Editor.ConfirmationRequired")));
            return;
        }

        var result = IsStale(pending)
            ? DmnEditResult.Reject("DMN_STALE_STATE", Text("Editor.StaleOperation"))
            : Session.Execute(new DmnDiagramDeleteElementCommand(element), pending.Guard);
        if (result.IsSuccess)
        {
            _pendingDeletion = null;
            _canvasFocusRequested = result.IsChanged;
        }

        await ReportAsync(result);
    }

    /// <summary>Abandons a pending keyboard deletion and returns focus to the canvas.</summary>
    public void CancelDeletion()
    {
        _pendingDeletion = null;
        _deletionFocusRequested = false;
        _canvasFocusRequested = true;
        NotifyChanged();
    }

    /// <summary>Commits a guarded edit and reports a refusal.</summary>
    /// <param name="command">The edit.</param>
    /// <param name="guard">The session state the edit was drafted against; the rendered state when null.</param>
    /// <returns>The edit outcome.</returns>
    public async Task<DmnEditResult> ExecuteAsync(IDmnEditCommand command, DmnSessionGuard? guard = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var result = IsReadOnly
            ? DmnEditResult.Reject("DMN_READ_ONLY", Text("Editor.ReadOnly"))
            : Session.Execute(command, guard ?? _renderGuard);
        await ReportAsync(result);
        return result;
    }

    /// <summary>Applies a property field value against the state its draft began from.</summary>
    /// <param name="field">The field.</param>
    /// <param name="value">The new value; null or empty removes an optional value.</param>
    /// <param name="guard">The session state the draft began from.</param>
    /// <param name="isStale">Whether the field saw the editor change while the draft was open.</param>
    /// <returns>The edit outcome.</returns>
    public async Task<DmnEditResult> ApplyFieldAsync(DmnPropertyField field, string? value, DmnSessionGuard? guard, bool isStale = false)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.Command is not { } command)
        {
            var refused = DmnEditResult.Reject("DMN_READ_ONLY", Text("Editor.ReadOnly"));
            await ReportAsync(refused);
            return refused;
        }

        if (isStale)
        {
            var stale = DmnEditResult.Reject("DMN_STALE_STATE", Text("Editor.StaleOperation"));
            await ReportAsync(stale);
            return stale;
        }

        return await ExecuteAsync(command(field.CanClear && string.IsNullOrEmpty(value) ? null : value), guard);
    }

    /// <summary>Creates or replaces a decision's logic.</summary>
    /// <param name="decision">The decision.</param>
    /// <param name="kind">The logic to create.</param>
    /// <param name="replace">Whether existing replaceable logic may be discarded.</param>
    /// <returns>A task that completes once the outcome has been reported.</returns>
    public Task SetLogicAsync(DmnElementHandle decision, DmnDecisionLogicKind kind, bool replace) =>
        ExecuteAsync(new DmnSetDecisionLogicCommand(decision, kind, replace));

    /// <summary>Replaces the DRD with a decision's logic, also in read-only mode.</summary>
    /// <param name="decision">The decision.</param>
    /// <returns>A task that completes once the navigation has been applied or refused.</returns>
    public Task OpenLogicAsync(DmnElementHandle decision)
    {
        try
        {
            return Session.OpenLogic(decision) ? Task.CompletedTask : ReportStaleAsync();
        }
        catch (ObjectDisposedException) when (IsSessionDisposed)
        {
            return Task.CompletedTask;
        }
    }

    /// <summary>Returns from decision logic to the DRD and restores focus to the canvas.</summary>
    public void CloseLogic()
    {
        if (Session.DrilledElement is null) return;
        _canvasFocusRequested = true;
        Session.CloseLogic();
    }

    /// <summary>Records an operation outcome and forwards a refusal to the host.</summary>
    /// <param name="result">The outcome.</param>
    /// <returns>A task that completes once the host has received a refusal.</returns>
    public async Task ReportAsync(DmnEditResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        OperationError = result.IsSuccess ? null : $"{result.ErrorCode}: {result.Message}";
        OperationDiagnostics = result.Diagnostics;
        NotifyChanged();
        if (!result.IsSuccess && EditRejected.HasDelegate)
        {
            try
            {
                await EditRejected.InvokeAsync(result);
            }
            catch (Exception exception)
            {
                OperationError = $"{result.ErrorCode}: {result.Message} ({exception.Message})";
                NotifyChanged();
            }
        }
    }

    /// <summary>Resolves a diagnostic's element handle to a unique, selectable element.</summary>
    /// <param name="handle">The handle text recorded by the diagnostic.</param>
    /// <returns>The element handle, or null when absent or ambiguous.</returns>
    public DmnElementHandle? DiagnosticTarget(string? handle)
    {
        if (handle is null || IsSessionDisposed) return null;
        var matches = Elements(Session.Document).Where(element => element.Handle.ToString() == handle).Take(2).ToArray();
        return matches.Length == 1 ? matches[0].Handle : null;
    }

    /// <summary>Stops pending validation; the host-owned session is not disposed.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    internal static IEnumerable<DmnElement> Elements(DmnDocument document) =>
        document.DrgElements.Cast<DmnElement>()
            .Concat(document.DrgElements.SelectMany(element => element.Requirements))
            .Concat(document.Artifacts);

    internal void Configure(DmnEditorSession session, bool readOnly, DmnValidationReport? report)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!ReferenceEquals(Session, session))
        {
            Session = session;
            OperationError = null;
            OperationDiagnostics = [];
            _pendingDeletion = null;
        }

        _readOnly = readOnly;
        if (_previousReadOnly is { } previous && previous != IsReadOnly) _accessVersion++;
        _previousReadOnly = IsReadOnly;
        if (!ReferenceEquals(_observedReport, report) || !ReferenceEquals(_reportSession, session))
        {
            _observedReport = report;
            _hostReport = report;
            _internalReport = null;
            _reportSession = session;
            _reportRevision = session.Revision;
        }

        Refresh();
    }

    internal void Refresh()
    {
        if (IsSessionDisposed)
        {
            _projection = null;
            _projectedDocument = null;
            _projectedSelection = null;
            _renderGuard = null;
            return;
        }

        try
        {
            _renderGuard = Session.CaptureGuard();
            var state = Session.State;
            if (!ReferenceEquals(_projectedDocument, state.Document) || _projectedSelection != state.Selection)
            {
                _projection = DmnDiagramProjector.Project(state.Document, state.Selection?.Diagram, state.Selection);
                _projectedDocument = state.Document;
                _projectedSelection = state.Selection;
            }
        }
        catch (ObjectDisposedException) when (IsSessionDisposed)
        {
            _projection = null;
            _projectedDocument = null;
            _projectedSelection = null;
            _renderGuard = null;
        }

        if (_previousReadOnly is { } previous && previous != IsReadOnly)
        {
            _accessVersion++;
            _previousReadOnly = IsReadOnly;
        }
    }

    internal Task SessionChangedAsync(DmnSessionChangedEventArgs args)
    {
        if (args.Kind == DmnSessionChangeKind.Reset)
        {
            OperationError = null;
            OperationDiagnostics = [];
        }

        Refresh();
        return args.Kind is DmnSessionChangeKind.Edit or DmnSessionChangeKind.Undo
            or DmnSessionChangeKind.Redo or DmnSessionChangeKind.Reset
            ? InvokeHostAsync(() => DocumentChanged.InvokeAsync(args.Document), "DMN_DOCUMENT_CALLBACK_FAILED")
            : Task.CompletedTask;
    }

    internal bool TakeCanvasFocusRequest()
    {
        var requested = _canvasFocusRequested;
        _canvasFocusRequested = false;
        return requested;
    }

    internal bool TakeDeletionFocusRequest()
    {
        var requested = _deletionFocusRequested;
        _deletionFocusRequested = false;
        return requested;
    }

    private DmnElement? Find(DmnElementHandle handle) =>
        IsSessionDisposed ? null : Elements(Session.Document).FirstOrDefault(element => element.Handle == handle);

    private DmnEditorSelection? SelectionFor(DmnDiagramElementReference element) =>
        _projection is not null && _projection.Targets.TryGetValue(element.Key, out var target)
            ? new DmnEditorSelection(target.SemanticHandle, _projection.DiagramHandle, target.DiagramElementHandle)
            : null;

    private bool IsStale(PendingDeletion pending) =>
        pending.AccessVersion != _accessVersion || !ReferenceEquals(pending.Session, Session)
        || !Session.IsCurrent(pending.Guard) || IsReadOnly;

    private bool TrySelect(DmnEditorSelection? selection)
    {
        try
        {
            return Session.Select(selection);
        }
        catch (ObjectDisposedException) when (IsSessionDisposed)
        {
            return false;
        }
    }

    private static DmnSessionGuard? Capture(DmnEditorSession session)
    {
        try
        {
            return session.CaptureGuard();
        }
        catch (ObjectDisposedException) when (session.State.IsDisposed)
        {
            return null;
        }
    }

    private Task NavigateAsync(DmnEditorSelection selection) => NavigationRequested.HasDelegate
        ? InvokeHostAsync(() => NavigationRequested.InvokeAsync(selection), "DMN_NAVIGATION_CALLBACK_FAILED")
        : Task.CompletedTask;

    private Task ReportStaleAsync() =>
        ReportAsync(DmnEditResult.Reject("DMN_STALE_STATE", Text("Editor.StaleOperation")));

    private async Task InvokeHostAsync(Func<Task> callback, string code)
    {
        try
        {
            await callback();
        }
        catch (Exception exception)
        {
            await ReportAsync(DmnEditResult.Reject(code, exception.Message));
        }
    }

    private string Text(string key) => _text(key, []);

    private void NotifyChanged()
    {
        if (!_disposed) Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed record PendingDeletion(
        DmnEditorSession Session,
        DmnSessionGuard Guard,
        DmnEditorSelection Selection,
        long AccessVersion);
}
