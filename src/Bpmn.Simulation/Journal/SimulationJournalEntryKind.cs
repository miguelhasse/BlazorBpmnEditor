using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation.Journal;

/// <summary>What a journal entry records.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationJournalEntryKind>))]
public enum SimulationJournalEntryKind
{
    /// <summary>The Process instance started at a start event.</summary>
    ProcessStarted,

    /// <summary>Every token of the Process instance reached an end.</summary>
    ProcessCompleted,

    /// <summary>A Terminate End Event ended the Process instance.</summary>
    ProcessTerminated,

    /// <summary>The Process instance stopped on a fault; <c>Detail</c> holds the diagnostic code.</summary>
    ProcessFaulted,

    /// <summary>The host cancelled the Process instance.</summary>
    ProcessCancelled,

    /// <summary>An execution scope began.</summary>
    ScopeStarted,

    /// <summary>An execution scope ran out of tokens and completed.</summary>
    ScopeCompleted,

    /// <summary>An execution scope was cancelled by interruption, termination or the host.</summary>
    ScopeCancelled,

    /// <summary>A token was created.</summary>
    TokenCreated,

    /// <summary>A token travelled a Sequence Flow to its target node.</summary>
    TokenMoved,

    /// <summary>A token entered its node.</summary>
    TokenArrived,

    /// <summary>A token was consumed by an end, a join, or a cancellation.</summary>
    TokenConsumed,

    /// <summary>A token began waiting at a join.</summary>
    TokenWaitingAtJoin,

    /// <summary>An activity instance began.</summary>
    ActivityActivated,

    /// <summary>An activity instance began waiting on the host.</summary>
    ActivityWaiting,

    /// <summary>An activity instance completed.</summary>
    ActivityCompleted,

    /// <summary>An activity instance was cancelled.</summary>
    ActivityCancelled,

    /// <summary>An activity instance failed with an error.</summary>
    ActivityFailed,

    /// <summary>A loop or multi-instance iteration began; <c>Detail</c> holds the iteration index.</summary>
    LoopIterationStarted,

    /// <summary>A gateway or conditional activity needs the host to choose flows.</summary>
    DecisionRequired,

    /// <summary>Outgoing flows were chosen; <c>Detail</c> names who chose them.</summary>
    FlowsSelected,

    /// <summary>A joining gateway's synchronization condition held and it fired.</summary>
    JoinFired,

    /// <summary>Variables were written.</summary>
    VariablesChanged,

    /// <summary>An event subscription opened.</summary>
    SubscriptionOpened,

    /// <summary>An event subscription closed without firing.</summary>
    SubscriptionClosed,

    /// <summary>An event subscription fired.</summary>
    EventDelivered,

    /// <summary>A Message was thrown by an event or Send Task. Message Flows are not routed.</summary>
    MessageThrown,

    /// <summary>A Signal was broadcast.</summary>
    SignalBroadcast,

    /// <summary>An error was thrown.</summary>
    ErrorThrown,

    /// <summary>A Boundary Event caught an error.</summary>
    ErrorCaught,

    /// <summary>An escalation was thrown.</summary>
    EscalationThrown,

    /// <summary>A Boundary Event caught an escalation.</summary>
    EscalationCaught,

    /// <summary>An escalation found no catching Boundary Event and had no effect.</summary>
    EscalationUnhandled,

    /// <summary>The virtual clock moved.</summary>
    TimeAdvanced,

    /// <summary>A Script Task completed without its script being executed.</summary>
    ScriptSkipped,
}
