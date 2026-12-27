using System.Collections.Immutable;
using System.Text.Json;

using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>Activity instances: Tasks, Sub-Processes, Call Activities and their completion.</summary>
internal sealed partial class TransitionExecution
{
    private async ValueTask EnterActivityAsync(SimulationToken token, ExecutionNode node, SimulationActivityOutcome? preset)
    {
        var iteration = IsLoopIterationToken(token);
        if (!iteration && node.Element.LoopCharacteristics != BpmnLoopCharacteristics.None)
        {
            StartLoop(token, node);
            return;
        }

        var activity = new SimulationActivityInstance(State.NewId(), token.ScopeId, node.Id, token.Id, SimulationActivityState.Active);
        State.Activities.Add(activity.Id, activity);
        SetToken(token with { State = SimulationTokenState.InActivity });
        Record(SimulationJournalEntryKind.ActivityActivated, element: node.Id, token: token.Id, scope: token.ScopeId, activity: activity.Id);
        if (!iteration)
        {
            OpenBoundarySubscriptions(activity, node);
        }

        switch (node.Kind)
        {
            case ExecutionNodeKind.SubProcess:
                StartChildScope(activity, SimulationScopeKind.SubProcess, GraphOf(token.ScopeId), node.Id, variables: null);
                return;
            case ExecutionNodeKind.CallActivity:
                var caller = GraphOf(token.ScopeId);
                var called = Registry.ResolveCall(caller, node)
                    ?? throw Fault(
                        SimulationDiagnosticCodes.CallTargetUnresolved,
                        $"Call Activity '{node.Id}' calls '{node.Element.CalledElementRef}', which resolves to no Process.",
                        node.Id);
                StartChildScope(activity, SimulationScopeKind.CalledProcess, called, called.Process.Id, Visible(token.ScopeId));
                return;
        }

        if (node.Element.Type == BpmnFlowNodeType.ScriptTask)
        {
            Record(SimulationJournalEntryKind.ScriptSkipped, element: node.Id, activity: activity.Id);
        }

        var outcome = preset ?? await Host.HandleActivityAsync(
            new SimulationActivityContext(GraphOf(token.ScopeId).Document, node.Element, activity.Id, token.ScopeId, Visible(token.ScopeId), State.Clock)
            {
                IterationIndex = State.Scopes[token.ScopeId].IterationIndex,
            },
            CancellationToken).ConfigureAwait(false);

        switch (outcome.Kind)
        {
            case SimulationActivityOutcomeKind.Complete:
                CompleteActivity(activity.Id, outcome.Variables, preset is null ? "handler" : "event");
                break;
            case SimulationActivityOutcomeKind.Wait:
                State.Activities[activity.Id] = activity with { State = SimulationActivityState.Waiting };
                Record(SimulationJournalEntryKind.ActivityWaiting, element: node.Id, token: token.Id, scope: token.ScopeId, activity: activity.Id);
                if (node.Element.Type == BpmnFlowNodeType.ReceiveTask)
                {
                    OpenReceiveSubscription(activity, node);
                }

                break;
            case SimulationActivityOutcomeKind.Fail:
                FailActivity(activity.Id, outcome.ErrorCode ?? "error");
                break;
            case SimulationActivityOutcomeKind.Delay:
                OpenDelaySubscription(activity, node, State.Clock + (outcome.Delay ?? TimeSpan.Zero), outcome.Variables);
                break;
            default:
                throw Fault(SimulationDiagnosticCodes.HostFailure, $"The activity handler returned an unknown outcome for '{node.Id}'.", node.Id);
        }
    }

    private void StartChildScope(
        SimulationActivityInstance owner,
        SimulationScopeKind kind,
        ExecutionGraph graph,
        string containerId,
        ImmutableSortedDictionary<string, JsonElement>? variables)
    {
        var container = graph.Containers[containerId];
        if (container.Unsupported is { } unsupported)
        {
            throw Fault(unsupported);
        }

        if (container.NoneStarts.Count != 1)
        {
            throw Fault(
                container.NoneStarts.Count == 0 ? SimulationDiagnosticCodes.NoStartEvent : SimulationDiagnosticCodes.AmbiguousStartEvent,
                $"'{containerId}' must have exactly one none start event to be started by '{owner.NodeId}'.",
                containerId);
        }

        var scope = CreateScope(kind, owner.ScopeId, graph.Key, containerId, owner.Id, variables);
        State.Activities[owner.Id] = State.Activities[owner.Id] with { ChildScopeId = scope.Id };
        var start = CreateToken(scope.Id, container.NoneStarts[0].Id);
        Schedule(SimulationWorkKind.Arrive, start);
    }

    private SimulationScope CreateScope(
        SimulationScopeKind kind,
        long? parentId,
        string graphKey,
        string containerId,
        long? ownerActivityId,
        IReadOnlyDictionary<string, JsonElement>? variables,
        int? iterationIndex = null)
    {
        var depth = parentId is { } parent ? State.Depth(parent) + 1 : 1;
        if (depth > Options.Limits.MaxScopeDepth)
        {
            throw Fault(SimulationDiagnosticCodes.ScopeDepthLimit, $"Scopes nested deeper than {Options.Limits.MaxScopeDepth}.", containerId);
        }

        var scope = new SimulationScope(State.NewId(), parentId, kind, graphKey, containerId, ownerActivityId)
        {
            Variables = SimulationValue.Freeze(variables) ?? ImmutableSortedDictionary.Create<string, JsonElement>(StringComparer.Ordinal),
            IterationIndex = iterationIndex,
        };
        State.Scopes.Add(scope.Id, scope);
        Record(SimulationJournalEntryKind.ScopeStarted, element: containerId, scope: scope.Id, activity: ownerActivityId, detail: kind.ToString());
        return scope;
    }

    private void CompleteActivity(long activityId, IReadOnlyDictionary<string, JsonElement>? variables, string source)
    {
        var activity = State.Activities[activityId];
        CloseActivitySubscriptions(activity.Id);
        if (variables is { Count: > 0 })
        {
            WriteVariables(activity.ScopeId, variables);
        }

        var node = GraphOf(activity.ScopeId).Node(activity.NodeId);
        if (node.Element.Type == BpmnFlowNodeType.SendTask && activity.Loop is null)
        {
            Record(SimulationJournalEntryKind.MessageThrown, element: node.Id, activity: activity.Id, detail: node.Element.MessageRef);
        }

        State.Activities.Remove(activity.Id);
        Record(SimulationJournalEntryKind.ActivityCompleted, element: activity.NodeId, token: activity.TokenId, scope: activity.ScopeId, activity: activity.Id, detail: source);
        Schedule(SimulationWorkKind.Leave, State.Tokens[activity.TokenId]);
    }

    private void FailActivity(long activityId, string errorCode)
    {
        var activity = State.Activities[activityId];
        Record(SimulationJournalEntryKind.ActivityFailed, element: activity.NodeId, token: activity.TokenId, scope: activity.ScopeId, activity: activity.Id, detail: errorCode);
        Record(SimulationJournalEntryKind.ErrorThrown, element: activity.NodeId, scope: activity.ScopeId, activity: activity.Id, detail: errorCode);
        if (!TryCatchError(activity, errorRef: null, errorCode))
        {
            PropagateError(activity.ScopeId, errorRef: null, errorCode, activity.NodeId);
        }
    }

    private void CancelActivity(SimulationActivityInstance activity, string reason)
    {
        CloseActivitySubscriptions(activity.Id);
        foreach (var child in State.Scopes.Values.Where(scope => scope.OwnerActivityId == activity.Id).Select(scope => scope.Id).ToList())
        {
            CancelScope(child, reason);
        }

        State.Activities.Remove(activity.Id);
        Record(SimulationJournalEntryKind.ActivityCancelled, element: activity.NodeId, token: activity.TokenId, scope: activity.ScopeId, activity: activity.Id, detail: reason);
    }

    private bool IsLoopIterationToken(SimulationToken token) =>
        State.Scopes.TryGetValue(token.ScopeId, out var scope)
        && scope.Kind == SimulationScopeKind.LoopIteration
        && scope.OwnerActivityId is { } owner
        && State.Activities.TryGetValue(owner, out var body)
        && string.Equals(body.NodeId, token.NodeId, StringComparison.Ordinal);

    private void StartLoop(SimulationToken token, ExecutionNode node)
    {
        var element = node.Element;
        var sequential = element.LoopCharacteristics != BpmnLoopCharacteristics.MultiInstanceParallel;
        SimulationLoopState loop;
        if (element.LoopCharacteristics == BpmnLoopCharacteristics.Standard)
        {
            loop = new SimulationLoopState(true, null, 0, 0);
        }
        else
        {
            var details = element.MultiInstanceLoop!;
            ImmutableArray<JsonElement> items = [];
            int total;
            if (details.LoopDataInputRef is { } inputRef)
            {
                if (!Visible(token.ScopeId).TryGetValue(inputRef, out var collection) || collection.ValueKind != JsonValueKind.Array)
                {
                    throw Fault(
                        SimulationDiagnosticCodes.ExpressionUnresolved,
                        $"Multi-instance activity '{node.Id}' reads '{inputRef}', which is not an array variable.",
                        node.Id);
                }

                items = [.. collection.EnumerateArray().Select(item => item.Clone())];
                total = items.Length;
            }
            else
            {
                total = EvaluateCardinality(token, node, details.LoopCardinality!);
            }

            if (total > Options.Limits.MaxIterations)
            {
                throw Fault(SimulationDiagnosticCodes.IterationLimit, $"'{node.Id}' would run {total} instances; the limit is {Options.Limits.MaxIterations}.", node.Id);
            }

            loop = new SimulationLoopState(sequential, total, 0, 0) { InputItems = items };
        }

        var body = new SimulationActivityInstance(State.NewId(), token.ScopeId, node.Id, token.Id, SimulationActivityState.Active) { Loop = loop };
        State.Activities.Add(body.Id, body);
        SetToken(token with { State = SimulationTokenState.InActivity });
        Record(SimulationJournalEntryKind.ActivityActivated, element: node.Id, token: token.Id, scope: token.ScopeId, activity: body.Id, detail: element.LoopCharacteristics.ToString());
        OpenBoundarySubscriptions(body, node);

        if (loop.Total == 0 || (loop.Total is null && element.StandardLoop?.TestBefore == true && !EvaluateLoopCondition(body, node)))
        {
            CompleteLoop(body.Id, node);
            return;
        }

        var initial = loop.IsSequential ? 1 : loop.Total!.Value;
        for (var index = 0; index < initial; index++)
        {
            StartIteration(body.Id, node);
        }
    }

    private int EvaluateCardinality(SimulationToken token, ExecutionNode node, BpmnFormalExpression cardinality)
    {
        var result = Host.Evaluate(new SimulationExpressionContext(
            cardinality.Body,
            cardinality.Language,
            SimulationExpressionPurpose.LoopCardinality,
            node.Id,
            Visible(token.ScopeId)));
        if (result.IsKnown && result.Value.ValueKind == JsonValueKind.Number && result.Value.TryGetDouble(out var number)
            && number >= 0 && number == Math.Floor(number) && number <= int.MaxValue)
        {
            return (int)number;
        }

        throw Fault(
            SimulationDiagnosticCodes.ExpressionUnresolved,
            $"The loop cardinality '{cardinality.Body}' of '{node.Id}' did not evaluate to a non-negative integer.",
            node.Id);
    }

    private void StartIteration(long bodyId, ExecutionNode node)
    {
        var body = State.Activities[bodyId];
        var loop = body.Loop!;
        var index = loop.Started;
        var maximum = node.Element.StandardLoop?.LoopMaximum;
        if (index >= Options.Limits.MaxIterations || (loop.Total is null && maximum is { } max && index >= max))
        {
            throw Fault(SimulationDiagnosticCodes.IterationLimit, $"'{node.Id}' exceeded its iteration limit.", node.Id);
        }

        var locals = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["loopCounter"] = SimulationValue.From((long)index) };
        var details = node.Element.MultiInstanceLoop;
        if (details?.InputDataItem?.Name is { } inputName && index < loop.InputItems.Length)
        {
            locals[inputName] = loop.InputItems[index];
        }

        if (details?.OutputDataItem?.Name is { } outputName)
        {
            locals[outputName] = SimulationValue.Null;
        }

        State.Activities[bodyId] = body with { Loop = loop with { Started = index + 1 } };
        var scope = CreateScope(SimulationScopeKind.LoopIteration, body.ScopeId, State.Scopes[body.ScopeId].GraphKey, node.ContainerId, bodyId, locals, index);
        Record(SimulationJournalEntryKind.LoopIterationStarted, element: node.Id, scope: scope.Id, activity: bodyId, detail: Format(index));
        Schedule(SimulationWorkKind.Arrive, CreateToken(scope.Id, node.Id));
    }

    private void CompleteIteration(SimulationScope iteration)
    {
        var body = State.Activities[iteration.OwnerActivityId!.Value];
        var node = GraphOf(body.ScopeId).Node(body.NodeId);
        var loop = body.Loop!;
        loop = loop with { Completed = loop.Completed + 1 };
        if (node.Element.MultiInstanceLoop?.OutputDataItem?.Name is { } outputName
            && iteration.Variables.TryGetValue(outputName, out var output))
        {
            loop = loop with { Outputs = loop.Outputs.SetItem(iteration.IterationIndex!.Value, output) };
        }

        body = body with { Loop = loop };
        State.Activities[body.Id] = body;

        if (loop.Total is null)
        {
            if (EvaluateLoopCondition(body, node) && (node.Element.StandardLoop?.LoopMaximum is not { } max || loop.Started < max))
            {
                StartIteration(body.Id, node);
            }
            else
            {
                CompleteLoop(body.Id, node);
            }

            return;
        }

        if (node.Element.MultiInstanceLoop?.CompletionCondition is { } condition && loop.Completed < loop.Total)
        {
            var variables = Visible(body.ScopeId)
                .SetItem("nrOfInstances", SimulationValue.From((long)loop.Total.Value))
                .SetItem("nrOfCompletedInstances", SimulationValue.From((long)loop.Completed))
                .SetItem("nrOfActiveInstances", SimulationValue.From((long)loop.Active));
            var done = EvaluateBoolean(condition.Body, condition.Language, SimulationExpressionPurpose.CompletionCondition, node.Id, variables)
                ?? throw Fault(
                    SimulationDiagnosticCodes.ExpressionUnresolved,
                    $"The completion condition '{condition.Body}' of '{node.Id}' did not evaluate to a boolean.",
                    node.Id);
            if (done)
            {
                foreach (var remaining in State.Scopes.Values.Where(scope => scope.OwnerActivityId == body.Id).Select(scope => scope.Id).ToList())
                {
                    CancelScope(remaining, "completionCondition");
                }

                CompleteLoop(body.Id, node);
                return;
            }
        }

        if (loop.Completed >= loop.Total)
        {
            CompleteLoop(body.Id, node);
        }
        else if (loop.IsSequential)
        {
            StartIteration(body.Id, node);
        }
    }

    private bool EvaluateLoopCondition(SimulationActivityInstance body, ExecutionNode node)
    {
        if (node.Element.StandardLoop?.LoopCondition is not { } condition)
        {
            return true;
        }

        var variables = Visible(body.ScopeId).SetItem("loopCounter", SimulationValue.From((long)body.Loop!.Started));
        return EvaluateBoolean(condition.Body, condition.Language, SimulationExpressionPurpose.LoopCondition, node.Id, variables)
            ?? throw Fault(
                SimulationDiagnosticCodes.ExpressionUnresolved,
                $"The loop condition '{condition.Body}' of '{node.Id}' did not evaluate to a boolean.",
                node.Id);
    }

    private void CompleteLoop(long bodyId, ExecutionNode node)
    {
        var body = State.Activities[bodyId];
        Dictionary<string, JsonElement>? outputs = null;
        if (node.Element.MultiInstanceLoop?.LoopDataOutputRef is { } outputRef)
        {
            var array = SimulationValue.Parse("[" + string.Join(",", body.Loop!.Outputs.Values.Select(value => value.GetRawText())) + "]");
            outputs = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [outputRef] = array };
        }

        CompleteActivity(bodyId, outputs, "loop");
    }
}
