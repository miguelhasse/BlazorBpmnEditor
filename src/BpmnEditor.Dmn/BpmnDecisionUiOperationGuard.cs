namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

internal sealed class BpmnDecisionUiOperationGuard : IDisposable
{
    private readonly BpmnEditorSession _session;
    private readonly BpmnDecisionRequestGuard _guard;
    private BpmnDecisionIntegrationContext? _context;
    private BpmnDecisionUiOperation? _operation;
    private bool _disposed;

    public BpmnDecisionUiOperationGuard(BpmnEditorSession session, BpmnDecisionIntegrationContext? context)
    {
        _session = session;
        _context = context;
        _guard = new BpmnDecisionRequestGuard(session, context?.SourceRevision);
        _session.StateChanged += OnStateChanged;
    }

    public event Action? Invalidated;

    public BpmnDecisionRequest? Request { get; private set; }

    public void UpdateContext(BpmnDecisionIntegrationContext? context)
    {
        _guard.SetSourceRevision(context?.SourceRevision);
        if ((_context is null) != (context is null)
            || !string.Equals(_context?.CatalogRevision, context?.CatalogRevision, StringComparison.Ordinal)
            || !ReferenceEquals(_context?.Catalog, context?.Catalog)
            || !ReferenceEquals(_context?.Resolver, context?.Resolver)
            || !ReferenceEquals(_context?.Navigator, context?.Navigator)
            || !ReferenceEquals(_context?.BindingEditor, context?.BindingEditor))
        {
            _guard.Invalidate();
        }

        _context = context;
        CheckCurrent();
    }

    public BpmnDecisionUiOperation? Begin(string? elementId = null)
    {
        Cancel();
        var request = Capture(elementId);
        if (request is null)
        {
            return null;
        }

        _operation = new BpmnDecisionUiOperation(request);
        return _operation;
    }

    public BpmnDecisionRequest? Capture(string? elementId = null)
    {
        var request = _guard.Capture();
        Request = request is not null && (elementId is null || request.ElementId == elementId)
            ? request
            : null;
        return Request;
    }

    public void Invalidate()
    {
        _guard.Invalidate();
        CheckCurrent();
        Cancel();
    }

    public bool IsCurrent(BpmnDecisionUiOperation operation) =>
        !_disposed && ReferenceEquals(_operation, operation) && !operation.Token.IsCancellationRequested
        && operation.Request.IsCurrent;

    public void Finish(BpmnDecisionUiOperation operation)
    {
        if (ReferenceEquals(_operation, operation))
        {
            _operation = null;
        }

        operation.Dispose();
    }

    public void Cancel()
    {
        var operation = _operation;
        _operation = null;
        operation?.Cancel();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Cancel();
        _session.StateChanged -= OnStateChanged;
        _guard.Dispose();
        Request = null;
    }

    private void OnStateChanged(object? sender, EventArgs args) => CheckCurrent();

    private void CheckCurrent()
    {
        if (Request is null || Request.IsCurrent)
        {
            return;
        }

        Request = null;
        Cancel();
        Invalidated?.Invoke();
    }
}

internal sealed class BpmnDecisionUiOperation(BpmnDecisionRequest request) : IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();

    public BpmnDecisionRequest Request { get; } = request;

    public CancellationToken Token => _cancellation.Token;

    public void Cancel() => _cancellation.Cancel();

    public void Dispose() => _cancellation.Dispose();
}
