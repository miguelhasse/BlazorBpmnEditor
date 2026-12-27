namespace Hasseware.Bpmn.Simulation;

/// <summary>Stable codes for <see cref="SimulationDiagnostic"/>.</summary>
/// <remarks>
/// Codes below 100 are structural defects that prevent a start. Codes 100–199 name BPMN
/// constructs the engine refuses to approximate. Codes 200–299 are runtime faults, 300–399 are
/// execution limits and 400–499 are rejected commands.
/// </remarks>
public static class SimulationDiagnosticCodes
{
    /// <summary>The requested Process does not exist in the document.</summary>
    public const string ProcessNotFound = "SIM001";

    /// <summary>The document declares several Processes and none was chosen.</summary>
    public const string AmbiguousProcess = "SIM002";

    /// <summary>The Process or Sub-Process has no start event the engine can begin at.</summary>
    public const string NoStartEvent = "SIM003";

    /// <summary>Several start events qualify and none was chosen.</summary>
    public const string AmbiguousStartEvent = "SIM004";

    /// <summary>A Sequence Flow references a flow node that does not exist.</summary>
    public const string InvalidReference = "SIM005";

    /// <summary>A Sequence Flow connects nodes owned by different containers.</summary>
    public const string FlowCrossesContainer = "SIM006";

    /// <summary>A Boundary Event is not attached to an Activity of the same container.</summary>
    public const string BoundaryHostMissing = "SIM007";

    /// <summary>A Link throw event has no matching Link catch event in its container.</summary>
    public const string LinkTargetMissing = "SIM008";

    /// <summary>An element type the engine does not execute.</summary>
    public const string UnsupportedElement = "SIM100";

    /// <summary>An event trigger the engine does not execute in this position.</summary>
    public const string UnsupportedEventDefinition = "SIM101";

    /// <summary>A timer expression the engine cannot resolve to a virtual due time.</summary>
    public const string UnsupportedTimer = "SIM102";

    /// <summary>Data associations are recorded in the model but never evaluated.</summary>
    public const string DataAssociationsIgnored = "SIM103";

    /// <summary>Script Task scripts are never executed; the activity handler decides the outcome.</summary>
    public const string ScriptNotExecuted = "SIM104";

    /// <summary>Message Flows are not routed between Pools; messages must be published by the host.</summary>
    public const string MessageFlowsNotRouted = "SIM105";

    /// <summary>A Call Activity target could not be resolved to a Process.</summary>
    public const string CallTargetUnresolved = "SIM106";

    /// <summary>Compensation is not executed.</summary>
    public const string UnsupportedCompensation = "SIM107";

    /// <summary>Loop or multi-instance characteristics the engine cannot evaluate.</summary>
    public const string UnsupportedLoop = "SIM108";

    /// <summary>A gateway or activity found no outgoing Sequence Flow to take.</summary>
    public const string NoOutgoingFlow = "SIM200";

    /// <summary>An error was thrown and no Boundary Event caught it.</summary>
    public const string UncaughtError = "SIM201";

    /// <summary>A gateway decision named flows that were not candidates.</summary>
    public const string InvalidDecision = "SIM202";

    /// <summary>An expression the engine needed a value for could not be evaluated.</summary>
    public const string ExpressionUnresolved = "SIM203";

    /// <summary>A host-provided service threw or returned an invalid result.</summary>
    public const string HostFailure = "SIM204";

    /// <summary>The configured transition limit was reached.</summary>
    public const string TransitionLimit = "SIM300";

    /// <summary>The configured live-token limit was reached.</summary>
    public const string TokenLimit = "SIM301";

    /// <summary>The configured scope nesting limit was reached.</summary>
    public const string ScopeDepthLimit = "SIM302";

    /// <summary>The configured multi-instance or loop iteration limit was reached.</summary>
    public const string IterationLimit = "SIM303";

    /// <summary>The command does not apply to the session's current state.</summary>
    public const string CommandRejected = "SIM400";

    /// <summary>A published message matched no open subscription.</summary>
    public const string UnmatchedMessage = "SIM401";

    /// <summary>A command referenced a token, activity or event that does not exist.</summary>
    public const string UnknownTarget = "SIM402";
}
