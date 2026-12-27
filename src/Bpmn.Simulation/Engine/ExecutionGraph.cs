using System.Collections.Immutable;

using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>A compiled Process: the read-only execution structure the engine walks.</summary>
internal sealed class ExecutionGraph(string key, BpmnDocument document, BpmnProcess process)
{
    public string Key { get; } = key;

    public BpmnDocument Document { get; } = document;

    public BpmnProcess Process { get; } = process;

    public Dictionary<string, ExecutionNode> Nodes { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, ExecutionFlow> Flows { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, ExecutionContainer> Containers { get; } = new(StringComparer.Ordinal);

    public ImmutableArray<SimulationDiagnostic> Diagnostics { get; set; } = [];

    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == SimulationDiagnosticSeverity.Error);

    public ExecutionContainer RootContainer => Containers[Process.Id];

    public ExecutionNode Node(string id) => Nodes[id];

    /// <summary>The name of a Message, Signal, Error or Escalation definition, when it declares one.</summary>
    public string? DefinitionName(string? reference) => reference is null
        ? null
        : Document.Find(reference) switch
        {
            BpmnMessage message => message.Name,
            BpmnSignal signal => signal.Name,
            BpmnError error => error.Name,
            BpmnEscalation escalation => escalation.Name,
            _ => null,
        };

    /// <summary>The code of an Error or Escalation definition, when it declares one.</summary>
    public string? DefinitionCode(string? reference) => reference is null
        ? null
        : Document.Find(reference) switch
        {
            BpmnError error => error.ErrorCode,
            BpmnEscalation escalation => escalation.EscalationCode,
            _ => null,
        };
}
