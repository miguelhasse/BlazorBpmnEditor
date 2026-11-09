using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Fluent property editor for a host-selected decision profile.</summary>
/// <remarks>Edits use the bridge's guarded, atomic command pipeline, not the scalar property callback.</remarks>
public sealed partial class FluentBpmnDecisionPicker : IDisposable
{
    private static readonly string[] CamundaBindings = ["", "latest", "deployment", "version", "versionTag"];
    private static readonly string[] ZeebeBindings = ["", "latest", "deployment", "versionTag"];
    private static readonly string[] CamundaMappers = ["", "resultList", "singleEntry", "singleResult", "collectEntries"];

    private readonly string _actionStatusId = "fluent-bpmn-decision-status-" + Guid.NewGuid().ToString("N");
    private readonly HashSet<string> _invalidFields = new(StringComparer.Ordinal);
    private BpmnEditorSession? _observedSession;
    private FluentBpmnDecisionContext? _observedContext;
    private IBpmnDecisionBindingAdapter? _observedAdapter;
    private (string? ElementId, string? ProfileId, int Revision) _observedEntry;
    private BpmnDecisionRequestGuard? _guard;
    private BpmnDecisionRequest? _pickerRequest;
    private IBpmnDecisionBindingAdapter? _pickerAdapter;
    private BpmnDecisionBinding? _currentBinding;
    private BpmnDecisionBinding? _draft;
    private BpmnDecisionReference? _selectedDecision;
    private CancellationTokenSource? _searchCancellation;
    private CancellationTokenSource? _applyCancellation;
    private long _searchOperation;
    private long _applyOperation;
    private long _draftGeneration;
    private bool _isOpen;
    private bool _isSearching;
    private bool _isApplying;
    private bool _isCommitting;
    private bool _isDisposed;
    private bool _actionIsError;
    private bool _searchIsError;
    private string? _actionStatusKey;
    private string? _actionDetail;
    private string? _searchStatusKey;
    private string? _searchDetail;
    private string? _bindingFailure;
    private string _searchText = string.Empty;
    private IReadOnlyList<BpmnDecisionReference> _decisions = [];
    private IReadOnlyList<string> _diagnostics = [];

    [Inject]
    private IStringLocalizer<FluentBpmnDecisionStrings> L { get; set; } = default!;

    [CascadingParameter]
    private BpmnEditorSession? Session { get; set; }

    [CascadingParameter]
    private FluentBpmnDecisionContext? DecisionContext { get; set; }

    private string? ProfileId => Entry.Binding is { Type: BpmnDecisionPropertyGroupBuilder.PickerBindingType } binding
        && binding.Parameters.TryGetValue("profileId", out var profileId) && !string.IsNullOrWhiteSpace(profileId)
            ? profileId : null;

    private bool IsEnabled => Services.GetService(typeof(FluentBpmnDecisionRegistration)) is not null;

    private bool HasProfile => FluentBpmnDecisionProfile.Find(Session, ProfileId) is not null;

    private IBpmnDecisionCatalog? Catalog => DecisionContext?.Catalog
        ?? Services.GetService(typeof(IBpmnDecisionCatalog)) as IBpmnDecisionCatalog;

    private IBpmnDecisionResolver? Resolver => DecisionContext?.Resolver
        ?? Services.GetService(typeof(IBpmnDecisionResolver)) as IBpmnDecisionResolver;

    private BpmnDecisionLookup? LinkedLookup => _currentBinding is { DecisionReference: { Length: > 0 } reference } binding
        && ProfileId is { Length: > 0 } profileId
            ? new BpmnDecisionLookup(profileId, reference, Binding: binding) : null;

    private string ActionStatusText => _actionStatusKey == "Picker.Failed"
        ? L[_actionStatusKey, _actionDetail ?? string.Empty] : L[_actionStatusKey!];

    private string SearchStatusText => _searchStatusKey == "Picker.Failed"
        ? L[_searchStatusKey, _searchDetail ?? string.Empty] : L[_searchStatusKey!];

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!IsEnabled)
        {
            ClosePicker();
            DetachSession();
            return;
        }

        var entry = (Context.ElementId, ProfileId, Context.Revision);
        if (!ReferenceEquals(_observedSession, Session))
        {
            DetachSession();
            _observedSession = Session;
            if (Session is not null)
            {
                _guard = new BpmnDecisionRequestGuard(Session, DecisionContext?.BpmnRevision);
                Session.StateChanged += OnSessionChanged;
            }

            ClosePicker();
            ClearActionStatus();
        }
        else if (_guard is not null)
        {
            _guard.SetSourceRevision(DecisionContext?.BpmnRevision);
            if (HostContextChanged(_observedContext, DecisionContext))
            {
                _guard.Invalidate();
            }
        }

        var adapter = FluentBpmnDecisionProfile.Find(Session, entry.ProfileId);
        if (_observedEntry != entry || !ReferenceEquals(_observedAdapter, adapter))
        {
            _guard?.Invalidate();
            ClosePicker();
            ClearActionStatus();
        }
        else if (_pickerRequest is { IsCurrent: false } && !_isCommitting)
        {
            ClosePicker();
            SetActionStatus("Picker.Stale");
        }
        else if (ReadOnly && _isOpen)
        {
            ClosePicker();
            SetActionStatus("Picker.ReadOnly");
        }

        _observedContext = DecisionContext;
        _observedAdapter = adapter;
        _observedEntry = entry;
        RefreshCurrentBinding();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _isDisposed = true;
        ClosePicker();
        DetachSession();
    }

    private async Task BeginAsync()
    {
        if (_isApplying) return;
        ClearActionStatus();
        if (ReadOnly || Session?.State.IsReadOnly == true)
        {
            SetActionStatus("Picker.ReadOnly");
            return;
        }

        if (_guard is null || ProfileId is not { Length: > 0 } profileId
            || FluentBpmnDecisionProfile.Find(Session, profileId) is not { } adapter)
        {
            SetActionStatus("Picker.Unavailable", isError: true);
            return;
        }

        ClosePicker();
        _guard.Invalidate();
        var request = _guard.Capture();
        if (request is null || request.ElementId != Context.ElementId)
        {
            SetActionStatus("Picker.Stale");
            return;
        }

        try
        {
            if (!TryReadBinding(request, profileId, adapter, out var draft))
            {
                SetActionStatus("Picker.Unavailable", isError: true);
                return;
            }

            _pickerRequest = request;
            _pickerAdapter = adapter;
            _draft = draft;
            _draftGeneration++;
            _searchText = string.Empty;
            _isOpen = true;
            await SearchAsync(request);
        }
        catch (Exception exception)
        {
            SetActionStatus("Picker.Failed", exception.Message, true);
        }
    }

    private async Task SearchAsync(BpmnDecisionRequest request)
    {
        if (!CanChangeDraft(request)) return;
        CancelSearch();
        ClearSelection();
        ClearActionStatus();
        _decisions = [];
        if (Catalog is not { } catalog || Resolver is not { } resolver)
        {
            SetSearchStatus("Picker.Unavailable");
            return;
        }

        var cancellation = new CancellationTokenSource();
        _searchCancellation = cancellation;
        var operation = _searchOperation;
        _isSearching = true;
        SetSearchStatus("Picker.Loading");
        try
        {
            var result = await new BpmnDecisionCatalogAccess(catalog, resolver)
                .SearchAsync(request, new BpmnDecisionCatalogQuery(_searchText), cancellation.Token);
            if (!IsSearchCurrent(operation, request, cancellation)) return;
            if (result.Result is not { } response)
            {
                SetSearchStatus("Picker.Stale");
                return;
            }

            _decisions = response.Decisions;
            if (response.Status == BpmnDecisionLookupStatus.Found)
            {
                _searchStatusKey = null;
                _searchDetail = null;
            }
            else
            {
                SetSearchStatus(SearchStatusKey(response.Status), response.Detail);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (IsSearchCurrent(operation, request, cancellation))
            {
                SetSearchStatus("Picker.Failed", exception.Message, true);
            }
        }
        finally
        {
            if (ReferenceEquals(_searchCancellation, cancellation))
            {
                _searchCancellation = null;
                _isSearching = false;
            }

            cancellation.Dispose();
        }
    }

    private void SelectDecision(BpmnDecisionRequest request, BpmnDecisionReference decision)
    {
        if (!CanChangeDraft(request) || !_decisions.Contains(decision)) return;
        _selectedDecision = decision;
        _draftGeneration++;
        ClearActionStatus();
    }

    private async Task ApplyAsync(BpmnDecisionRequest request, BpmnDecisionReference? selection)
    {
        if (!CanChangeDraft(request) || _draft is not { } draft || ProfileId is not { Length: > 0 } profileId)
        {
            SetActionStatus(ReadOnly ? "Picker.ReadOnly" : "Picker.Stale");
            return;
        }

        if (!string.Equals(draft.ProfileId, profileId, StringComparison.Ordinal))
        {
            SetActionStatus("Picker.InvalidDraft", isError: true);
            return;
        }

        if (_pickerAdapter is not { } adapter)
        {
            SetActionStatus("Picker.Unavailable", isError: true);
            return;
        }

        var profiles = new BpmnDecisionBindingRegistry().Register(adapter);
        CancelSearch();
        _searchStatusKey = null;
        _searchDetail = null;
        var cancellation = new CancellationTokenSource();
        _applyCancellation = cancellation;
        var operation = _applyOperation;
        _isApplying = true;
        ClearActionStatus();
        try
        {
            var service = new BpmnDecisionBindingService(profiles);
            var selectedBinding = selection is null ? draft : adapter.WithDecision(draft, selection);
            if (selectedBinding is null || !string.Equals(selectedBinding.ProfileId, profileId, StringComparison.Ordinal)
                || (selection is not null && (selectedBinding.IsDynamicReference
                    || string.IsNullOrWhiteSpace(selectedBinding.DecisionReference))))
            {
                SetActionStatus("Picker.SelectionInvalid", isError: true);
                return;
            }

            var plan = service.Prepare(request.Document, request.ElementId, selectedBinding);
            if (plan.Status == BpmnDecisionBindingPlanStatus.Invalid)
            {
                SetDiagnostics(plan.Diagnostics);
                SetActionStatus("Picker.Invalid", isError: true, preserveDiagnostics: true);
                return;
            }

            if (!selectedBinding.IsDynamicReference)
            {
                if (Catalog is not { } catalog || Resolver is not { } resolver
                    || string.IsNullOrWhiteSpace(selectedBinding.DecisionReference))
                {
                    SetActionStatus("Picker.Unavailable", isError: true);
                    return;
                }

                SetActionStatus("Picker.Checking");
                var lookup = new BpmnDecisionLookup(profileId, selectedBinding.DecisionReference, Binding: selectedBinding);
                var guarded = await new BpmnDecisionCatalogAccess(catalog, resolver)
                    .ResolveAsync(request, lookup, cancellation.Token);
                if (!IsApplyCurrent(operation, request, cancellation)) return;
                if (guarded.Result is not { } resolution)
                {
                    SetActionStatus("Picker.Stale");
                    return;
                }

                if (resolution.Decision is not { } resolved)
                {
                    SetActionStatus(SearchStatusKey(resolution.Status), resolution.Detail, isError: true);
                    return;
                }

                if (selection is not null && !SameDecision(selection, resolved))
                {
                    SetActionStatus("Picker.SelectionChanged", isError: true);
                    return;
                }
            }

            if (!IsApplyCurrent(operation, request, cancellation)) return;
            _isCommitting = true;
            var result = await service.ApplyPreparedAsync(request, plan);
            if (_isDisposed || operation != _applyOperation || !ReferenceEquals(_applyCancellation, cancellation)) return;
            SetDiagnostics(result.Diagnostics, result.EditResult?.Rejections.Select(item => item.Message));
            switch (result.Status)
            {
                case BpmnDecisionEditStatus.Applied:
                    ClosePicker();
                    SetActionStatus("Picker.Applied", preserveDiagnostics: true);
                    break;
                case BpmnDecisionEditStatus.NoChange:
                    ClosePicker();
                    SetActionStatus("Picker.NoChange", preserveDiagnostics: true);
                    break;
                case BpmnDecisionEditStatus.Invalid:
                    SetActionStatus("Picker.Invalid", isError: true, preserveDiagnostics: true);
                    break;
                case BpmnDecisionEditStatus.ReadOnly:
                    ClosePicker();
                    SetActionStatus("Picker.ReadOnly");
                    break;
                case BpmnDecisionEditStatus.Stale:
                    ClosePicker();
                    SetActionStatus("Picker.Stale");
                    break;
                default:
                    SetActionStatus("Picker.Rejected", isError: true, preserveDiagnostics: true);
                    break;
            }

            RefreshCurrentBinding();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (!_isDisposed && operation == _applyOperation)
            {
                SetActionStatus("Picker.Failed", exception.Message, true);
            }
        }
        finally
        {
            if (ReferenceEquals(_applyCancellation, cancellation))
            {
                _applyCancellation = null;
                _isApplying = false;
                _isCommitting = false;
            }

            cancellation.Dispose();
        }
    }

    private FluentBpmnDecisionDraftContext CustomDraftContext(BpmnDecisionRequest request, BpmnDecisionBinding draft)
    {
        var generation = _draftGeneration;
        return new(draft, request, EventCallback.Factory.Create<BpmnDecisionBinding>(
            this, value => SetCustomDraftAsync(request, generation, value)), !CanChangeDraft(request), _selectedDecision);
    }

    private Task SetCustomDraftAsync(BpmnDecisionRequest request, long generation, BpmnDecisionBinding value)
    {
        if (!CanChangeDraft(request) || generation != _draftGeneration) return Task.CompletedTask;
        if (value is null || !string.Equals(value.ProfileId, ProfileId, StringComparison.Ordinal))
        {
            SetActionStatus("Picker.InvalidDraft", isError: true);
            return Task.CompletedTask;
        }

        if (!string.Equals(_draft?.DecisionReference, value.DecisionReference, StringComparison.Ordinal))
        {
            ClearSelection();
        }

        _draft = value;
        _draftGeneration++;
        ClearActionStatus();
        return Task.CompletedTask;
    }

    private Task SetSearchTextAsync(BpmnDecisionRequest request, string? value)
    {
        if (!CanChangeDraft(request)) return Task.CompletedTask;
        _searchText = value ?? string.Empty;
        CancelSearch();
        ClearSelection();
        ClearActionStatus();
        _decisions = [];
        _searchStatusKey = null;
        _searchDetail = null;
        return Task.CompletedTask;
    }

    private Task SetCamundaReferenceAsync(BpmnDecisionRequest request, string? value) =>
        ChangeCamundaAsync(request, binding => binding with { DecisionRef = EmptyToNull(value) });

    private Task SetCamundaBindingAsync(BpmnDecisionRequest request, string? value) =>
        ChangeCamundaAsync(request, binding => binding with { DecisionRefBinding = EmptyToNull(value) });

    private Task SetCamundaVersionAsync(BpmnDecisionRequest request, string? value) =>
        ChangeCamundaAsync(request, binding => binding with { DecisionRefVersion = EmptyToNull(value) });

    private Task SetCamundaVersionTagAsync(BpmnDecisionRequest request, string? value) =>
        ChangeCamundaAsync(request, binding => binding with { DecisionRefVersionTag = EmptyToNull(value) });

    private Task SetCamundaMapperAsync(BpmnDecisionRequest request, string? value) =>
        ChangeCamundaAsync(request, binding => binding with { MapDecisionResult = EmptyToNull(value) });

    private Task SetCamundaResultVariableAsync(BpmnDecisionRequest request, string? value) =>
        ChangeCamundaAsync(request, binding => binding with { ResultVariable = EmptyToNull(value) });

    private Task SetCamundaTenantAsync(BpmnDecisionRequest request, string? value) =>
        ChangeCamundaAsync(request, binding => binding with { DecisionRefTenantId = EmptyToNull(value) });

    private Task SetZeebeReferenceAsync(BpmnDecisionRequest request, string? value) =>
        ChangeZeebeAsync(request, binding => binding with { DecisionId = EmptyToNull(value) });

    private Task SetZeebeResultVariableAsync(BpmnDecisionRequest request, string? value) =>
        ChangeZeebeAsync(request, binding => binding with { ResultVariable = EmptyToNull(value) });

    private Task SetZeebeBindingAsync(BpmnDecisionRequest request, string? value) =>
        ChangeZeebeAsync(request, binding => binding with { BindingType = EmptyToNull(value) });

    private Task SetZeebeVersionTagAsync(BpmnDecisionRequest request, string? value) =>
        ChangeZeebeAsync(request, binding => binding with { VersionTag = EmptyToNull(value) });

    private Task ChangeCamundaAsync(BpmnDecisionRequest request, Func<Camunda7DecisionBinding, Camunda7DecisionBinding> change)
    {
        if (CanChangeDraft(request) && _draft is Camunda7DecisionBinding binding)
        {
            var updated = change(binding);
            if (!string.Equals(binding.DecisionReference, updated.DecisionReference, StringComparison.Ordinal))
            {
                ClearSelection();
            }

            _draft = updated;
            _draftGeneration++;
            ClearActionStatus();
        }

        return Task.CompletedTask;
    }

    private Task ChangeZeebeAsync(BpmnDecisionRequest request, Func<ZeebeDecisionBinding, ZeebeDecisionBinding> change)
    {
        if (CanChangeDraft(request) && _draft is ZeebeDecisionBinding binding)
        {
            var updated = change(binding);
            if (!string.Equals(binding.DecisionReference, updated.DecisionReference, StringComparison.Ordinal))
            {
                ClearSelection();
            }

            _draft = updated;
            _draftGeneration++;
            ClearActionStatus();
        }

        return Task.CompletedTask;
    }

    private static string? EmptyToNull(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static IEnumerable<string> ChoicesWithCurrent(string[] choices, string? current)
    {
        var value = current ?? string.Empty;
        return choices.Contains(value, StringComparer.Ordinal) ? choices : choices.Prepend(value);
    }

    private string BindingLabel(string value) => value.Length == 0 ? L["Picker.DefaultBinding"] : value;

    private string MapperLabel(string value) => value.Length == 0 ? L["Picker.DefaultMapper"] : value;

    private string DecisionLabel(BpmnDecisionReference decision)
    {
        var name = decision.DisplayName ?? decision.DecisionId;
        return decision.AuthoringRevision is { } revision
            ? L["Picker.ResultItemWithRevision", name, decision.DecisionId, decision.ModelNamespace, decision.DocumentId, revision]
            : L["Picker.ResultItem", name, decision.DecisionId, decision.ModelNamespace, decision.DocumentId];
    }

    private string? Invalid(string field) => _invalidFields.Contains(field) ? "true" : null;

    private string? DescribedBy(string field) => _invalidFields.Contains(field) ? _actionStatusId : null;

    private string DiagnosticText(BpmnDecisionDiagnostic diagnostic)
    {
        var localized = L["Diagnostic." + diagnostic.Code];
        return localized.ResourceNotFound ? diagnostic.Message : localized.Value;
    }

    private void SetDiagnostics(IReadOnlyList<BpmnDecisionDiagnostic> diagnostics, IEnumerable<string>? rejections = null)
    {
        _diagnostics = diagnostics.Select(DiagnosticText).Concat(rejections ?? []).ToArray();
        _invalidFields.Clear();
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Severity == BpmnDecisionDiagnosticSeverity.Error && diagnostic.Field is { Length: > 0 } field)
            {
                _invalidFields.Add(field);
            }
        }
    }

    private static string SearchStatusKey(BpmnDecisionLookupStatus status) => status switch
    {
        BpmnDecisionLookupStatus.Missing => "Picker.Missing",
        BpmnDecisionLookupStatus.Ambiguous => "Picker.Ambiguous",
        BpmnDecisionLookupStatus.Forbidden => "Picker.Forbidden",
        _ => "Picker.Unavailable",
    };

    private static bool SameDecision(BpmnDecisionReference selected, BpmnDecisionReference resolved) =>
        string.Equals(selected.DocumentId, resolved.DocumentId, StringComparison.Ordinal)
        && string.Equals(selected.ModelNamespace, resolved.ModelNamespace, StringComparison.Ordinal)
        && string.Equals(selected.DecisionId, resolved.DecisionId, StringComparison.Ordinal)
        && (selected.AuthoringRevision is null
            || string.Equals(selected.AuthoringRevision, resolved.AuthoringRevision, StringComparison.Ordinal));

    private static bool HostContextChanged(FluentBpmnDecisionContext? previous, FluentBpmnDecisionContext? current) =>
        (previous is null) != (current is null)
        || !ReferenceEquals(previous?.Catalog, current?.Catalog)
        || !ReferenceEquals(previous?.Resolver, current?.Resolver)
        || !ReferenceEquals(previous?.Navigator, current?.Navigator)
        || !ReferenceEquals(previous?.CustomDraftEditor, current?.CustomDraftEditor)
        || !string.Equals(previous?.CatalogRevision, current?.CatalogRevision, StringComparison.Ordinal);

    private static bool TryReadBinding(BpmnDecisionRequest request, string profileId,
        IBpmnDecisionBindingAdapter adapter, out BpmnDecisionBinding? binding)
    {
        binding = null;
        var tasks = request.Document.FlowNodes.Where(node => node.Id == request.ElementId).Take(2).ToArray();
        if (tasks.Length != 1 || tasks[0].Type != BpmnFlowNodeType.BusinessRuleTask
            || !ReferenceEquals(request.Document.Find(request.ElementId), tasks[0]))
        {
            return false;
        }

        binding = adapter.Read(tasks[0]);
        return binding is not null && string.Equals(binding.ProfileId, profileId, StringComparison.Ordinal);
    }

    private void RefreshCurrentBinding()
    {
        _currentBinding = null;
        _bindingFailure = null;
        if (_guard is null || ProfileId is not { Length: > 0 } profileId
            || FluentBpmnDecisionProfile.Find(Session, profileId) is not { } adapter)
        {
            return;
        }

        try
        {
            var request = _guard.Capture();
            if (request is not null && request.ElementId == Context.ElementId
                && TryReadBinding(request, profileId, adapter, out var binding))
            {
                _currentBinding = binding;
            }
        }
        catch (Exception exception)
        {
            _bindingFailure = exception.Message;
        }
    }

    private bool CanChangeDraft(BpmnDecisionRequest request) =>
        !_isDisposed && !_isApplying && !ReadOnly && Session?.State.IsReadOnly == false
        && _pickerAdapter is not null && ReferenceEquals(_pickerAdapter, FluentBpmnDecisionProfile.Find(Session, ProfileId))
        && ReferenceEquals(request, _pickerRequest) && request.IsCurrent
        && string.Equals(request.ElementId, Context.ElementId, StringComparison.Ordinal);

    private bool IsApplyCurrent(long operation, BpmnDecisionRequest request, CancellationTokenSource cancellation) =>
        !_isDisposed && operation == _applyOperation && !cancellation.IsCancellationRequested
        && !ReadOnly && Session?.State.IsReadOnly == false && ReferenceEquals(request, _pickerRequest)
        && _pickerAdapter is not null && ReferenceEquals(_pickerAdapter, FluentBpmnDecisionProfile.Find(Session, ProfileId))
        && request.IsCurrent && string.Equals(request.ElementId, Context.ElementId, StringComparison.Ordinal);

    private bool IsSearchCurrent(long operation, BpmnDecisionRequest request, CancellationTokenSource cancellation) =>
        operation == _searchOperation && !cancellation.IsCancellationRequested && CanChangeDraft(request);

    private void OnSessionChanged(object? sender, EventArgs args)
    {
        if (_isDisposed) return;
        if (_pickerRequest is { IsCurrent: false } && !_isCommitting)
        {
            ClosePicker();
            SetActionStatus("Picker.Stale");
        }
        else if (_isCommitting && _pickerRequest is { } request
            && (Session?.State.IsReadOnly != false || Session.State.Selection.Length != 1
                || !string.Equals(Session.State.Selection[0], request.ElementId, StringComparison.Ordinal)))
        {
            ClosePicker();
            SetActionStatus("Picker.Stale");
        }

        _ = InvokeAsync(() =>
        {
            if (_isDisposed) return;
            RefreshCurrentBinding();
            StateHasChanged();
        });
    }

    private void Cancel()
    {
        if (_isCommitting) return;
        _guard?.Invalidate();
        ClosePicker();
        ClearActionStatus();
    }

    private void ClosePicker()
    {
        CancelSearch();
        CancelApply();
        _pickerRequest = null;
        _pickerAdapter = null;
        _draft = null;
        _selectedDecision = null;
        _draftGeneration++;
        _isOpen = false;
        _decisions = [];
        _searchStatusKey = null;
        _searchDetail = null;
    }

    private void ClearSelection()
    {
        if (_selectedDecision is null) return;
        _selectedDecision = null;
        _draftGeneration++;
    }

    private void CancelSearch()
    {
        _searchOperation++;
        _searchCancellation?.Cancel();
        _searchCancellation = null;
        _isSearching = false;
    }

    private void CancelApply()
    {
        _applyOperation++;
        _applyCancellation?.Cancel();
        _applyCancellation = null;
        _isApplying = false;
        _isCommitting = false;
    }

    private void SetActionStatus(string key, string? detail = null, bool isError = false, bool preserveDiagnostics = false)
    {
        _actionStatusKey = key;
        _actionDetail = detail;
        _actionIsError = isError;
        if (!preserveDiagnostics)
        {
            _diagnostics = [];
            _invalidFields.Clear();
        }
    }

    private void ClearActionStatus()
    {
        _actionStatusKey = null;
        _actionDetail = null;
        _actionIsError = false;
        _diagnostics = [];
        _invalidFields.Clear();
    }

    private void SetSearchStatus(string key, string? detail = null, bool isError = false)
    {
        _searchStatusKey = key;
        _searchDetail = detail;
        _searchIsError = isError;
    }

    private void DetachSession()
    {
        if (_observedSession is not null)
        {
            _observedSession.StateChanged -= OnSessionChanged;
        }

        _guard?.Dispose();
        _guard = null;
        _observedSession = null;
    }
}
