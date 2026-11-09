namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>A catalog search response; multiple items are normal for a search.</summary>
public sealed class BpmnDecisionCatalogResult
{
    private BpmnDecisionCatalogResult(
        BpmnDecisionLookupStatus status,
        IReadOnlyList<BpmnDecisionReference> decisions,
        string? detail)
    {
        Status = status;
        Decisions = decisions;
        Detail = detail;
    }

    /// <summary>The explicit search outcome.</summary>
    public BpmnDecisionLookupStatus Status { get; }

    /// <summary>Authorized matching decisions.</summary>
    public IReadOnlyList<BpmnDecisionReference> Decisions { get; }

    /// <summary>Optional explanation supplied by the host.</summary>
    public string? Detail { get; }

    /// <summary>Creates a found or missing search response.</summary>
    public static BpmnDecisionCatalogResult FromDecisions(IEnumerable<BpmnDecisionReference> decisions)
    {
        ArgumentNullException.ThrowIfNull(decisions);
        var matches = decisions.ToArray();
        if (matches.Any(decision => decision is null))
        {
            throw new ArgumentException("Decisions cannot contain null.", nameof(decisions));
        }

        return new BpmnDecisionCatalogResult(
            matches.Length == 0 ? BpmnDecisionLookupStatus.Missing : BpmnDecisionLookupStatus.Found,
            Array.AsReadOnly(matches), null);
    }

    /// <summary>Creates a forbidden or unavailable search response.</summary>
    public static BpmnDecisionCatalogResult Failure(BpmnDecisionLookupStatus status, string? detail = null)
    {
        if (status is not (BpmnDecisionLookupStatus.Forbidden or BpmnDecisionLookupStatus.Unavailable))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new BpmnDecisionCatalogResult(status, [], detail);
    }
}
