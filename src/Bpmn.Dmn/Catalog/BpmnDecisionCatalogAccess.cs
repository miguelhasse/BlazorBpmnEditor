namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Guards asynchronous host catalog results against editor changes.</summary>
public sealed class BpmnDecisionCatalogAccess
{
    private readonly IBpmnDecisionCatalog _catalog;
    private readonly IBpmnDecisionResolver _resolver;

    /// <summary>Uses the host's catalog and resolver.</summary>
    public BpmnDecisionCatalogAccess(IBpmnDecisionCatalog catalog, IBpmnDecisionResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(resolver);
        _catalog = catalog;
        _resolver = resolver;
    }

    /// <summary>Searches only for a current request; stale results are not exposed.</summary>
    public async Task<BpmnDecisionGuardedResult<BpmnDecisionCatalogResult>> SearchAsync(
        BpmnDecisionRequest request,
        BpmnDecisionCatalogQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();
        if (!request.IsCurrent) return new(request, null);
        var result = await _catalog.SearchAsync(query, cancellationToken).ConfigureAwait(true);
        cancellationToken.ThrowIfCancellationRequested();
        return new(request, result);
    }

    /// <summary>Resolves only for a current request; stale results are not exposed.</summary>
    public async Task<BpmnDecisionGuardedResult<BpmnDecisionResolution>> ResolveAsync(
        BpmnDecisionRequest request,
        BpmnDecisionLookup lookup,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(lookup);
        cancellationToken.ThrowIfCancellationRequested();
        if (!request.IsCurrent) return new(request, null);
        var result = await _resolver.ResolveAsync(lookup, cancellationToken).ConfigureAwait(true);
        cancellationToken.ThrowIfCancellationRequested();
        return new(request, result);
    }
}

/// <summary>A host result that becomes inaccessible if its captured request goes stale.</summary>
/// <typeparam name="T">The catalog response type.</typeparam>
public sealed class BpmnDecisionGuardedResult<T> where T : class
{
    private readonly BpmnDecisionRequest _request;
    private readonly T? _result;

    internal BpmnDecisionGuardedResult(BpmnDecisionRequest request, T? result)
    {
        _request = request;
        _result = result;
    }

    /// <summary>Whether the result was obtained and its editor context remains current.</summary>
    public bool IsCurrent => _result is not null && _request.IsCurrent;

    /// <summary>The host result, or null once the request is stale.</summary>
    public T? Result => IsCurrent ? _result : null;
}
