namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>How the engine executes a flow node.</summary>
internal enum ExecutionNodeKind
{
    StartEvent,
    EndEvent,
    IntermediateCatchEvent,
    IntermediateThrowEvent,
    BoundaryEvent,
    Task,
    SubProcess,
    CallActivity,
    ExclusiveGateway,
    InclusiveGateway,
    ParallelGateway,
    EventBasedGateway,
    Unsupported,
}
