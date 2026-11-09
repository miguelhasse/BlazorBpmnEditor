using Hasseware.AspNetCore.Components.Bpmn.Editing;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Outcome of a guarded binding edit.</summary>
public enum BpmnDecisionEditStatus
{
    /// <summary>The compound command was applied as one history step.</summary>
    Applied,

    /// <summary>No values changed and no history entry was added.</summary>
    NoChange,

    /// <summary>The selected profile or binding failed validation.</summary>
    Invalid,

    /// <summary>The document, selection, host revision or request lifetime changed.</summary>
    Stale,

    /// <summary>The BPMN editor is read-only.</summary>
    ReadOnly,

    /// <summary>The BPMN editor rejected the atomic command.</summary>
    Rejected,
}

/// <summary>The outcome and diagnostics of a guarded BPMN decision edit.</summary>
/// <param name="Status">The edit outcome.</param>
/// <param name="Diagnostics">Profile-level diagnostics.</param>
/// <param name="EditResult">The underlying BPMN result, when a command was attempted.</param>
public sealed record BpmnDecisionEditResult(
    BpmnDecisionEditStatus Status,
    IReadOnlyList<BpmnDecisionDiagnostic> Diagnostics,
    BpmnEditResult? EditResult = null);
