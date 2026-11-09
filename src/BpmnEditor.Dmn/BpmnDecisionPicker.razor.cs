using Hasseware.AspNetCore.Components.Bpmn.Dmn.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Standard HTML editor for the bridge's keyed decision-reference property.</summary>
public sealed partial class BpmnDecisionPicker : IDisposable
{
    private readonly string _referenceId = "bpmn-decision-reference-" + Guid.NewGuid().ToString("N");
    private readonly string _searchId = "bpmn-decision-search-" + Guid.NewGuid().ToString("N");
    private readonly string _fieldsId = "bpmn-decision-fields-" + Guid.NewGuid().ToString("N");
    private readonly string _statusId = "bpmn-decision-status-" + Guid.NewGuid().ToString("N");
    private readonly HashSet<string> _invalidFields = new(StringComparer.Ordinal);
    private BpmnEditorSession? _attachedSession;
    private BpmnDecisionUiOperationGuard? _operations;
    private (string? ElementId, string? ProfileId, string? Value, int Revision, bool ReadOnly)? _source;
    private IReadOnlyList<BpmnDecisionReference> _results = [];
    private BpmnDecisionReference? _selected;
    private BpmnDecisionBinding? _draft;
    private string _searchText = "";
    private string? _statusKey;
    private string? _statusDetail;
    private bool _statusIsError;
    private bool _choosing;
    private bool _manual;
    private bool _searching;
    private bool _saving;
    private bool _committing;
    private bool _draftValid = true;
    private bool _disposed;
    private long _draftRevision;

    [CascadingParameter]
    private BpmnEditorSession? EditorSession { get; set; }

    [CascadingParameter]
    private BpmnDecisionIntegrationContext? IntegrationContext { get; set; }

    private bool IsEnabled => Services.GetService<BpmnStandardDecisionUiRegistration>() is not null;

    private string? ProfileId => Entry.Binding is { Type: BpmnDecisionPropertyGroupBuilder.PickerBindingType } binding
        && binding.Parameters.TryGetValue("profileId", out var value) ? value : null;

    private IBpmnDecisionBindingAdapter? Adapter => BpmnDecisionUiAccess.FindAdapter(EditorSession, ProfileId);

    private bool CanEdit => IsEnabled && !ReadOnly && EditorSession is { State.IsReadOnly: false }
        && Context.ElementId is { Length: > 0 } && Adapter is not null;

    private string StatusText => _statusKey is null ? "" : string.IsNullOrWhiteSpace(_statusDetail)
        ? Text(_statusKey)
        : $"{Text(_statusKey)} {_statusDetail}";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (IsEnabled && EditorSession is null)
        {
            throw new InvalidOperationException(
                $"{nameof(BpmnDecisionPicker)} must be rendered inside a {nameof(BpmnEditorScope)}.");
        }

        if (!ReferenceEquals(_attachedSession, EditorSession))
        {
            _operations?.Dispose();
            _attachedSession = EditorSession;
            _operations = EditorSession is null ? null : new(EditorSession, IntegrationContext);
            if (_operations is not null)
            {
                _operations.Invalidated += HandleInvalidated;
            }

            ResetPicker();
        }
        else
        {
            _operations?.UpdateContext(IntegrationContext);
        }

        var source = (Context.ElementId, ProfileId, Entry.Value, Context.Revision, ReadOnly);
        if (_source is { } previous && previous != source)
        {
            _operations?.Invalidate();
            ResetPicker();
        }

        _source = source;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        _operations?.Dispose();
        _operations = null;
    }

    private new string Text(string key) => Localizer<BpmnDecisionEditorStrings>()[key];

    private string ProfileLabel(string profileId) => Localizer<BpmnDecisionEditorStrings>()["Decision.Profile", profileId];

    private string DecisionLabel(BpmnDecisionReference decision)
    {
        var localizer = Localizer<BpmnDecisionEditorStrings>();
        return decision.AuthoringRevision is { } revision
            ? localizer["Decision.ResultItemWithRevision",
                decision.DisplayName ?? decision.DecisionId, decision.DecisionId, decision.ModelNamespace, decision.DocumentId, revision]
            : localizer["Decision.ResultItem",
                decision.DisplayName ?? decision.DecisionId, decision.DecisionId, decision.ModelNamespace, decision.DocumentId];
    }

    private async Task StartChoosingAsync()
    {
        if (!CanEdit || _committing)
        {
            return;
        }

        _choosing = true;
        await SearchAsync().ConfigureAwait(true);
    }

    private void StartEditingBinding()
    {
        if (_committing)
        {
            return;
        }

        if (!CanEdit || Context.ElementId is null || _operations is not { } operations
            || operations.Capture(Context.ElementId) is not { } request || Adapter is not { } adapter
            || BpmnDecisionUiAccess.FindTask(request) is not { } task)
        {
            SetStatus("Decision.Stale", isError: true);
            return;
        }

        try
        {
            var draft = adapter.Read(task);
            if (!string.Equals(draft.ProfileId, ProfileId, StringComparison.Ordinal))
            {
                SetStatus("Decision.InvalidDraft", isError: true);
                return;
            }

            _choosing = true;
            _manual = true;
            _results = [];
            _selected = null;
            _draft = draft;
            _draftValid = true;
            _draftRevision++;
            ClearStatus();
        }
        catch (Exception exception)
        {
            LogException(exception);
            SetStatus("Decision.Error", isError: true);
        }
    }

    private void CancelChoosing()
    {
        if (_committing)
        {
            return;
        }

        _operations?.Cancel();
        ResetPicker();
    }

    private void SearchTextChanged(ChangeEventArgs args)
    {
        if (_saving || _committing)
        {
            return;
        }

        _operations?.Cancel();
        _searchText = args.Value as string ?? "";
        _results = [];
        _selected = null;
        _searching = false;
        _saving = false;
        ClearStatus();
    }

    private async Task SearchAsync()
    {
        if (!CanEdit || _searching || _saving || _committing || Context.ElementId is null || _operations is not { } operations)
        {
            return;
        }

        var operation = operations.Begin(Context.ElementId);
        if (operation is null)
        {
            SetStatus("Decision.Stale", isError: true);
            return;
        }

        _results = [];
        _selected = null;
        _saving = false;
        _searching = true;
        SetStatus("Decision.Loading");
        try
        {
            var catalog = IntegrationContext?.Catalog ?? Services.GetService<IBpmnDecisionCatalog>();
            var resolver = IntegrationContext?.Resolver ?? Services.GetService<IBpmnDecisionResolver>();
            if (catalog is null || resolver is null)
            {
                SetStatus("Decision.Unavailable", isError: true);
                return;
            }

            var access = new BpmnDecisionCatalogAccess(catalog, resolver);
            var response = await access.SearchAsync(operation.Request,
                new BpmnDecisionCatalogQuery(_searchText), operation.Token).ConfigureAwait(true);
            if (!operations.IsCurrent(operation) || response.Result is not { } result)
            {
                return;
            }

            if (result.Status == BpmnDecisionLookupStatus.Found)
            {
                _results = result.Decisions;
                ClearStatus();
            }
            else
            {
                SetLookupStatus(result.Status, result.Detail);
            }
        }
        catch (OperationCanceledException) when (operation.Token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            ReportException(exception, operations, operation);
        }
        finally
        {
            if (operations.IsCurrent(operation))
            {
                _searching = false;
            }

            operations.Finish(operation);
        }
    }

    private void SelectDecision(BpmnDecisionReference decision)
    {
        if (_saving || _committing)
        {
            return;
        }

        if (!CanEdit || !_results.Contains(decision) || _operations?.Request is not { IsCurrent: true } request
            || request.ElementId != Context.ElementId || Adapter is not { } adapter
            || BpmnDecisionUiAccess.FindTask(request) is not { } task)
        {
            SetStatus("Decision.Stale", isError: true);
            return;
        }

        try
        {
            var draft = _draft ?? adapter.Read(task);
            if (!string.Equals(draft.ProfileId, ProfileId, StringComparison.Ordinal))
            {
                SetStatus("Decision.InvalidDraft", isError: true);
                return;
            }

            _selected = decision;
            _draft = draft;
            _draftValid = true;
            _draftRevision++;
            ClearStatus();
        }
        catch (Exception exception)
        {
            LogException(exception);
            SetStatus("Decision.Error", isError: true);
        }
    }

    private async Task ApplyAsync()
    {
        if (!CanEdit || _saving || _committing || !_draftValid || (!_manual && _selected is null) || _draft is not { } draft
            || ProfileId is not { Length: > 0 } profileId || Context.ElementId is null
            || Adapter is not { } adapter || _operations is not { } operations
            || operations.Request is not { IsCurrent: true } previous || previous.ElementId != Context.ElementId)
        {
            return;
        }

        var operation = operations.Begin(Context.ElementId);
        if (operation is null)
        {
            SetStatus("Decision.Stale", isError: true);
            return;
        }

        _saving = true;
        SetStatus("Decision.Resolving");
        try
        {
            if (!string.Equals(draft.ProfileId, profileId, StringComparison.Ordinal))
            {
                SetStatus("Decision.InvalidDraft", isError: true);
                return;
            }

            var selected = _selected;
            var binding = _manual ? draft : adapter.WithDecision(draft, selected!);
            if (!string.Equals(binding.ProfileId, profileId, StringComparison.Ordinal)
                || (!_manual && binding.IsDynamicReference))
            {
                SetStatus("Decision.InvalidDraft", isError: true);
                return;
            }

            var service = new BpmnDecisionBindingService(new BpmnDecisionBindingRegistry().Register(adapter));
            var plan = service.Prepare(operation.Request.Document, operation.Request.ElementId, binding);
            if (plan.Status == BpmnDecisionBindingPlanStatus.Invalid)
            {
                SetDiagnostics("Decision.InvalidDraft", plan.Diagnostics, isError: true);
                return;
            }

            if (!binding.IsDynamicReference)
            {
                var catalog = IntegrationContext?.Catalog ?? Services.GetService<IBpmnDecisionCatalog>();
                var resolver = IntegrationContext?.Resolver ?? Services.GetService<IBpmnDecisionResolver>();
                if (catalog is null || resolver is null || string.IsNullOrWhiteSpace(binding.DecisionReference))
                {
                    SetStatus("Decision.Unavailable", isError: true);
                    return;
                }

                var lookup = new BpmnDecisionLookup(profileId, binding.DecisionReference, Binding: binding);
                var response = await new BpmnDecisionCatalogAccess(catalog, resolver)
                    .ResolveAsync(operation.Request, lookup, operation.Token).ConfigureAwait(true);
                if (!operations.IsCurrent(operation) || response.Result is not { } resolution)
                {
                    return;
                }

                if (resolution.Decision is not { } found)
                {
                    SetLookupStatus(resolution.Status, resolution.Detail);
                    return;
                }

                if (selected is not null && !BpmnDecisionUiAccess.SameSource(selected, found))
                {
                    SetStatus("Decision.SourceChanged", isError: true);
                    return;
                }
            }

            if (!CanEdit)
            {
                SetStatus("Decision.ReadOnly", isError: true);
                return;
            }

            _committing = true;
            var result = await service.ApplyPreparedAsync(operation.Request, plan).ConfigureAwait(true);
            if (_disposed)
            {
                return;
            }

            // A successful edit replaces the document and therefore invalidates its own request.
            if (result.Status == BpmnDecisionEditStatus.Applied)
            {
                ResetPicker();
                SetStatus("Decision.Applied");
                return;
            }

            if (!operations.IsCurrent(operation))
            {
                return;
            }

            var key = result.Status switch
            {
                BpmnDecisionEditStatus.NoChange => "Decision.NoChange",
                BpmnDecisionEditStatus.ReadOnly => "Decision.ReadOnly",
                BpmnDecisionEditStatus.Stale => "Decision.Stale",
                BpmnDecisionEditStatus.Invalid => "Decision.InvalidDraft",
                _ => "Decision.Rejected",
            };
            var rejections = result.EditResult?.Rejections.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}") ?? [];
            SetDiagnostics(key, result.Diagnostics, result.Status != BpmnDecisionEditStatus.NoChange, rejections);
        }
        catch (OperationCanceledException) when (operation.Token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            ReportException(exception, operations, operation);
        }
        finally
        {
            _committing = false;
            if (operations.IsCurrent(operation))
            {
                _saving = false;
            }

            operations.Finish(operation);
        }
    }

    private BpmnDecisionDraftEditorContext DraftEditorContext(BpmnDecisionReference? decision, BpmnDecisionBinding binding)
    {
        var revision = _draftRevision;
        var request = _operations?.Request;
        return new(decision, binding, EventCallback.Factory.Create<BpmnDecisionBinding>(this,
            value => SetHostDraftAsync(value, revision, request)));
    }

    private Task SetHostDraftAsync(BpmnDecisionBinding binding, long revision, BpmnDecisionRequest? request) =>
        revision == _draftRevision && request is { IsCurrent: true } && ReferenceEquals(request, _operations?.Request)
            ? SetDraftAsync(binding)
            : Task.CompletedTask;

    private Task SetDraftAsync(BpmnDecisionBinding binding)
    {
        if (!CanEdit || _saving || _committing || (!_manual && _selected is null) || _operations?.Request is not { IsCurrent: true })
        {
            return Task.CompletedTask;
        }

        _operations.Cancel();
        _saving = false;
        _draftRevision++;
        if (binding is null || !string.Equals(binding.ProfileId, ProfileId, StringComparison.Ordinal))
        {
            _draftValid = false;
            SetStatus("Decision.InvalidDraft", isError: true);
            return Task.CompletedTask;
        }

        _draft = binding;
        _draftValid = true;
        ClearStatus();
        return Task.CompletedTask;
    }

    private void UpdateCamunda(Func<Camunda7DecisionBinding, Camunda7DecisionBinding> update)
    {
        if (_draft is Camunda7DecisionBinding draft)
        {
            _ = SetDraftAsync(update(draft));
        }
    }

    private void UpdateZeebe(Func<ZeebeDecisionBinding, ZeebeDecisionBinding> update)
    {
        if (_draft is ZeebeDecisionBinding draft)
        {
            _ = SetDraftAsync(update(draft));
        }
    }

    private static string? Value(ChangeEventArgs args) =>
        args.Value is string { Length: > 0 } value ? value : null;

    private string? Invalid(string field) => _invalidFields.Contains(field) ? "true" : null;

    private string? DescribedBy(string field, string? helpId = null) =>
        _invalidFields.Contains(field)
            ? helpId is null ? _statusId : $"{helpId} {_statusId}"
            : helpId;

    private void HandleInvalidated()
    {
        if (_disposed)
        {
            return;
        }

        ResetPicker();
        SetStatus("Decision.Stale", isError: true);
        _ = InvokeAsync(StateHasChanged);
    }

    private void ResetPicker()
    {
        _choosing = false;
        _manual = false;
        _searching = false;
        _saving = false;
        _results = [];
        _selected = null;
        _draft = null;
        _draftValid = true;
        _draftRevision++;
        ClearStatus();
    }

    private void SetLookupStatus(BpmnDecisionLookupStatus status, string? detail) =>
        SetStatus(status switch
        {
            BpmnDecisionLookupStatus.Missing => "Decision.Missing",
            BpmnDecisionLookupStatus.Ambiguous => "Decision.Ambiguous",
            BpmnDecisionLookupStatus.Forbidden => "Decision.Forbidden",
            _ => "Decision.Unavailable",
        }, detail, status != BpmnDecisionLookupStatus.Missing);

    private void SetDiagnostics(string key, IReadOnlyList<BpmnDecisionDiagnostic> diagnostics, bool isError,
        IEnumerable<string>? additional = null)
    {
        var localizer = Localizer<BpmnDecisionEditorStrings>();
        var detail = string.Join(" ", diagnostics.Select(diagnostic =>
        {
            var message = localizer[$"Diagnostic.{diagnostic.Code}"];
            return $"{diagnostic.Code}: {(message.ResourceNotFound ? diagnostic.Message : message.Value)}";
        })
            .Concat(additional ?? []));
        SetStatus(key, detail, isError);
        foreach (var diagnostic in diagnostics.Where(diagnostic =>
            diagnostic.Severity == BpmnDecisionDiagnosticSeverity.Error && diagnostic.Field is not null))
        {
            _invalidFields.Add(diagnostic.Field!);
        }
    }

    private void SetStatus(string key, string? detail = null, bool isError = false)
    {
        _invalidFields.Clear();
        _statusKey = key;
        _statusDetail = detail;
        _statusIsError = isError;
    }

    private void ClearStatus()
    {
        _invalidFields.Clear();
        _statusKey = null;
        _statusDetail = null;
        _statusIsError = false;
    }

    private void ReportException(Exception exception, BpmnDecisionUiOperationGuard operations, BpmnDecisionUiOperation operation)
    {
        if (operations.IsCurrent(operation))
        {
            LogException(exception);
            SetStatus("Decision.Error", isError: true);
        }
    }

    private void LogException(Exception exception)
    {
        if (Services.GetService<ILogger<BpmnDecisionPicker>>() is { } logger)
        {
            LogOperationFailure(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "BPMN decision picker operation failed.")]
    private static partial void LogOperationFailure(ILogger logger, Exception exception);
}
