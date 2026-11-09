using Hasseware.AspNetCore.Components.Bpmn.Dmn.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Opens a linked source decision through the host without editing BPMN.</summary>
public sealed partial class BpmnDecisionOpen : IDisposable
{
    private readonly string _statusId = "bpmn-decision-open-status-" + Guid.NewGuid().ToString("N");
    private BpmnEditorSession? _attachedSession;
    private BpmnDecisionUiOperationGuard? _operations;
    private (string ProfileId, string? ElementId)? _source;
    private BpmnDecisionBinding? _binding;
    private string? _statusKey;
    private string? _statusDetail;
    private bool _statusIsError;
    private bool _hasTask;
    private bool _busy;
    private bool _disposed;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private IStringLocalizer<BpmnDecisionEditorStrings> Localizer { get; set; } = default!;

    [CascadingParameter]
    private BpmnEditorSession? EditorSession { get; set; }

    [CascadingParameter]
    private BpmnDecisionIntegrationContext? IntegrationContext { get; set; }

    /// <summary>The explicitly selected binding profile.</summary>
    [Parameter, EditorRequired]
    public string ProfileId { get; set; } = "";

    /// <summary>Optional property-entry element ID; a different selection cannot be opened.</summary>
    [Parameter]
    public string? ExpectedElementId { get; set; }

    private bool CanNavigate => (IntegrationContext?.Resolver ?? Services.GetService<IBpmnDecisionResolver>()) is not null
        && (IntegrationContext?.Navigator ?? Services.GetService<IBpmnDecisionNavigator>()) is not null;

    private bool HasBinding => !string.IsNullOrWhiteSpace(_binding?.DecisionReference);

    private bool HasStatus => _statusKey is not null || !HasBinding || !CanNavigate;

    private string StatusText => _statusKey is null ? "" : string.IsNullOrWhiteSpace(_statusDetail)
        ? Text(_statusKey)
        : $"{Text(_statusKey)} {_statusDetail}";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (EditorSession is null)
        {
            throw new InvalidOperationException(
                $"{nameof(BpmnDecisionOpen)} must be rendered inside a {nameof(BpmnEditorScope)}.");
        }

        if (!ReferenceEquals(_attachedSession, EditorSession))
        {
            if (_attachedSession is not null)
            {
                _attachedSession.StateChanged -= HandleStateChanged;
            }

            _operations?.Dispose();
            _attachedSession = EditorSession;
            _operations = new(EditorSession, IntegrationContext);
            _operations.Invalidated += HandleInvalidated;
            _attachedSession.StateChanged += HandleStateChanged;
            ClearStatus();
        }
        else
        {
            _operations?.UpdateContext(IntegrationContext);
        }

        var source = (ProfileId, ExpectedElementId);
        if (_source is { } previous && previous != source)
        {
            _operations?.Invalidate();
            ClearStatus();
        }

        _source = source;
        RefreshBinding();
        PreferCurrentDisabledReason();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        if (_attachedSession is not null)
        {
            _attachedSession.StateChanged -= HandleStateChanged;
        }

        _operations?.Dispose();
        _operations = null;
    }

    private string Text(string key) => Localizer[key];

    private void RefreshBinding()
    {
        _binding = null;
        _hasTask = false;
        if (_operations?.Capture(ExpectedElementId) is not { } request
            || BpmnDecisionUiAccess.FindTask(request) is not { } task)
        {
            return;
        }

        _hasTask = true;
        var adapter = BpmnDecisionUiAccess.FindAdapter(EditorSession, ProfileId);
        if (adapter is null)
        {
            SetStatus("Decision.Unavailable", isError: true);
            return;
        }

        try
        {
            _binding = adapter.Read(task);
            if (!string.Equals(_binding.ProfileId, ProfileId, StringComparison.Ordinal))
            {
                _binding = null;
                SetStatus("Decision.InvalidDraft", isError: true);
            }
        }
        catch (Exception exception)
        {
            LogException(exception);
            SetStatus("Decision.Error", isError: true);
        }
    }

    private async Task OpenAsync()
    {
        if (_busy || !CanNavigate || !HasBinding
            || _operations is not { } operations || string.IsNullOrWhiteSpace(ProfileId))
        {
            return;
        }

        var operation = operations.Begin(ExpectedElementId);
        if (operation is null)
        {
            SetStatus("Decision.Stale", isError: true);
            return;
        }

        _busy = true;
        SetStatus("Decision.Resolving");
        try
        {
            var adapter = BpmnDecisionUiAccess.FindAdapter(EditorSession, ProfileId);
            var task = BpmnDecisionUiAccess.FindTask(operation.Request);
            var resolver = IntegrationContext?.Resolver ?? Services.GetService<IBpmnDecisionResolver>();
            var navigator = IntegrationContext?.Navigator ?? Services.GetService<IBpmnDecisionNavigator>();
            if (adapter is null || task is null || resolver is null || navigator is null)
            {
                SetStatus("Decision.Unavailable", isError: true);
                return;
            }

            var binding = adapter.Read(task);
            if (!string.Equals(binding.ProfileId, ProfileId, StringComparison.Ordinal))
            {
                SetStatus("Decision.InvalidDraft", isError: true);
                return;
            }

            var decisionId = binding.DecisionReference;
            if (string.IsNullOrWhiteSpace(decisionId))
            {
                SetStatus("Decision.NoBinding");
                return;
            }

            var service = new BpmnDecisionNavigationService(resolver, navigator);
            var result = await service.OpenAsync(operation.Request,
                new BpmnDecisionLookup(ProfileId, decisionId, Binding: binding), operation.Token).ConfigureAwait(true);
            if (!operations.IsCurrent(operation))
            {
                return;
            }

            if (result.Status == BpmnDecisionNavigationStatus.Opened)
            {
                SetStatus("Decision.Opened");
            }
            else if (result.Status == BpmnDecisionNavigationStatus.Stale)
            {
                SetStatus("Decision.Stale", isError: true);
            }
            else
            {
                SetLookupStatus(result.Resolution?.Status ?? BpmnDecisionLookupStatus.Unavailable,
                    result.Resolution?.Detail);
            }
        }
        catch (OperationCanceledException) when (operation.Token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (operations.IsCurrent(operation))
            {
                LogException(exception);
                SetStatus("Decision.Error", isError: true);
            }
        }
        finally
        {
            if (operations.IsCurrent(operation))
            {
                _busy = false;
            }

            operations.Finish(operation);
        }
    }

    private void HandleStateChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _ = InvokeAsync(() =>
        {
            if (!_disposed)
            {
                RefreshBinding();
                PreferCurrentDisabledReason();
                StateHasChanged();
            }
        });
    }

    private void PreferCurrentDisabledReason()
    {
        if (_statusKey == "Decision.Stale" && (!HasBinding || !CanNavigate))
        {
            ClearStatus();
        }
    }

    private void HandleInvalidated()
    {
        if (_disposed)
        {
            return;
        }

        var wasBusy = _busy;
        _busy = false;
        if (wasBusy)
        {
            SetStatus("Decision.Stale", isError: true);
        }
        else
        {
            ClearStatus();
        }

        _ = InvokeAsync(StateHasChanged);
    }

    private void SetLookupStatus(BpmnDecisionLookupStatus status, string? detail) =>
        SetStatus(status switch
        {
            BpmnDecisionLookupStatus.Missing => "Decision.Missing",
            BpmnDecisionLookupStatus.Ambiguous => "Decision.Ambiguous",
            BpmnDecisionLookupStatus.Forbidden => "Decision.Forbidden",
            _ => "Decision.Unavailable",
        }, detail, status != BpmnDecisionLookupStatus.Missing);

    private void SetStatus(string key, string? detail = null, bool isError = false)
    {
        _statusKey = key;
        _statusDetail = detail;
        _statusIsError = isError;
    }

    private void ClearStatus()
    {
        _statusKey = null;
        _statusDetail = null;
        _statusIsError = false;
    }

    private void LogException(Exception exception)
    {
        if (Services.GetService<ILogger<BpmnDecisionOpen>>() is { } logger)
        {
            LogOperationFailure(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "BPMN decision navigation failed.")]
    private static partial void LogOperationFailure(ILogger logger, Exception exception);
}
