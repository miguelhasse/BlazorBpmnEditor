using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>Compiles one Process of a document into an <see cref="ExecutionGraph"/>.</summary>
/// <remarks>
/// Reads the document and never modifies it. Diagram interchange is never consulted: execution
/// depends on semantics alone.
/// </remarks>
internal sealed class ExecutionGraphBuilder
{
    private readonly BpmnDocument _document;
    private readonly List<SimulationDiagnostic> _diagnostics = [];

    private ExecutionGraphBuilder(BpmnDocument document) => _document = document;

    public static (ExecutionGraph? Graph, IReadOnlyList<SimulationDiagnostic> Diagnostics) Build(
        BpmnDocument document,
        string? processId,
        string keyPrefix)
    {
        ArgumentNullException.ThrowIfNull(document);
        var builder = new ExecutionGraphBuilder(document);
        var process = builder.SelectProcess(processId);
        if (process is null)
        {
            return (null, builder._diagnostics);
        }

        var graph = new ExecutionGraph($"{keyPrefix}:{process.Id}", document, process);
        builder.Populate(graph);
        graph.Diagnostics = [.. builder._diagnostics];
        return (graph, builder._diagnostics);
    }

    private BpmnProcess? SelectProcess(string? processId)
    {
        if (processId is not null)
        {
            var match = _document.Processes.FirstOrDefault(p => string.Equals(p.Id, processId, StringComparison.Ordinal));
            if (match is null)
            {
                Error(SimulationDiagnosticCodes.ProcessNotFound, $"The document has no Process '{processId}'.", processId);
            }

            return match;
        }

        var executable = _document.Processes.Where(p => p.IsExecutable == true).ToList();
        if (executable.Count == 1)
        {
            return executable[0];
        }

        if (_document.Processes.Count == 1)
        {
            return _document.Processes[0];
        }

        if (_document.Processes.Count == 0)
        {
            Error(SimulationDiagnosticCodes.ProcessNotFound, "The document declares no Process.");
        }
        else
        {
            Error(
                SimulationDiagnosticCodes.AmbiguousProcess,
                $"The document declares {_document.Processes.Count} Processes; choose one with SimulationOptions.ProcessId.");
        }

        return null;
    }

    private void Populate(ExecutionGraph graph)
    {
        var allNodes = _document.FlowNodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var members = _document.FlowNodes.Where(node => RootOf(node, allNodes) == graph.Process.Id).ToList();

        graph.Containers.Add(graph.Process.Id, new ExecutionContainer(graph.Process.Id));
        foreach (var node in members.Where(node => BpmnNodeTypes.IsContainer(node.Type)))
        {
            graph.Containers.TryAdd(node.Id, new ExecutionContainer(node.Id));
        }

        for (var index = 0; index < members.Count; index++)
        {
            var node = Classify(members[index], index);
            graph.Nodes.TryAdd(node.Id, node);
            if (graph.Containers.TryGetValue(node.ContainerId, out var container))
            {
                container.Nodes.Add(node);
            }
        }

        AddFlows(graph);
        AttachBoundaries(graph);
        LinkEvents(graph);
        CheckEventGateways(graph);
        CheckContainers(graph);
        ComputeInclusiveUpstream(graph);
        ReportIgnoredSemantics(graph);

        foreach (var node in graph.Nodes.Values.Where(node => node.Unsupported is not null).OrderBy(node => node.Order))
        {
            _diagnostics.Add(node.Unsupported!);
        }
    }

    private static string? RootOf(BpmnFlowNode node, Dictionary<string, BpmnFlowNode> nodes)
    {
        var containerId = node.ContainerId;
        for (var depth = 0; depth < 256 && nodes.TryGetValue(containerId, out var parent); depth++)
        {
            containerId = parent.ContainerId;
        }

        return containerId;
    }

    private static ExecutionNode Classify(BpmnFlowNode element, int order)
    {
        var node = new ExecutionNode(element, ExecutionNodeKind.Unsupported, order);
        node.Trigger = SelectTrigger(element);
        var multiple = element.EventDefinitions.Count > 1
            || element.EventDefinition is BpmnEventDefinitionType.Multiple or BpmnEventDefinitionType.ParallelMultiple;
        var trigger = node.TriggerType;

        switch (element.Type)
        {
            case BpmnFlowNodeType.StartEvent:
                node.Kind = ExecutionNodeKind.StartEvent;
                RequireTrigger(node, multiple, trigger is BpmnEventDefinitionType.None or BpmnEventDefinitionType.Message
                    or BpmnEventDefinitionType.Timer or BpmnEventDefinitionType.Signal);
                break;
            case BpmnFlowNodeType.EndEvent:
                node.Kind = ExecutionNodeKind.EndEvent;
                RequireTrigger(node, multiple, trigger is BpmnEventDefinitionType.None or BpmnEventDefinitionType.Terminate
                    or BpmnEventDefinitionType.Error or BpmnEventDefinitionType.Escalation or BpmnEventDefinitionType.Signal
                    or BpmnEventDefinitionType.Message);
                break;
            case BpmnFlowNodeType.IntermediateThrowEvent:
                node.Kind = ExecutionNodeKind.IntermediateThrowEvent;
                RequireTrigger(node, multiple, trigger is BpmnEventDefinitionType.None or BpmnEventDefinitionType.Message
                    or BpmnEventDefinitionType.Signal or BpmnEventDefinitionType.Escalation or BpmnEventDefinitionType.Link);
                break;
            case BpmnFlowNodeType.IntermediateCatchEvent:
                node.Kind = ExecutionNodeKind.IntermediateCatchEvent;
                RequireTrigger(node, multiple, trigger is BpmnEventDefinitionType.Message or BpmnEventDefinitionType.Signal
                    or BpmnEventDefinitionType.Timer or BpmnEventDefinitionType.Link);
                break;
            case BpmnFlowNodeType.BoundaryEvent:
                node.Kind = ExecutionNodeKind.BoundaryEvent;
                RequireTrigger(node, multiple, trigger is BpmnEventDefinitionType.Message or BpmnEventDefinitionType.Signal
                    or BpmnEventDefinitionType.Timer or BpmnEventDefinitionType.Error or BpmnEventDefinitionType.Escalation);
                break;
            case BpmnFlowNodeType.Task or BpmnFlowNodeType.UserTask or BpmnFlowNodeType.ServiceTask or BpmnFlowNodeType.ScriptTask
                or BpmnFlowNodeType.ManualTask or BpmnFlowNodeType.BusinessRuleTask or BpmnFlowNodeType.SendTask
                or BpmnFlowNodeType.ReceiveTask:
                node.Kind = ExecutionNodeKind.Task;
                break;
            case BpmnFlowNodeType.SubProcess:
                node.Kind = ExecutionNodeKind.SubProcess;
                break;
            case BpmnFlowNodeType.CallActivity:
                node.Kind = ExecutionNodeKind.CallActivity;
                if (string.IsNullOrWhiteSpace(element.CalledElementRef))
                {
                    node.Unsupported = Warning(
                        SimulationDiagnosticCodes.CallTargetUnresolved,
                        $"Call Activity '{element.Id}' declares no calledElement.",
                        element.Id);
                }

                break;
            case BpmnFlowNodeType.ExclusiveGateway:
                node.Kind = ExecutionNodeKind.ExclusiveGateway;
                break;
            case BpmnFlowNodeType.InclusiveGateway:
                node.Kind = ExecutionNodeKind.InclusiveGateway;
                break;
            case BpmnFlowNodeType.ParallelGateway:
                node.Kind = ExecutionNodeKind.ParallelGateway;
                break;
            case BpmnFlowNodeType.EventBasedGateway:
                node.Kind = ExecutionNodeKind.EventBasedGateway;
                if (element.Instantiate)
                {
                    node.Unsupported = Warning(
                        SimulationDiagnosticCodes.UnsupportedElement,
                        $"Instantiating Event-Based Gateway '{element.Id}' is not simulated.",
                        element.Id);
                }

                break;
            default:
                node.Unsupported = Warning(
                    SimulationDiagnosticCodes.UnsupportedElement,
                    $"{element.Type} '{element.Id}' is not simulated.",
                    element.Id);
                break;
        }

        if (node.Unsupported is null && BpmnNodeTypes.IsActivity(element.Type))
        {
            node.Unsupported = CheckActivity(element);
        }

        return node;
    }

    private static BpmnEventDefinition? SelectTrigger(BpmnFlowNode element)
    {
        if (element.EventDefinitions.Count == 1)
        {
            return element.EventDefinitions[0];
        }

        return element.EventDefinitions.Count == 0 && element.EventDefinition != BpmnEventDefinitionType.None
            ? new BpmnEventDefinition(element.EventDefinition)
            : null;
    }

    private static void RequireTrigger(ExecutionNode node, bool multiple, bool supported)
    {
        var element = node.Element;
        if (multiple)
        {
            node.Unsupported = Warning(
                SimulationDiagnosticCodes.UnsupportedEventDefinition,
                $"Event '{element.Id}' declares several triggers; Multiple and Parallel Multiple events are not simulated.",
                element.Id);
        }
        else if (node.TriggerType == BpmnEventDefinitionType.Compensation)
        {
            node.Unsupported = Warning(
                SimulationDiagnosticCodes.UnsupportedCompensation,
                $"Compensation event '{element.Id}' is not simulated.",
                element.Id);
        }
        else if (!supported)
        {
            node.Unsupported = Warning(
                SimulationDiagnosticCodes.UnsupportedEventDefinition,
                $"A {node.TriggerType} trigger on {element.Type} '{element.Id}' is not simulated.",
                element.Id);
        }
        else if (node.TriggerType == BpmnEventDefinitionType.Timer
            && string.Equals(node.Trigger?.ExpressionKind, "timeCycle", StringComparison.Ordinal))
        {
            node.Unsupported = Warning(
                SimulationDiagnosticCodes.UnsupportedTimer,
                $"Timer cycle on '{element.Id}' is not simulated; use timeDuration or timeDate.",
                element.Id);
        }
    }

    private static SimulationDiagnostic? CheckActivity(BpmnFlowNode element)
    {
        if (element.IsForCompensation)
        {
            return Warning(
                SimulationDiagnosticCodes.UnsupportedCompensation,
                $"Compensation handler '{element.Id}' is never executed.",
                element.Id);
        }

        switch (element.LoopCharacteristics)
        {
            case BpmnLoopCharacteristics.Standard when element.StandardLoop is not { LoopCondition: not null } and not { LoopMaximum: not null }:
                return Warning(
                    SimulationDiagnosticCodes.UnsupportedLoop,
                    $"Standard loop on '{element.Id}' declares neither a loop condition nor a loop maximum.",
                    element.Id);
            case BpmnLoopCharacteristics.MultiInstanceParallel or BpmnLoopCharacteristics.MultiInstanceSequential:
                var details = element.MultiInstanceLoop;
                if (details is null || (details.LoopCardinality is null && details.LoopDataInputRef is null))
                {
                    return Warning(
                        SimulationDiagnosticCodes.UnsupportedLoop,
                        $"Multi-instance activity '{element.Id}' declares neither a loop cardinality nor a loop data input.",
                        element.Id);
                }

                if (details.ComplexBehaviorDefinitions is { Count: > 0 } || string.Equals(details.Behavior, "Complex", StringComparison.Ordinal))
                {
                    return Warning(
                        SimulationDiagnosticCodes.UnsupportedLoop,
                        $"Complex multi-instance behavior on '{element.Id}' is not simulated.",
                        element.Id);
                }

                return null;
            default:
                return null;
        }
    }

    private void AddFlows(ExecutionGraph graph)
    {
        foreach (var flow in _document.SequenceFlows)
        {
            if (!graph.Containers.ContainsKey(flow.ContainerId))
            {
                continue;
            }

            if (!graph.Nodes.TryGetValue(flow.SourceRef, out var source) || !graph.Nodes.TryGetValue(flow.TargetRef, out var target))
            {
                Error(
                    SimulationDiagnosticCodes.InvalidReference,
                    $"Sequence Flow '{flow.Id}' connects '{flow.SourceRef}' to '{flow.TargetRef}', which are not both flow nodes of Process '{graph.Process.Id}'.",
                    flow.Id);
                continue;
            }

            if (!string.Equals(source.ContainerId, target.ContainerId, StringComparison.Ordinal))
            {
                Error(
                    SimulationDiagnosticCodes.FlowCrossesContainer,
                    $"Sequence Flow '{flow.Id}' crosses from container '{source.ContainerId}' to '{target.ContainerId}'.",
                    flow.Id);
                continue;
            }

            var isDefault = flow.IsDefault || string.Equals(source.Element.DefaultFlowRef, flow.Id, StringComparison.Ordinal);
            var compiled = new ExecutionFlow(flow, source, target, isDefault);
            if (graph.Flows.TryAdd(flow.Id, compiled))
            {
                source.Outgoing.Add(compiled);
                target.Incoming.Add(compiled);
            }
        }
    }

    private void AttachBoundaries(ExecutionGraph graph)
    {
        foreach (var boundary in graph.Nodes.Values.Where(node => node.Element.Type == BpmnFlowNodeType.BoundaryEvent).OrderBy(node => node.Order))
        {
            if (boundary.Element.AttachedToRef is { } hostId && graph.Nodes.TryGetValue(hostId, out var host)
                && BpmnNodeTypes.IsActivity(host.Element.Type)
                && string.Equals(host.ContainerId, boundary.ContainerId, StringComparison.Ordinal))
            {
                boundary.AttachedTo = host;
                host.Boundaries.Add(boundary);
                continue;
            }

            Error(
                SimulationDiagnosticCodes.BoundaryHostMissing,
                $"Boundary Event '{boundary.Id}' is not attached to an Activity of its container.",
                boundary.Id);
        }
    }

    private void LinkEvents(ExecutionGraph graph)
    {
        foreach (var thrower in graph.Nodes.Values.Where(node => node.Kind == ExecutionNodeKind.IntermediateThrowEvent
            && node.TriggerType == BpmnEventDefinitionType.Link).OrderBy(node => node.Order))
        {
            var name = thrower.Trigger?.Name ?? thrower.Element.Name;
            thrower.LinkTarget = graph.Containers[thrower.ContainerId].Nodes.FirstOrDefault(node =>
                node.Kind == ExecutionNodeKind.IntermediateCatchEvent
                && node.TriggerType == BpmnEventDefinitionType.Link
                && string.Equals(node.Trigger?.Name ?? node.Element.Name, name, StringComparison.Ordinal));
            if (thrower.LinkTarget is null)
            {
                Error(
                    SimulationDiagnosticCodes.LinkTargetMissing,
                    $"Link throw event '{thrower.Id}' has no Link catch event named '{name}' in its container.",
                    thrower.Id);
            }
        }
    }

    private static void CheckEventGateways(ExecutionGraph graph)
    {
        foreach (var gateway in graph.Nodes.Values.Where(node => node.Kind == ExecutionNodeKind.EventBasedGateway && node.Unsupported is null))
        {
            var invalid = gateway.Outgoing.FirstOrDefault(flow => !IsEventGatewayTarget(flow.Target));
            if (invalid is not null)
            {
                gateway.Unsupported = Warning(
                    SimulationDiagnosticCodes.UnsupportedElement,
                    $"Event-Based Gateway '{gateway.Id}' leads to '{invalid.Target.Id}', which is not a Message, Signal or Timer catch event or a Receive Task.",
                    gateway.Id);
            }
        }
    }

    private static bool IsEventGatewayTarget(ExecutionNode target) => target.Unsupported is null
        && ((target.Kind == ExecutionNodeKind.IntermediateCatchEvent
            && target.TriggerType is BpmnEventDefinitionType.Message or BpmnEventDefinitionType.Signal or BpmnEventDefinitionType.Timer)
        || target.Element.Type == BpmnFlowNodeType.ReceiveTask);

    private void CheckContainers(ExecutionGraph graph)
    {
        foreach (var container in graph.Containers.Values)
        {
            foreach (var start in container.Nodes.Where(node => node.Kind == ExecutionNodeKind.StartEvent).OrderBy(node => node.Order))
            {
                container.Starts.Add(start);
                if (start.TriggerType == BpmnEventDefinitionType.None && start.Unsupported is null)
                {
                    container.NoneStarts.Add(start);
                }
            }

            var eventSubProcess = container.Nodes.FirstOrDefault(node => node.Element.Type == BpmnFlowNodeType.EventSubProcess);
            if (eventSubProcess is not null)
            {
                container.Unsupported = Warning(
                    SimulationDiagnosticCodes.UnsupportedElement,
                    $"Event Sub-Process '{eventSubProcess.Id}' is not simulated, so its enclosing scope cannot run.",
                    eventSubProcess.Id);
                _diagnostics.Add(container.Unsupported);
            }
        }

        if (graph.RootContainer.Starts.Count == 0)
        {
            Error(SimulationDiagnosticCodes.NoStartEvent, $"Process '{graph.Process.Id}' has no start event.", graph.Process.Id);
        }

        foreach (var subProcess in graph.Nodes.Values.Where(node => node.Kind == ExecutionNodeKind.SubProcess && node.Unsupported is null))
        {
            var starts = graph.Containers[subProcess.Id].NoneStarts.Count;
            if (starts != 1)
            {
                subProcess.Unsupported = Warning(
                    starts == 0 ? SimulationDiagnosticCodes.NoStartEvent : SimulationDiagnosticCodes.AmbiguousStartEvent,
                    $"Sub-Process '{subProcess.Id}' must have exactly one none start event to be simulated; it has {starts}.",
                    subProcess.Id);
            }
        }
    }

    private static void ComputeInclusiveUpstream(ExecutionGraph graph)
    {
        foreach (var join in graph.Nodes.Values.Where(node => node.Kind == ExecutionNodeKind.InclusiveGateway && node.IsJoin))
        {
            var upstream = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<ExecutionNode>(join.Incoming.Select(flow => flow.Source));
            while (pending.TryPop(out var node))
            {
                if (node == join || !upstream.Add(node.Id))
                {
                    continue;
                }

                foreach (var flow in node.Incoming)
                {
                    pending.Push(flow.Source);
                }

                if (node.AttachedTo is { } host)
                {
                    pending.Push(host);
                }

                if (node.Kind == ExecutionNodeKind.IntermediateCatchEvent && node.TriggerType == BpmnEventDefinitionType.Link)
                {
                    foreach (var thrower in graph.Nodes.Values.Where(candidate => candidate.LinkTarget == node))
                    {
                        pending.Push(thrower);
                    }
                }
            }

            join.Upstream = upstream;
        }
    }

    private void ReportIgnoredSemantics(ExecutionGraph graph)
    {
        foreach (var script in graph.Nodes.Values.Where(node => node.Element.Type == BpmnFlowNodeType.ScriptTask).OrderBy(node => node.Order))
        {
            _diagnostics.Add(new SimulationDiagnostic(
                SimulationDiagnosticCodes.ScriptNotExecuted,
                SimulationDiagnosticSeverity.Info,
                $"The script of '{script.Id}' is never executed; the activity handler decides its outcome.",
                script.Id));
        }

        var associations = _document.DataAssociations.Count(association => graph.Containers.ContainsKey(association.ContainerId));
        if (associations > 0)
        {
            _diagnostics.Add(new SimulationDiagnostic(
                SimulationDiagnosticCodes.DataAssociationsIgnored,
                SimulationDiagnosticSeverity.Info,
                $"{associations} data association(s) are not evaluated; variables change only through outcomes, messages and commands.",
                graph.Process.Id));
        }

        var participants = _document.Collaboration?.Participants
            .Where(participant => string.Equals(participant.ProcessRef, graph.Process.Id, StringComparison.Ordinal))
            .Select(participant => participant.Id)
            .ToHashSet(StringComparer.Ordinal) ?? [];
        var messageFlows = _document.MessageFlows.Count(flow => graph.Nodes.ContainsKey(flow.SourceRef)
            || graph.Nodes.ContainsKey(flow.TargetRef) || participants.Contains(flow.SourceRef) || participants.Contains(flow.TargetRef));
        if (messageFlows > 0)
        {
            _diagnostics.Add(new SimulationDiagnostic(
                SimulationDiagnosticCodes.MessageFlowsNotRouted,
                SimulationDiagnosticSeverity.Info,
                $"{messageFlows} Message Flow(s) are not routed; publish incoming messages from the host.",
                graph.Process.Id));
        }
    }

    private void Error(string code, string message, string? elementId = null) =>
        _diagnostics.Add(new SimulationDiagnostic(code, SimulationDiagnosticSeverity.Error, message, elementId));

    private static SimulationDiagnostic Warning(string code, string message, string elementId) =>
        new(code, SimulationDiagnosticSeverity.Warning, message, elementId);
}
