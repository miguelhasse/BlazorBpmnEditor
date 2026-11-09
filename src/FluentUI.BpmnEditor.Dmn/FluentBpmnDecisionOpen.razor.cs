using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Resolves and opens a linked decision without changing the BPMN document.</summary>
/// <remarks>Can be used independently inside a <see cref="BpmnEditorScope"/>, including read-only scopes.</remarks>
public sealed partial class FluentBpmnDecisionOpen : IDisposable
{
    private readonly string _statusId = "fluent-bpmn-decision-open-status-" + Guid.NewGuid().ToString("N");
    private BpmnEditorSession? _observedSession;
    private FluentBpmnDecisionContext? _observedContext;
    private IBpmnDecisionBindingAdapter? _observedAdapter;
    private IBpmnDecisionBindingAdapter? _requestAdapter;
    private BpmnDecisionLookup? _observedLookup;
    private string? _observedTarget;
    private BpmnDecisionRequestGuard? _guard;
    private BpmnDecisionRequest? _request;
    private CancellationTokenSource? _cancellation;
    private long _operation;
    private bool _isOpening;
    private bool _isDisposed;
    private bool _isError;
    private string? _statusKey;
    private string? _detail;

    [Inject]
    private IStringLocalizer<FluentBpmnDecisionStrings> Text { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [CascadingParameter]
    private BpmnEditorSession? Session { get; set; }

    [CascadingParameter]
    private FluentBpmnDecisionContext? DecisionContext { get; set; }

    /// <summary>The engine reference to resolve; null when no decision is linked.</summary>
    [Parameter]
    public BpmnDecisionLookup? Lookup { get; set; }

    /// <summary>
    /// Optional selected task ID. When provided, opening is rejected if the current selection differs.
    /// </summary>
    [Parameter]
    public string? TargetElementId { get; set; }

    private IBpmnDecisionResolver? Resolver => DecisionContext?.Resolver
        ?? Services.GetService(typeof(IBpmnDecisionResolver)) as IBpmnDecisionResolver;
    private IBpmnDecisionNavigator? Navigator => DecisionContext?.Navigator
        ?? Services.GetService(typeof(IBpmnDecisionNavigator)) as IBpmnDecisionNavigator;
    private bool HasNavigationServices => Resolver is not null && Navigator is not null;
    private bool HasProfile => Lookup is { } lookup
        && (lookup.Binding is null || string.Equals(lookup.Binding.ProfileId, lookup.ProfileId, StringComparison.Ordinal))
        && FluentBpmnDecisionProfile.Find(Session, lookup.ProfileId) is not null;
    private bool HasSelectedTask => Session is { EditedDocument: { } document } session
        && session.State.Selection is [var elementId]
        && (TargetElementId is null || string.Equals(TargetElementId, elementId, StringComparison.Ordinal))
        && IsBusinessRuleTask(document, elementId);
    private bool CanOpen => Session is not null && _guard is not null && HasNavigationServices && HasSelectedTask
        && HasProfile
        && Lookup is { } lookup && !string.IsNullOrWhiteSpace(lookup.DecisionId)
        && !string.IsNullOrWhiteSpace(lookup.ProfileId);
    private bool HasOpenStatus => _statusKey is not null || !HasSelectedTask || Lookup is null
        || string.IsNullOrWhiteSpace(Lookup.DecisionId) || !HasNavigationServices || !HasProfile;
    private string StatusText => _statusKey == "Open.Failed"
        ? Text[_statusKey, _detail ?? string.Empty]
        : Text[_statusKey!];

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_observedSession, Session))
        {
            DetachSession();
            _observedSession = Session;
            if (Session is not null)
            {
                _guard = new BpmnDecisionRequestGuard(Session, DecisionContext?.BpmnRevision);
                Session.StateChanged += OnSessionChanged;
            }

            CancelOperation();
            ClearStatus();
        }
        else if (_guard is not null)
        {
            _guard.SetSourceRevision(DecisionContext?.BpmnRevision);
            if (HostContextChanged(_observedContext, DecisionContext))
            {
                _guard.Invalidate();
                if (_request is null) ClearStatus();
            }
        }

        var adapter = FluentBpmnDecisionProfile.Find(Session, Lookup?.ProfileId);
        if (!Equals(_observedLookup, Lookup) || !string.Equals(_observedTarget, TargetElementId, StringComparison.Ordinal)
            || !ReferenceEquals(_observedAdapter, adapter))
        {
            _guard?.Invalidate();
            CancelOperation();
            ClearStatus();
        }
        else if (_request is { IsCurrent: false })
        {
            CancelOperation();
            SetStatus("Open.Stale");
        }

        _observedContext = DecisionContext;
        _observedAdapter = adapter;
        _observedLookup = Lookup;
        _observedTarget = TargetElementId;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _isDisposed = true;
        CancelOperation();
        DetachSession();
    }

    private async Task OpenAsync()
    {
        if (!CanOpen || _isOpening || _guard is null || Lookup is not { } lookup
            || Resolver is not { } resolver || Navigator is not { } navigator)
        {
            SetStatus("Open.Unavailable");
            return;
        }

        CancelOperation();
        _guard.Invalidate();
        var request = _guard.Capture();
        if (request is null || (TargetElementId is not null && request.ElementId != TargetElementId)
            || !IsBusinessRuleTask(request.Document, request.ElementId))
        {
            SetStatus("Open.Stale");
            return;
        }

        var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        _request = request;
        _requestAdapter = FluentBpmnDecisionProfile.Find(Session, lookup.ProfileId);
        var operation = _operation;
        _isOpening = true;
        SetStatus("Open.Loading");
        try
        {
            var result = await new BpmnDecisionNavigationService(resolver, navigator)
                .OpenAsync(request, lookup, cancellation.Token);
            if (!IsOperationCurrent(operation, request, cancellation)) return;
            if (result.Status == BpmnDecisionNavigationStatus.Stale)
            {
                SetStatus("Open.Stale");
            }
            else if (result.Status == BpmnDecisionNavigationStatus.Opened)
            {
                SetStatus("Open.Opened");
            }
            else
            {
                SetStatus(StatusKey(result.Resolution?.Status), result.Resolution?.Detail);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (IsOperationCurrent(operation, request, cancellation))
            {
                SetStatus("Open.Failed", exception.Message, true);
            }
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation))
            {
                _cancellation = null;
                _request = null;
                _requestAdapter = null;
                _isOpening = false;
            }

            cancellation.Dispose();
        }
    }

    private static string StatusKey(BpmnDecisionLookupStatus? status) => status switch
    {
        BpmnDecisionLookupStatus.Missing => "Open.Missing",
        BpmnDecisionLookupStatus.Ambiguous => "Open.Ambiguous",
        BpmnDecisionLookupStatus.Forbidden => "Open.Forbidden",
        _ => "Open.Unavailable",
    };

    private static bool IsBusinessRuleTask(BpmnDocument document, string elementId)
    {
        var tasks = document.FlowNodes.Where(node => node.Id == elementId).Take(2).ToArray();
        return tasks.Length == 1 && tasks[0].Type == BpmnFlowNodeType.BusinessRuleTask
            && ReferenceEquals(document.Find(elementId), tasks[0]);
    }

    private static bool HostContextChanged(FluentBpmnDecisionContext? previous, FluentBpmnDecisionContext? current) =>
        (previous is null) != (current is null)
        || !ReferenceEquals(previous?.Catalog, current?.Catalog)
        || !ReferenceEquals(previous?.Resolver, current?.Resolver)
        || !ReferenceEquals(previous?.Navigator, current?.Navigator)
        || !string.Equals(previous?.BpmnRevision, current?.BpmnRevision, StringComparison.Ordinal)
        || !string.Equals(previous?.CatalogRevision, current?.CatalogRevision, StringComparison.Ordinal);

    private bool IsOperationCurrent(long operation, BpmnDecisionRequest request, CancellationTokenSource cancellation) =>
        !_isDisposed && operation == _operation && !cancellation.IsCancellationRequested && request.IsCurrent
        && _requestAdapter is not null
        && ReferenceEquals(_requestAdapter, FluentBpmnDecisionProfile.Find(Session, Lookup?.ProfileId));

    private void OnSessionChanged(object? sender, EventArgs args)
    {
        if (_isDisposed) return;
        if (_request is { IsCurrent: false })
        {
            CancelOperation();
            SetStatus("Open.Stale");
        }
        else if (_request is null)
        {
            ClearStatus();
        }

        _ = InvokeAsync(() =>
        {
            if (!_isDisposed) StateHasChanged();
        });
    }

    private void SetStatus(string key, string? detail = null, bool isError = false)
    {
        _statusKey = key;
        _detail = detail;
        _isError = isError;
    }

    private void ClearStatus()
    {
        _statusKey = null;
        _detail = null;
        _isError = false;
    }

    private void CancelOperation()
    {
        _operation++;
        _cancellation?.Cancel();
        _cancellation = null;
        _request = null;
        _requestAdapter = null;
        _isOpening = false;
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
