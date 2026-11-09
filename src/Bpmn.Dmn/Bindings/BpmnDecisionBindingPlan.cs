using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Outcome of preparing a decision binding without changing the document.</summary>
public enum BpmnDecisionBindingPlanStatus
{
    /// <summary>A single compound command is ready.</summary>
    Ready,

    /// <summary>The requested binding is already present; do not add a history entry.</summary>
    NoChange,

    /// <summary>Validation or profile lookup failed.</summary>
    Invalid,
}

/// <summary>A validated command tied to the exact BPMN document snapshot it was prepared from.</summary>
public sealed class BpmnDecisionBindingPlan
{
    internal BpmnDecisionBindingPlan(
        BpmnDocument sourceDocument,
        string elementId,
        BpmnDecisionBindingPlanStatus status,
        CompoundCommand? command,
        IReadOnlyList<BpmnDecisionDiagnostic> diagnostics)
    {
        SourceDocument = sourceDocument;
        ElementId = elementId;
        Status = status;
        Command = command;
        Diagnostics = diagnostics;
    }

    /// <summary>The exact document snapshot used to validate the command.</summary>
    public BpmnDocument SourceDocument { get; }

    /// <summary>The task the command addresses.</summary>
    public string ElementId { get; }

    /// <summary>Whether a command is ready, unnecessary or invalid.</summary>
    public BpmnDecisionBindingPlanStatus Status { get; }

    /// <summary>The atomic edit, present only for a ready plan.</summary>
    public CompoundCommand? Command { get; }

    /// <summary>Validation errors and non-blocking warnings.</summary>
    public IReadOnlyList<BpmnDecisionDiagnostic> Diagnostics { get; }
}
