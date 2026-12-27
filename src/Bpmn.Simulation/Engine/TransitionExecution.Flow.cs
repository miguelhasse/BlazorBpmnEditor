using System.Collections.Immutable;

using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>Token arrival, departure, flow selection and gateway synchronization.</summary>
internal sealed partial class TransitionExecution
{
    private async ValueTask ArriveAsync(SimulationToken token)
    {
        var node = NodeOf(token);
        Increment(State.NodeActivations, node.Id);
        Record(SimulationJournalEntryKind.TokenArrived, element: node.Id, token: token.Id, scope: token.ScopeId);
        if (node.Unsupported is { } unsupported)
        {
            throw Fault(unsupported);
        }

        switch (node.Kind)
        {
            case ExecutionNodeKind.StartEvent or ExecutionNodeKind.BoundaryEvent:
                Schedule(SimulationWorkKind.Leave, token);
                break;
            case ExecutionNodeKind.EndEvent:
                await EndAsync(token, node).ConfigureAwait(false);
                break;
            case ExecutionNodeKind.IntermediateThrowEvent:
                await ThrowAsync(token, node).ConfigureAwait(false);
                break;
            case ExecutionNodeKind.IntermediateCatchEvent:
                if (node.TriggerType == BpmnEventDefinitionType.Link)
                {
                    Schedule(SimulationWorkKind.Leave, token);
                }
                else
                {
                    SetToken(token with { State = SimulationTokenState.WaitingForEvent });
                    OpenEventSubscription(SimulationSubscriptionKind.CatchEvent, node, token.ScopeId, tokenId: token.Id);
                }

                break;
            case ExecutionNodeKind.ParallelGateway when node.IsJoin:
                WaitAtJoin(token, node);
                if (TryFireParallelJoin(token.ScopeId, node) is { } survivor)
                {
                    FireJoin(survivor);
                }

                break;
            case ExecutionNodeKind.InclusiveGateway when node.IsJoin:
                WaitAtJoin(token, node);
                break;
            case ExecutionNodeKind.ExclusiveGateway or ExecutionNodeKind.InclusiveGateway or ExecutionNodeKind.ParallelGateway:
                Schedule(SimulationWorkKind.Leave, token);
                break;
            case ExecutionNodeKind.EventBasedGateway:
                SetToken(token with { State = SimulationTokenState.WaitingForEvent });
                foreach (var flow in node.Outgoing)
                {
                    OpenEventGatewaySubscription(token, flow);
                }

                break;
            case ExecutionNodeKind.Task or ExecutionNodeKind.SubProcess or ExecutionNodeKind.CallActivity:
                await EnterActivityAsync(token, node, preset: null).ConfigureAwait(false);
                break;
            default:
                throw Fault(SimulationDiagnosticCodes.UnsupportedElement, $"'{node.Id}' cannot be executed.", node.Id);
        }
    }

    private async ValueTask LeaveAsync(SimulationToken token)
    {
        var node = NodeOf(token);
        if (IsLoopIterationToken(token))
        {
            ConsumeToken(token, "iterationCompleted");
            CompleteScopeIfDone(token.ScopeId);
            return;
        }

        if (node.Outgoing.Count == 0)
        {
            ConsumeToken(token, "implicitEnd");
            CompleteScopeIfDone(token.ScopeId);
            return;
        }

        if (node.Kind == ExecutionNodeKind.ParallelGateway)
        {
            MoveAlong(token, node.Outgoing);
            return;
        }

        var kind = node.Kind == ExecutionNodeKind.ExclusiveGateway ? SimulationDecisionKind.Exclusive : SimulationDecisionKind.Inclusive;
        var isGateway = node.Kind is ExecutionNodeKind.ExclusiveGateway or ExecutionNodeKind.InclusiveGateway;
        var alwaysTaken = isGateway ? [] : node.Outgoing.Where(flow => flow.Condition is null && !flow.IsDefault).ToList();
        var candidates = isGateway ? node.Outgoing : node.Outgoing.Where(flow => flow.Condition is not null || flow.IsDefault).ToList();

        if (candidates.Count == 0 || (isGateway && candidates.Count == 1 && candidates[0].Condition is null))
        {
            MoveAlong(token, [.. alwaysTaken, .. candidates]);
            return;
        }

        var graph = GraphOf(token.ScopeId);
        var variables = Visible(token.ScopeId);
        var decision = await Host.DecideAsync(
            new SimulationDecisionContext(
                graph.Document,
                node.Element,
                kind,
                token.Id,
                [.. candidates.Select(Candidate)],
                variables),
            CancellationToken).ConfigureAwait(false);
        if (decision is { } chosen)
        {
            var invalid = ValidateDecision(kind, candidates, chosen);
            if (invalid is not null)
            {
                throw Fault(SimulationDiagnosticCodes.InvalidDecision, $"The decision provider chose an invalid flow set at '{node.Id}': {invalid}", node.Id);
            }

            Select(token, node, [.. alwaysTaken, .. candidates.Where(flow => chosen.Contains(flow.Id))], "provider");
            return;
        }

        var selected = EvaluateConditions(node, kind, candidates, variables);
        if (selected is null)
        {
            var pending = new SimulationPendingDecision(
                kind,
                [.. candidates.Select(flow => flow.Id)],
                [.. alwaysTaken.Select(flow => flow.Id)]);
            SetToken(token with { State = SimulationTokenState.AwaitingDecision, PendingDecision = pending });
            Record(
                SimulationJournalEntryKind.DecisionRequired,
                element: node.Id,
                token: token.Id,
                scope: token.ScopeId,
                flows: pending.CandidateFlowIds);
            return;
        }

        if (alwaysTaken.Count + selected.Count == 0)
        {
            throw Fault(SimulationDiagnosticCodes.NoOutgoingFlow, $"No outgoing Sequence Flow of '{node.Id}' can be taken.", node.Id);
        }

        Select(token, node, [.. alwaysTaken, .. selected], "conditions");
    }

    /// <summary>Evaluates conditions; <see langword="null"/> means the host must decide.</summary>
    private List<ExecutionFlow>? EvaluateConditions(
        ExecutionNode node,
        SimulationDecisionKind kind,
        List<ExecutionFlow> candidates,
        ImmutableSortedDictionary<string, System.Text.Json.JsonElement> variables)
    {
        var selected = new List<ExecutionFlow>();
        var unknown = false;
        foreach (var flow in candidates.Where(flow => !flow.IsDefault))
        {
            bool? value = flow.Condition is null ? null : EvaluateBoolean(flow.Condition, flow.Element.ConditionLanguage, SimulationExpressionPurpose.Condition, flow.Id, variables);
            if (value is null)
            {
                unknown = true;
                if (kind == SimulationDecisionKind.Exclusive)
                {
                    return null;
                }

                continue;
            }

            if (value.Value)
            {
                selected.Add(flow);
                if (kind == SimulationDecisionKind.Exclusive)
                {
                    return selected;
                }
            }
        }

        if (unknown)
        {
            return null;
        }

        if (selected.Count == 0 && candidates.FirstOrDefault(flow => flow.IsDefault) is { } fallback)
        {
            selected.Add(fallback);
        }

        if (selected.Count == 0 && node.Kind is ExecutionNodeKind.ExclusiveGateway or ExecutionNodeKind.InclusiveGateway)
        {
            throw Fault(
                SimulationDiagnosticCodes.NoOutgoingFlow,
                $"No condition of '{node.Id}' holds and it has no default flow.",
                node.Id);
        }

        return selected;
    }

    private bool? EvaluateBoolean(
        string expression,
        string? language,
        SimulationExpressionPurpose purpose,
        string elementId,
        ImmutableSortedDictionary<string, System.Text.Json.JsonElement> variables)
    {
        var result = Host.Evaluate(new SimulationExpressionContext(expression, language, purpose, elementId, variables));
        if (!result.IsKnown)
        {
            return null;
        }

        return result.Value.ValueKind switch
        {
            System.Text.Json.JsonValueKind.True => true,
            System.Text.Json.JsonValueKind.False => false,
            _ => null,
        };
    }

    private void ApplyDecision(SimulationToken token, ImmutableArray<string> flowIds, string source)
    {
        var node = NodeOf(token);
        var pending = token.PendingDecision!;
        var flows = node.Outgoing.Where(flow => pending.AlwaysTakenFlowIds.Contains(flow.Id) || flowIds.Contains(flow.Id)).ToList();
        Select(token, node, flows, source);
    }

    private void Select(SimulationToken token, ExecutionNode node, List<ExecutionFlow> flows, string source)
    {
        var ordered = node.Outgoing.Where(flows.Contains).ToList();
        Record(
            SimulationJournalEntryKind.FlowsSelected,
            element: node.Id,
            token: token.Id,
            scope: token.ScopeId,
            flows: [.. ordered.Select(flow => flow.Id)],
            detail: source);
        MoveAlong(token, ordered);
    }

    private void MoveAlong(SimulationToken token, List<ExecutionFlow> flows)
    {
        for (var index = 0; index < flows.Count; index++)
        {
            var flow = flows[index];
            var moving = index == 0 ? token : CreateToken(token.ScopeId, token.NodeId);
            moving = SetToken(moving with { NodeId = flow.Target.Id, ArrivedVia = flow.Id });
            Increment(State.FlowTraversals, flow.Id);
            Record(SimulationJournalEntryKind.TokenMoved, element: flow.Target.Id, token: moving.Id, scope: moving.ScopeId, flows: [flow.Id]);
            Schedule(SimulationWorkKind.Arrive, moving);
        }
    }

    private void WaitAtJoin(SimulationToken token, ExecutionNode node)
    {
        SetToken(token with { State = SimulationTokenState.WaitingAtJoin });
        Record(SimulationJournalEntryKind.TokenWaitingAtJoin, element: node.Id, token: token.Id, scope: token.ScopeId, flows: token.ArrivedVia is null ? null : [token.ArrivedVia]);
    }

    private SimulationToken? TryFireParallelJoin(long scopeId, ExecutionNode node)
    {
        var waiting = JoinEvaluator.WaitingAt(State.Tokens, scopeId, node.Id);
        return node.Incoming.All(flow => waiting.Any(token => token.ArrivedVia == flow.Id))
            ? waiting.First(token => token.ArrivedVia == node.Incoming[0].Id)
            : null;
    }

    /// <summary>Fires the join a waiting token is at: one token per incoming flow is consumed and one leaves.</summary>
    private void FireJoin(SimulationToken waitingToken)
    {
        var node = NodeOf(waitingToken);
        var waiting = JoinEvaluator.WaitingAt(State.Tokens, waitingToken.ScopeId, node.Id);
        var merged = node.Incoming
            .Select(flow => waiting.FirstOrDefault(token => token.ArrivedVia == flow.Id))
            .OfType<SimulationToken>()
            .OrderBy(token => token.Id)
            .ToList();
        var survivor = merged[0];
        Record(
            SimulationJournalEntryKind.JoinFired,
            element: node.Id,
            token: survivor.Id,
            scope: survivor.ScopeId,
            flows: [.. node.Incoming.Where(flow => merged.Any(token => token.ArrivedVia == flow.Id)).Select(flow => flow.Id)]);
        foreach (var token in merged.Skip(1))
        {
            ConsumeToken(token, "joined");
        }

        Schedule(SimulationWorkKind.Leave, survivor);
    }

    private static SimulationDecisionCandidate Candidate(ExecutionFlow flow) =>
        new(flow.Id, flow.Target.Id, flow.Element.Name, flow.Condition, flow.IsDefault);

    internal static string? ValidateDecision(SimulationDecisionKind kind, IReadOnlyCollection<ExecutionFlow> candidates, IReadOnlyCollection<string> chosen)
    {
        if (chosen.Count == 0)
        {
            return "no flow was chosen";
        }

        if (chosen.Distinct(StringComparer.Ordinal).Count() != chosen.Count)
        {
            return "a flow was chosen twice";
        }

        if (chosen.FirstOrDefault(id => candidates.All(flow => flow.Id != id)) is { } unknown)
        {
            return $"'{unknown}' is not a candidate";
        }

        return kind == SimulationDecisionKind.Exclusive && chosen.Count != 1 ? "exactly one flow must be chosen" : null;
    }
}
