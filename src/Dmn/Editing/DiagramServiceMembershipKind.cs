namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>A decision-service member reference kind.</summary>
public enum DiagramServiceMembershipKind
{
    /// <summary>A service output decision.</summary>
    OutputDecision,

    /// <summary>A decision encapsulated by the service.</summary>
    EncapsulatedDecision,

    /// <summary>An input decision.</summary>
    InputDecision,

    /// <summary>An input-data element.</summary>
    InputData,
}
