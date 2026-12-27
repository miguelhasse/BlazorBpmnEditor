using System.Collections.Immutable;
using System.Text.Json;

using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>Events: throwing, subscriptions, delivery, errors, escalations and virtual time.</summary>
internal sealed partial class TransitionExecution
{
    private async ValueTask EndAsync(SimulationToken token, ExecutionNode node)
    {
        var graph = GraphOf(token.ScopeId);
        switch (node.TriggerType)
        {
            case BpmnEventDefinitionType.Terminate:
                ConsumeToken(token, "terminate");
                TerminateScope(token.ScopeId);
                return;
            case BpmnEventDefinitionType.Error:
                ConsumeToken(token, "error");
                var errorRef = node.Trigger?.Ref;
                var code = graph.DefinitionCode(errorRef) ?? errorRef;
                Record(SimulationJournalEntryKind.ErrorThrown, element: node.Id, scope: token.ScopeId, detail: code);
                PropagateError(token.ScopeId, errorRef, code, node.Id);
                CompleteScopeIfDone(token.ScopeId);
                return;
            case BpmnEventDefinitionType.Escalation:
                ConsumeToken(token, "escalation");
                ThrowEscalation(token.ScopeId, node);
                CompleteScopeIfDone(token.ScopeId);
                return;
            case BpmnEventDefinitionType.Signal:
                ConsumeToken(token, "signal");
                await BroadcastSignalAsync(SignalName(graph, node), variables: null, node.Id).ConfigureAwait(false);
                CompleteScopeIfDone(token.ScopeId);
                return;
            case BpmnEventDefinitionType.Message:
                Record(SimulationJournalEntryKind.MessageThrown, element: node.Id, token: token.Id, scope: token.ScopeId, detail: node.Trigger?.Ref);
                break;
        }

        ConsumeToken(token, "end");
        CompleteScopeIfDone(token.ScopeId);
    }

    private async ValueTask ThrowAsync(SimulationToken token, ExecutionNode node)
    {
        var graph = GraphOf(token.ScopeId);
        switch (node.TriggerType)
        {
            case BpmnEventDefinitionType.Link:
                var target = node.LinkTarget!;
                token = SetToken(token with { NodeId = target.Id, ArrivedVia = null });
                Record(SimulationJournalEntryKind.TokenMoved, element: target.Id, token: token.Id, scope: token.ScopeId, detail: "link");
                Schedule(SimulationWorkKind.Arrive, token);
                return;
            case BpmnEventDefinitionType.Message:
                Record(SimulationJournalEntryKind.MessageThrown, element: node.Id, token: token.Id, scope: token.ScopeId, detail: node.Trigger?.Ref);
                break;
            case BpmnEventDefinitionType.Signal:
                await BroadcastSignalAsync(SignalName(graph, node), variables: null, node.Id).ConfigureAwait(false);
                break;
            case BpmnEventDefinitionType.Escalation:
                ThrowEscalation(token.ScopeId, node);
                break;
        }

        if (State.Tokens.TryGetValue(token.Id, out var remaining))
        {
            Schedule(SimulationWorkKind.Leave, remaining);
        }
    }

    private static string SignalName(ExecutionGraph graph, ExecutionNode node) =>
        graph.DefinitionName(node.Trigger?.Ref) ?? node.Trigger?.Name ?? node.Trigger?.Ref ?? node.Element.Name ?? node.Id;

    private void OpenEventSubscription(SimulationSubscriptionKind kind, ExecutionNode node, long scopeId, long? tokenId = null, long? activityId = null)
    {
        var graph = GraphOf(scopeId);
        var trigger = node.TriggerType switch
        {
            BpmnEventDefinitionType.Message => SimulationTriggerKind.Message,
            BpmnEventDefinitionType.Signal => SimulationTriggerKind.Signal,
            BpmnEventDefinitionType.Timer => SimulationTriggerKind.Timer,
            _ => throw Fault(SimulationDiagnosticCodes.UnsupportedEventDefinition, $"'{node.Id}' cannot be awaited.", node.Id),
        };
        var subscription = new SimulationSubscription(State.NewId(), kind, trigger, scopeId, node.Id)
        {
            EventRef = node.Trigger?.Ref,
            EventName = graph.DefinitionName(node.Trigger?.Ref) ?? node.Trigger?.Name ?? node.Element.Name,
            TokenId = tokenId,
            ActivityId = activityId,
            Interrupting = kind == SimulationSubscriptionKind.BoundaryEvent && node.Element.IsInterrupting,
        };
        if (trigger == SimulationTriggerKind.Timer)
        {
            var due = Host.ResolveTimer(new SimulationTimerContext(node.Id, node.Trigger!, State.Clock, Visible(scopeId)))
                ?? throw Fault(SimulationDiagnosticCodes.UnsupportedTimer, $"The timer of '{node.Id}' cannot be resolved to a due time.", node.Id);
            subscription = subscription with { DueAt = due < State.Clock ? State.Clock : due };
        }

        AddSubscription(subscription);
    }

    private void OpenEventGatewaySubscription(SimulationToken token, ExecutionFlow flow)
    {
        var target = flow.Target;
        if (target.Kind == ExecutionNodeKind.Task)
        {
            var graph = GraphOf(token.ScopeId);
            AddSubscription(new SimulationSubscription(State.NewId(), SimulationSubscriptionKind.EventGatewayTarget, SimulationTriggerKind.Message, token.ScopeId, target.Id)
            {
                EventRef = target.Element.MessageRef,
                EventName = graph.DefinitionName(target.Element.MessageRef) ?? target.Element.Name,
                TokenId = token.Id,
                GroupId = token.Id,
                GatewayFlowId = flow.Id,
            });
            return;
        }

        OpenEventSubscription(SimulationSubscriptionKind.EventGatewayTarget, target, token.ScopeId, tokenId: token.Id);
        var opened = State.Subscriptions.Values.Last();
        State.Subscriptions[opened.Id] = opened with { GroupId = token.Id, GatewayFlowId = flow.Id };
    }

    private void OpenBoundarySubscriptions(SimulationActivityInstance activity, ExecutionNode node)
    {
        foreach (var boundary in node.Boundaries.Where(boundary => boundary.Unsupported is null
            && boundary.TriggerType is BpmnEventDefinitionType.Message or BpmnEventDefinitionType.Signal or BpmnEventDefinitionType.Timer))
        {
            OpenEventSubscription(SimulationSubscriptionKind.BoundaryEvent, boundary, activity.ScopeId, activityId: activity.Id);
        }
    }

    private void OpenReceiveSubscription(SimulationActivityInstance activity, ExecutionNode node)
    {
        var graph = GraphOf(activity.ScopeId);
        AddSubscription(new SimulationSubscription(State.NewId(), SimulationSubscriptionKind.ReceiveTask, SimulationTriggerKind.Message, activity.ScopeId, node.Id)
        {
            EventRef = node.Element.MessageRef,
            EventName = graph.DefinitionName(node.Element.MessageRef) ?? node.Element.Name,
            ActivityId = activity.Id,
            TokenId = activity.TokenId,
        });
    }

    private void OpenDelaySubscription(SimulationActivityInstance activity, ExecutionNode node, DateTimeOffset due, ImmutableSortedDictionary<string, JsonElement>? payload)
    {
        State.Activities[activity.Id] = activity with { State = SimulationActivityState.Waiting };
        AddSubscription(new SimulationSubscription(State.NewId(), SimulationSubscriptionKind.ActivityDelay, SimulationTriggerKind.Timer, activity.ScopeId, node.Id)
        {
            DueAt = due,
            ActivityId = activity.Id,
            TokenId = activity.TokenId,
            Payload = payload,
        });
    }

    private void AddSubscription(SimulationSubscription subscription)
    {
        State.Subscriptions.Add(subscription.Id, subscription);
        Record(
            SimulationJournalEntryKind.SubscriptionOpened,
            element: subscription.NodeId,
            token: subscription.TokenId,
            scope: subscription.ScopeId,
            activity: subscription.ActivityId,
            subscription: subscription.Id,
            detail: subscription.Trigger == SimulationTriggerKind.Timer ? Format(subscription.DueAt!.Value) : subscription.EventName ?? subscription.EventRef);
    }

    private void CloseSubscription(SimulationSubscription subscription, string reason)
    {
        if (State.Subscriptions.Remove(subscription.Id))
        {
            Record(SimulationJournalEntryKind.SubscriptionClosed, element: subscription.NodeId, scope: subscription.ScopeId, subscription: subscription.Id, detail: reason);
        }
    }

    private void CloseActivitySubscriptions(long activityId)
    {
        foreach (var subscription in State.Subscriptions.Values.Where(subscription => subscription.ActivityId == activityId).ToList())
        {
            CloseSubscription(subscription, "activityEnded");
        }
    }

    /// <summary>Returns whether a subscription listens for the named message or signal.</summary>
    internal static bool Matches(SimulationSubscription subscription, SimulationTriggerKind trigger, string name) =>
        subscription.Trigger == trigger
        && (string.Equals(subscription.EventRef, name, StringComparison.Ordinal)
            || string.Equals(subscription.EventName, name, StringComparison.Ordinal)
            || string.Equals(subscription.NodeId, name, StringComparison.Ordinal));

    private async ValueTask DeliverMessageAsync(string name, IReadOnlyDictionary<string, JsonElement>? variables)
    {
        var subscription = State.Subscriptions.Values.FirstOrDefault(candidate => Matches(candidate, SimulationTriggerKind.Message, name))
            ?? throw Fault(SimulationDiagnosticCodes.UnmatchedMessage, $"No subscription waits for message '{name}'.", elementId: null);
        await FireAsync(subscription, SimulationValue.Freeze(variables), name).ConfigureAwait(false);
    }

    private async ValueTask BroadcastSignalAsync(string name, IReadOnlyDictionary<string, JsonElement>? variables, string? elementId)
    {
        Record(SimulationJournalEntryKind.SignalBroadcast, element: elementId, detail: name);
        var payload = SimulationValue.Freeze(variables);
        foreach (var id in State.Subscriptions.Values.Where(candidate => Matches(candidate, SimulationTriggerKind.Signal, name)).Select(candidate => candidate.Id).ToList())
        {
            if (State.Subscriptions.TryGetValue(id, out var subscription))
            {
                await FireAsync(subscription, payload, name).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask AdvanceTimeAsync(DateTimeOffset until)
    {
        while (State.Subscriptions.Values
            .Where(candidate => candidate.Trigger == SimulationTriggerKind.Timer && candidate.DueAt <= until)
            .OrderBy(candidate => candidate.DueAt)
            .ThenBy(candidate => candidate.Id)
            .FirstOrDefault() is { } due)
        {
            if (due.DueAt > State.Clock)
            {
                State.Clock = due.DueAt!.Value;
                Record(SimulationJournalEntryKind.TimeAdvanced, detail: Format(State.Clock));
            }

            await FireAsync(due, payload: null, "timer").ConfigureAwait(false);
        }

        if (until > State.Clock)
        {
            State.Clock = until;
            Record(SimulationJournalEntryKind.TimeAdvanced, detail: Format(State.Clock));
        }
    }

    private async ValueTask FireAsync(SimulationSubscription subscription, ImmutableSortedDictionary<string, JsonElement>? payload, string trigger)
    {
        Record(
            SimulationJournalEntryKind.EventDelivered,
            element: subscription.NodeId,
            token: subscription.TokenId,
            scope: subscription.ScopeId,
            activity: subscription.ActivityId,
            subscription: subscription.Id,
            detail: trigger,
            variables: payload);
        var graph = GraphOf(subscription.ScopeId);
        var node = graph.Node(subscription.NodeId);
        switch (subscription.Kind)
        {
            case SimulationSubscriptionKind.CatchEvent:
                CloseSubscription(subscription, "fired");
                WriteOptional(subscription.ScopeId, payload);
                Schedule(SimulationWorkKind.Leave, State.Tokens[subscription.TokenId!.Value]);
                break;
            case SimulationSubscriptionKind.EventGatewayTarget:
                foreach (var sibling in State.Subscriptions.Values.Where(candidate => candidate.GroupId == subscription.GroupId).ToList())
                {
                    CloseSubscription(sibling, sibling.Id == subscription.Id ? "fired" : "raceLost");
                }

                var token = State.Tokens[subscription.TokenId!.Value];
                var flow = graph.Flows[subscription.GatewayFlowId!];
                Record(SimulationJournalEntryKind.FlowsSelected, element: token.NodeId, token: token.Id, scope: token.ScopeId, flows: [flow.Id], detail: "event");
                token = SetToken(token with { NodeId = node.Id, ArrivedVia = flow.Id, State = SimulationTokenState.Ready });
                Increment(State.FlowTraversals, flow.Id);
                Increment(State.NodeActivations, node.Id);
                Record(SimulationJournalEntryKind.TokenMoved, element: node.Id, token: token.Id, scope: token.ScopeId, flows: [flow.Id]);
                if (node.Kind == ExecutionNodeKind.Task)
                {
                    await EnterActivityAsync(token, node, SimulationActivityOutcome.Complete(payload)).ConfigureAwait(false);
                }
                else
                {
                    WriteOptional(token.ScopeId, payload);
                    Schedule(SimulationWorkKind.Leave, token);
                }

                break;
            case SimulationSubscriptionKind.ReceiveTask:
                CloseSubscription(subscription, "fired");
                CompleteActivity(subscription.ActivityId!.Value, payload, "message");
                break;
            case SimulationSubscriptionKind.ActivityDelay:
                CloseSubscription(subscription, "fired");
                CompleteActivity(subscription.ActivityId!.Value, subscription.Payload, "delay");
                break;
            case SimulationSubscriptionKind.BoundaryEvent:
                var activity = State.Activities[subscription.ActivityId!.Value];
                if (subscription.Interrupting || subscription.Trigger == SimulationTriggerKind.Timer)
                {
                    CloseSubscription(subscription, "fired");
                }

                var boundaryToken = TriggerBoundary(activity, node, subscription.Interrupting);
                WriteOptional(boundaryToken.ScopeId, payload);
                break;
        }
    }

    private void WriteOptional(long scopeId, IReadOnlyDictionary<string, JsonElement>? variables)
    {
        if (variables is { Count: > 0 })
        {
            WriteVariables(scopeId, variables);
        }
    }

    /// <summary>Starts a token at a boundary event, cancelling the host activity first when interrupting.</summary>
    private SimulationToken TriggerBoundary(SimulationActivityInstance activity, ExecutionNode boundary, bool interrupting)
    {
        if (interrupting)
        {
            CancelActivity(activity, $"boundary:{boundary.Id}");
            ConsumeToken(State.Tokens[activity.TokenId], "interrupted");
        }

        var token = CreateToken(activity.ScopeId, boundary.Id);
        Schedule(SimulationWorkKind.Arrive, token);
        return token;
    }

    private static bool IsIterationInstance(WorkingState state, SimulationActivityInstance activity) =>
        state.Scopes.TryGetValue(activity.ScopeId, out var scope)
        && scope.Kind == SimulationScopeKind.LoopIteration
        && scope.OwnerActivityId is { } owner
        && state.Activities.TryGetValue(owner, out var body)
        && string.Equals(body.NodeId, activity.NodeId, StringComparison.Ordinal);

    private bool TryCatchError(SimulationActivityInstance activity, string? errorRef, string? code)
    {
        if (IsIterationInstance(State, activity))
        {
            return false;
        }

        var graph = GraphOf(activity.ScopeId);
        var boundary = graph.Node(activity.NodeId).Boundaries.FirstOrDefault(candidate => candidate.Unsupported is null
            && candidate.TriggerType == BpmnEventDefinitionType.Error
            && ErrorMatches(graph, candidate.Trigger?.Ref, errorRef, code));
        if (boundary is null)
        {
            return false;
        }

        Record(SimulationJournalEntryKind.ErrorCaught, element: boundary.Id, scope: activity.ScopeId, activity: activity.Id, detail: code);
        TriggerBoundary(activity, boundary, interrupting: true);
        return true;
    }

    private static bool ErrorMatches(ExecutionGraph graph, string? catchRef, string? errorRef, string? code) =>
        catchRef is null
        || string.Equals(catchRef, errorRef, StringComparison.Ordinal)
        || (code is not null && (string.Equals(graph.DefinitionCode(catchRef), code, StringComparison.Ordinal)
            || string.Equals(catchRef, code, StringComparison.Ordinal)));

    private void PropagateError(long scopeId, string? errorRef, string? code, string elementId)
    {
        for (long? current = scopeId; current is { } id && State.Scopes.TryGetValue(id, out var scope); current = scope.ParentId)
        {
            if (scope.OwnerActivityId is { } owner && State.Activities.TryGetValue(owner, out var activity) && TryCatchError(activity, errorRef, code))
            {
                return;
            }
        }

        throw Fault(SimulationDiagnosticCodes.UncaughtError, $"Error '{code ?? errorRef ?? "(unnamed)"}' thrown by '{elementId}' is not caught.", elementId);
    }

    private void ThrowEscalation(long scopeId, ExecutionNode node)
    {
        var graph = GraphOf(scopeId);
        var escalationRef = node.Trigger?.Ref;
        var code = graph.DefinitionCode(escalationRef) ?? escalationRef;
        Record(SimulationJournalEntryKind.EscalationThrown, element: node.Id, scope: scopeId, detail: code);
        for (long? current = scopeId; current is { } id && State.Scopes.TryGetValue(id, out var scope); current = scope.ParentId)
        {
            if (scope.OwnerActivityId is not { } owner || !State.Activities.TryGetValue(owner, out var activity) || IsIterationInstance(State, activity))
            {
                continue;
            }

            var ownerGraph = GraphOf(activity.ScopeId);
            var boundary = ownerGraph.Node(activity.NodeId).Boundaries.FirstOrDefault(candidate => candidate.Unsupported is null
                && candidate.TriggerType == BpmnEventDefinitionType.Escalation
                && ErrorMatches(ownerGraph, candidate.Trigger?.Ref, escalationRef, code));
            if (boundary is not null)
            {
                Record(SimulationJournalEntryKind.EscalationCaught, element: boundary.Id, scope: activity.ScopeId, activity: activity.Id, detail: code);
                TriggerBoundary(activity, boundary, boundary.Element.IsInterrupting);
                return;
            }
        }

        Record(SimulationJournalEntryKind.EscalationUnhandled, element: node.Id, scope: scopeId, detail: code);
    }

    private void StartInstance(string? startEventId, IReadOnlyDictionary<string, JsonElement>? variables)
    {
        var graph = Registry.Root;
        var start = startEventId is null ? graph.RootContainer.NoneStarts.Single() : graph.Node(startEventId);
        var scope = CreateScope(SimulationScopeKind.Process, parentId: null, graph.Key, graph.Process.Id, ownerActivityId: null, variables);
        State.RootScopeId = scope.Id;
        State.Status = SimulationStatus.Running;
        Record(SimulationJournalEntryKind.ProcessStarted, element: graph.Process.Id, scope: scope.Id, detail: start.Id, variables: scope.Variables.Count > 0 ? scope.Variables : null);
        Schedule(SimulationWorkKind.Arrive, CreateToken(scope.Id, start.Id));
    }

    private void CompleteScopeIfDone(long scopeId)
    {
        if (!State.Scopes.TryGetValue(scopeId, out var scope) || State.Tokens.Values.Any(token => token.ScopeId == scopeId))
        {
            return;
        }

        if (scope.Kind == SimulationScopeKind.Process)
        {
            if (State.Status is SimulationStatus.Completed or SimulationStatus.Terminated or SimulationStatus.Cancelled or SimulationStatus.Faulted)
            {
                return;
            }

            CloseScopeSubscriptions(scopeId);
            Record(SimulationJournalEntryKind.ScopeCompleted, element: scope.ContainerId, scope: scope.Id);
            State.Status = SimulationStatus.Completed;
            Record(SimulationJournalEntryKind.ProcessCompleted, element: scope.ContainerId, scope: scope.Id);
            return;
        }

        CloseScopeSubscriptions(scopeId);
        State.Scopes.Remove(scopeId);
        Record(SimulationJournalEntryKind.ScopeCompleted, element: scope.ContainerId, scope: scope.Id, activity: scope.OwnerActivityId);
        switch (scope.Kind)
        {
            case SimulationScopeKind.SubProcess:
                CompleteActivity(scope.OwnerActivityId!.Value, variables: null, "subProcess");
                break;
            case SimulationScopeKind.CalledProcess:
                CompleteActivity(scope.OwnerActivityId!.Value, scope.Variables, "calledProcess");
                break;
            case SimulationScopeKind.LoopIteration:
                CompleteIteration(scope);
                break;
        }
    }

    private void CloseScopeSubscriptions(long scopeId)
    {
        foreach (var subscription in State.Subscriptions.Values.Where(subscription => subscription.ScopeId == scopeId).ToList())
        {
            CloseSubscription(subscription, "scopeEnded");
        }
    }

    private void TerminateScope(long scopeId)
    {
        CancelScopeContents(scopeId, "terminated");
        var scope = State.Scopes[scopeId];
        if (scope.Kind == SimulationScopeKind.Process)
        {
            Record(SimulationJournalEntryKind.ScopeCompleted, element: scope.ContainerId, scope: scope.Id, detail: "terminated");
            State.Status = SimulationStatus.Terminated;
            Record(SimulationJournalEntryKind.ProcessTerminated, element: scope.ContainerId, scope: scope.Id);
            return;
        }

        CompleteScopeIfDone(scopeId);
    }

    private void CancelScope(long scopeId, string reason)
    {
        if (!State.Scopes.TryGetValue(scopeId, out var scope))
        {
            return;
        }

        CancelScopeContents(scopeId, reason);
        State.Scopes.Remove(scopeId);
        Record(SimulationJournalEntryKind.ScopeCancelled, element: scope.ContainerId, scope: scope.Id, activity: scope.OwnerActivityId, detail: reason);
    }

    private void CancelScopeContents(long scopeId, string reason)
    {
        foreach (var activity in State.Activities.Values.Where(activity => activity.ScopeId == scopeId).ToList())
        {
            if (State.Activities.ContainsKey(activity.Id))
            {
                CancelActivity(activity, reason);
            }
        }

        foreach (var child in State.Scopes.Values.Where(child => child.ParentId == scopeId).Select(child => child.Id).ToList())
        {
            CancelScope(child, reason);
        }

        foreach (var token in State.Tokens.Values.Where(token => token.ScopeId == scopeId).ToList())
        {
            ConsumeToken(token, reason);
        }

        CloseScopeSubscriptions(scopeId);
    }

    private void CancelInstance()
    {
        var root = State.RootScopeId!.Value;
        CancelScopeContents(root, "cancelled");
        State.Status = SimulationStatus.Cancelled;
        Record(SimulationJournalEntryKind.ProcessCancelled, element: State.Scopes[root].ContainerId, scope: root);
    }
}
