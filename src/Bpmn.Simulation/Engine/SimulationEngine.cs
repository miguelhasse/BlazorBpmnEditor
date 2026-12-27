using System.Text.Json;

using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>
/// Stateless transition function over immutable snapshots for one compiled process.
/// </summary>
internal sealed class SimulationEngine
{
    public SimulationEngine(SimulationCompilation compilation, SimulationOptions options)
    {
        Compilation = compilation;
        Options = options;
        Registry = new GraphRegistry(compilation.Graph!, options.ProcessResolver);
    }

    public SimulationCompilation Compilation { get; }

    public SimulationOptions Options { get; }

    public GraphRegistry Registry { get; }

    public SimulationSnapshot Initial => new()
    {
        Transition = 0,
        Status = SimulationStatus.NotStarted,
        Clock = Options.StartTime,
        ProcessId = Registry.Root.Process.Id,
    };

    /// <summary>Checks whether a command may be applied; a returned diagnostic rejects it without a transition.</summary>
    public SimulationDiagnostic? Validate(SimulationSnapshot snapshot, SimulationInput input)
    {
        if (input.Kind == SimulationInputKind.Start)
        {
            return ValidateStart(snapshot, input.Name);
        }

        if (snapshot.Status == SimulationStatus.NotStarted)
        {
            return Rejected("The simulation has not been started.");
        }

        if (snapshot.IsFinished)
        {
            return Rejected($"The simulation is {snapshot.Status}.");
        }

        switch (input.Kind)
        {
            case SimulationInputKind.Step:
                return HasStepWork(snapshot) ? null : Rejected("No work is ready; the instance is waiting for input.");
            case SimulationInputKind.Decide:
                if (input.TokenId is not { } tokenId || !snapshot.Tokens.TryGetValue(tokenId, out var token)
                    || token.State != SimulationTokenState.AwaitingDecision || token.PendingDecision is not { } pending)
                {
                    return Unknown($"Token {input.TokenId} is not awaiting a decision.");
                }

                var node = Registry.Get(snapshot.Scopes[token.ScopeId].GraphKey).Node(token.NodeId);
                var candidates = node.Outgoing.Where(flow => pending.CandidateFlowIds.Contains(flow.Id)).ToList();
                var invalid = TransitionExecution.ValidateDecision(pending.Kind, candidates, input.FlowIds ?? []);
                return invalid is null
                    ? null
                    : new SimulationDiagnostic(SimulationDiagnosticCodes.InvalidDecision, SimulationDiagnosticSeverity.Error, $"Invalid decision at '{node.Id}': {invalid}.", node.Id);
            case SimulationInputKind.CompleteActivity or SimulationInputKind.FailActivity:
                if (input.ActivityId is not { } activityId || !snapshot.Activities.TryGetValue(activityId, out var activity)
                    || activity.State != SimulationActivityState.Waiting || activity.Loop is not null
                    || snapshot.Subscriptions.Values.Any(subscription => subscription.ActivityId == activityId && subscription.Kind == SimulationSubscriptionKind.ActivityDelay))
                {
                    return Unknown($"Activity instance {input.ActivityId} is not waiting for completion.");
                }

                return input.Kind == SimulationInputKind.FailActivity && string.IsNullOrWhiteSpace(input.Name)
                    ? Rejected("An error code is required to fail an activity.")
                    : null;
            case SimulationInputKind.PublishMessage:
                return snapshot.Subscriptions.Values.Any(subscription => TransitionExecution.Matches(subscription, SimulationTriggerKind.Message, input.Name ?? string.Empty))
                    ? null
                    : new SimulationDiagnostic(SimulationDiagnosticCodes.UnmatchedMessage, SimulationDiagnosticSeverity.Error, $"No subscription waits for message '{input.Name}'.", null);
            case SimulationInputKind.BroadcastSignal:
                return string.IsNullOrWhiteSpace(input.Name) ? Rejected("A signal name is required.") : null;
            case SimulationInputKind.AdvanceTime:
                return input.Until is { } until && until >= snapshot.Clock ? null : Rejected("Virtual time cannot move backwards.");
            case SimulationInputKind.SetVariables:
                return input.Variables is { Count: > 0 } ? null : Rejected("No variables were supplied.");
            case SimulationInputKind.Cancel:
                return null;
            default:
                return Rejected($"Unknown command {input.Kind}.");
        }
    }

    private SimulationDiagnostic? ValidateStart(SimulationSnapshot snapshot, string? startEventId)
    {
        if (snapshot.Status != SimulationStatus.NotStarted)
        {
            return Rejected("The simulation has already been started.");
        }

        if (Compilation.HasErrors)
        {
            return Rejected("The process has compilation errors.");
        }

        if (Options.RejectUnsupportedConstructs && Compilation.HasUnsupportedConstructs)
        {
            return Rejected("The process uses constructs the simulator does not support.");
        }

        var root = Registry.Root.RootContainer;
        if (root.Unsupported is { } unsupported)
        {
            return unsupported with { Severity = SimulationDiagnosticSeverity.Error };
        }

        if (startEventId is null)
        {
            return root.NoneStarts.Count == 1
                ? null
                : Rejected("The process has no single none start event; name the start event explicitly.");
        }

        var start = root.Starts.FirstOrDefault(node => string.Equals(node.Id, startEventId, StringComparison.Ordinal));
        if (start is null)
        {
            return Unknown($"'{startEventId}' is not a start event of the process.");
        }

        return start.Unsupported is { } startUnsupported ? startUnsupported with { Severity = SimulationDiagnosticSeverity.Error } : null;
    }

    public bool HasStepWork(SimulationSnapshot snapshot) =>
        !snapshot.IsFinished && snapshot.Status != SimulationStatus.NotStarted
        && (snapshot.Agenda.Length > 0
            || JoinEvaluator.FindFireableInclusiveJoin(Registry, snapshot.Tokens, snapshot.Scopes) is not null
            || (Options.AdvanceTimeAutomatically && snapshot.Subscriptions.Values.Any(subscription => subscription.Trigger == SimulationTriggerKind.Timer)));

    public SimulationStatus ComputeStatus(
        int agendaCount,
        IReadOnlyDictionary<long, SimulationToken> tokens,
        IReadOnlyDictionary<long, SimulationScope> scopes,
        IReadOnlyDictionary<long, SimulationActivityInstance> activities,
        IReadOnlyDictionary<long, SimulationSubscription> subscriptions)
    {
        if (agendaCount > 0 || JoinEvaluator.FindFireableInclusiveJoin(Registry, tokens, scopes) is not null
            || (Options.AdvanceTimeAutomatically && subscriptions.Values.Any(subscription => subscription.Trigger == SimulationTriggerKind.Timer)))
        {
            return SimulationStatus.Running;
        }

        if (subscriptions.Count > 0
            || activities.Values.Any(activity => activity.State == SimulationActivityState.Waiting)
            || tokens.Values.Any(token => token.State == SimulationTokenState.AwaitingDecision))
        {
            return SimulationStatus.Waiting;
        }

        return tokens.Count > 0 ? SimulationStatus.Stalled : SimulationStatus.Completed;
    }

    /// <summary>Applies one input, turning any fault into a recorded fault transition.</summary>
    public async ValueTask<(SimulationSnapshot Snapshot, SimulationTransition Transition)> ApplyAsync(
        SimulationSnapshot before,
        SimulationInput input,
        IHostGateway host,
        CancellationToken cancellationToken)
    {
        TransitionExecution execution;
        if (before.Transition >= Options.Limits.MaxTransitions)
        {
            execution = new TransitionExecution(this, before, host, cancellationToken);
            execution.ApplyFault(new SimulationDiagnostic(
                SimulationDiagnosticCodes.TransitionLimit,
                SimulationDiagnosticSeverity.Error,
                $"The instance exceeded {Options.Limits.MaxTransitions} transitions.",
                null));
        }
        else
        {
            execution = new TransitionExecution(this, before, host, cancellationToken);
            try
            {
                await execution.DispatchAsync(input).ConfigureAwait(false);
            }
            catch (SimulationFaultException fault)
            {
                execution = new TransitionExecution(this, before, host, cancellationToken);
                execution.ApplyFault(fault.Diagnostic);
            }
        }

        var after = execution.State.Freeze();
        var transition = new SimulationTransition(after.Transition, input, host.Responses, execution.Entries, after.Status);
        return (after, transition);
    }

    /// <summary>Re-applies a recorded transition without consulting any host service and verifies it reproduces the recording.</summary>
    /// <exception cref="SimulationReplayException">The replayed transition differs from the recording.</exception>
    public async ValueTask<SimulationSnapshot> ReplayAsync(SimulationSnapshot before, SimulationTransition recorded, CancellationToken cancellationToken)
    {
        var host = new ReplayHostGateway(recorded.HostResponses);
        var (after, replayed) = await ApplyAsync(before, recorded.Input, host, cancellationToken).ConfigureAwait(false);
        host.VerifyConsumed();
        if (!string.Equals(
            JsonSerializer.Serialize(replayed, SimulationJsonContext.Default.SimulationTransition),
            JsonSerializer.Serialize(recorded, SimulationJsonContext.Default.SimulationTransition),
            StringComparison.Ordinal))
        {
            throw new SimulationReplayException($"Transition {recorded.Number} did not reproduce its recorded journal entries.");
        }

        return after;
    }

    private static SimulationDiagnostic Rejected(string message) =>
        new(SimulationDiagnosticCodes.CommandRejected, SimulationDiagnosticSeverity.Error, message, null);

    private static SimulationDiagnostic Unknown(string message) =>
        new(SimulationDiagnosticCodes.UnknownTarget, SimulationDiagnosticSeverity.Error, message, null);
}
