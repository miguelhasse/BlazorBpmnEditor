namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>The result of resolving one decision, never an arbitrary first match.</summary>
public sealed class BpmnDecisionResolution
{
    private BpmnDecisionResolution(
        BpmnDecisionLookupStatus status,
        IReadOnlyList<BpmnDecisionReference> candidates,
        string? detail)
    {
        Status = status;
        Candidates = candidates;
        Detail = detail;
    }

    /// <summary>The explicit lookup outcome.</summary>
    public BpmnDecisionLookupStatus Status { get; }

    /// <summary>Matching authorized candidates, when the host may disclose them.</summary>
    public IReadOnlyList<BpmnDecisionReference> Candidates { get; }

    /// <summary>The unique decision, only for <see cref="BpmnDecisionLookupStatus.Found"/>.</summary>
    public BpmnDecisionReference? Decision => Status == BpmnDecisionLookupStatus.Found ? Candidates[0] : null;

    /// <summary>Optional explanation supplied by the host.</summary>
    public string? Detail { get; }

    /// <summary>Maps zero, one or multiple authorized candidates to missing, found or ambiguous.</summary>
    public static BpmnDecisionResolution FromCandidates(IEnumerable<BpmnDecisionReference> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var matches = candidates.ToArray();
        if (matches.Any(candidate => candidate is null))
        {
            throw new ArgumentException("Decision candidates cannot contain null.", nameof(candidates));
        }

        var status = matches.Length switch
        {
            0 => BpmnDecisionLookupStatus.Missing,
            1 => BpmnDecisionLookupStatus.Found,
            _ => BpmnDecisionLookupStatus.Ambiguous,
        };
        return new BpmnDecisionResolution(status, Array.AsReadOnly(matches), null);
    }

    /// <summary>Creates a missing, ambiguous, forbidden or unavailable response without candidates.</summary>
    public static BpmnDecisionResolution Failure(BpmnDecisionLookupStatus status, string? detail = null)
    {
        if (status is not (BpmnDecisionLookupStatus.Missing or BpmnDecisionLookupStatus.Ambiguous
            or BpmnDecisionLookupStatus.Forbidden or BpmnDecisionLookupStatus.Unavailable))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new BpmnDecisionResolution(status, [], detail);
    }
}
