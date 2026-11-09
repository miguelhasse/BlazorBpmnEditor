namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Explicit outcomes of a host decision lookup.</summary>
public enum BpmnDecisionLookupStatus
{
    /// <summary>A unique decision was resolved, or a search returned results.</summary>
    Found,

    /// <summary>No decision matched.</summary>
    Missing,

    /// <summary>More than one decision matched; no first result was chosen.</summary>
    Ambiguous,

    /// <summary>The caller is not allowed to inspect the requested decision.</summary>
    Forbidden,

    /// <summary>The catalog or the requested resolution is unavailable.</summary>
    Unavailable,
}
