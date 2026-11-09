namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>An immutable in-memory index over decisions already authorized by the host.</summary>
/// <remarks>Not a document store or an authorization service. Construct a scoped index from authorized entries only.</remarks>
public sealed class BpmnDecisionCatalogIndex : IBpmnDecisionCatalog, IBpmnDecisionResolver
{
    private readonly BpmnDecisionReference[] _decisions;

    /// <summary>Snapshots the supplied source decisions.</summary>
    public BpmnDecisionCatalogIndex(IEnumerable<BpmnDecisionReference> decisions)
    {
        ArgumentNullException.ThrowIfNull(decisions);
        _decisions = decisions.ToArray();
        if (_decisions.Any(decision => decision is null))
        {
            throw new ArgumentException("Decisions cannot contain null.", nameof(decisions));
        }
    }

    /// <inheritdoc />
    public Task<BpmnDecisionCatalogResult> SearchAsync(BpmnDecisionCatalogQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();
        var matches = _decisions.Where(decision => MatchesLocation(decision, query.DocumentId, query.ModelNamespace)
            && (string.IsNullOrEmpty(query.SearchText)
                || decision.DecisionId.Contains(query.SearchText, StringComparison.OrdinalIgnoreCase)
                || decision.DisplayName?.Contains(query.SearchText, StringComparison.OrdinalIgnoreCase) == true));
        return Task.FromResult(BpmnDecisionCatalogResult.FromDecisions(matches));
    }

    /// <inheritdoc />
    public Task<BpmnDecisionResolution> ResolveAsync(BpmnDecisionLookup lookup, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        cancellationToken.ThrowIfCancellationRequested();
        if (lookup.Binding is { IsDynamicReference: true })
        {
            return Task.FromResult(BpmnDecisionResolution.Failure(
                BpmnDecisionLookupStatus.Unavailable, "A dynamic engine expression cannot be resolved by this index."));
        }

        var matches = _decisions.Where(decision => MatchesLocation(decision, lookup.DocumentId, lookup.ModelNamespace)
            && string.Equals(decision.DecisionId, lookup.DecisionId, StringComparison.Ordinal));
        return Task.FromResult(BpmnDecisionResolution.FromCandidates(matches));
    }

    private static bool MatchesLocation(BpmnDecisionReference decision, string? documentId, string? modelNamespace) =>
        (documentId is null || string.Equals(decision.DocumentId, documentId, StringComparison.Ordinal))
        && (modelNamespace is null || string.Equals(decision.ModelNamespace, modelNamespace, StringComparison.Ordinal));
}
