namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>A profile-specific runtime decision reference, not a document location.</summary>
public abstract record BpmnDecisionBinding
{
    /// <summary>The adapter's stable profile identifier.</summary>
    public abstract string ProfileId { get; }

    /// <summary>The persisted decision reference, which may be an engine expression.</summary>
    public abstract string? DecisionReference { get; }

    /// <summary>Whether the decision reference is evaluated dynamically by the engine.</summary>
    public abstract bool IsDynamicReference { get; }
}
