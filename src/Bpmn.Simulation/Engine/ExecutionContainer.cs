namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>The flow nodes owned by one Process or Sub-Process.</summary>
internal sealed class ExecutionContainer(string id)
{
    public string Id { get; } = id;

    public List<ExecutionNode> Nodes { get; } = [];

    /// <summary>Start events with no trigger, in document order.</summary>
    public List<ExecutionNode> NoneStarts { get; } = [];

    /// <summary>Every start event, in document order.</summary>
    public List<ExecutionNode> Starts { get; } = [];

    /// <summary>A construct that makes every instance of this container unsupported, such as an Event Sub-Process.</summary>
    public SimulationDiagnostic? Unsupported { get; set; }
}
