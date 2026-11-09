using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Reads, validates and writes one engine's business rule task binding.</summary>
/// <remarks>
/// Register host implementations explicitly. Commands must be extension-value or foreign-attribute
/// setters targeting the supplied task; the bridge validates and groups them before applying them.
/// Adapters must reject conflicting implementation modes rather than deleting other settings, and
/// their setters must encode the supplied binding. Host adapters are trusted integration code.
/// </remarks>
public interface IBpmnDecisionBindingAdapter
{
    /// <summary>The stable, host-selected profile identifier.</summary>
    public string ProfileId { get; }

    /// <summary>An optional descriptor used by the property group seam.</summary>
    public BpmnExtensionSchema? ExtensionSchema { get; }

    /// <summary>Reads the task without changing it, including incomplete or invalid bindings.</summary>
    public BpmnDecisionBinding Read(BpmnFlowNode task);

    /// <summary>Returns a copy referring to the selected decision without changing other fields.</summary>
    public BpmnDecisionBinding WithDecision(BpmnDecisionBinding binding, BpmnDecisionReference decision);

    /// <summary>Reports invalid fields and incompatible existing task implementations.</summary>
    public IReadOnlyList<BpmnDecisionDiagnostic> Validate(BpmnFlowNode task, BpmnDecisionBinding binding);

    /// <summary>Produces setters for changes only, after successful validation.</summary>
    public IReadOnlyList<BpmnEditCommand> CreateCommands(BpmnFlowNode task, BpmnDecisionBinding binding);
}
