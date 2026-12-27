using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>
/// Applies exactly one transition to a working copy of a snapshot.
/// </summary>
/// <remarks>
/// All BPMN semantics live in this class, split by concern across partial files. A transition
/// either completes and is frozen into the next snapshot, or throws
/// <see cref="SimulationFaultException"/> and is discarded in favour of a fault transition.
/// </remarks>
internal sealed partial class TransitionExecution
{
    private readonly SimulationEngine _engine;
    private readonly List<SimulationJournalEntry> _entries = [];

    public TransitionExecution(SimulationEngine engine, SimulationSnapshot before, IHostGateway host, CancellationToken cancellationToken)
    {
        _engine = engine;
        State = WorkingState.From(before);
        State.Transition = before.Transition + 1;
        Host = host;
        CancellationToken = cancellationToken;
    }

    public WorkingState State { get; }

    public IHostGateway Host { get; }

    public CancellationToken CancellationToken { get; }

    public ImmutableArray<SimulationJournalEntry> Entries => [.. _entries];

    private SimulationOptions Options => _engine.Options;

    private GraphRegistry Registry => _engine.Registry;

    public void ApplyFault(SimulationDiagnostic diagnostic)
    {
        State.Status = SimulationStatus.Faulted;
        State.Agenda.Clear();
        State.Incidents.Add(diagnostic);
        Record(SimulationJournalEntryKind.ProcessFaulted, element: diagnostic.ElementId, detail: diagnostic.Code);
    }

    public async ValueTask DispatchAsync(SimulationInput input)
    {
        switch (input.Kind)
        {
            case SimulationInputKind.Start:
                StartInstance(input.Name, input.Variables);
                break;
            case SimulationInputKind.Step:
                await StepAsync().ConfigureAwait(false);
                break;
            case SimulationInputKind.Decide:
                ApplyDecision(State.Tokens[input.TokenId!.Value], input.FlowIds!.Value, "host");
                break;
            case SimulationInputKind.CompleteActivity:
                CompleteActivity(input.ActivityId!.Value, input.Variables, "host");
                break;
            case SimulationInputKind.FailActivity:
                FailActivity(input.ActivityId!.Value, input.Name!);
                break;
            case SimulationInputKind.PublishMessage:
                await DeliverMessageAsync(input.Name!, input.Variables).ConfigureAwait(false);
                break;
            case SimulationInputKind.BroadcastSignal:
                await BroadcastSignalAsync(input.Name!, input.Variables, elementId: null).ConfigureAwait(false);
                break;
            case SimulationInputKind.AdvanceTime:
                await AdvanceTimeAsync(input.Until!.Value).ConfigureAwait(false);
                break;
            case SimulationInputKind.SetVariables:
                WriteVariables(State.RootScopeId!.Value, input.Variables!);
                break;
            case SimulationInputKind.Cancel:
                CancelInstance();
                break;
            default:
                throw new InvalidOperationException($"Unknown input {input.Kind}.");
        }

        UpdateStatus();
    }

    private async ValueTask StepAsync()
    {
        if (State.Agenda.Count > 0)
        {
            var work = State.Agenda[0];
            State.Agenda.RemoveAt(0);
            var token = State.Tokens[work.TokenId];
            if (work.Kind == SimulationWorkKind.Arrive)
            {
                await ArriveAsync(token).ConfigureAwait(false);
            }
            else
            {
                await LeaveAsync(token).ConfigureAwait(false);
            }

            return;
        }

        if (JoinEvaluator.FindFireableInclusiveJoin(Registry, State.Tokens, State.Scopes) is { } waiting)
        {
            FireJoin(State.Tokens[waiting]);
            return;
        }

        if (Options.AdvanceTimeAutomatically && NextTimerDue() is { } due)
        {
            await AdvanceTimeAsync(due).ConfigureAwait(false);
        }
    }

    private void UpdateStatus()
    {
        if (State.Status is SimulationStatus.Completed or SimulationStatus.Terminated or SimulationStatus.Faulted
            or SimulationStatus.Cancelled)
        {
            return;
        }

        State.Status = _engine.ComputeStatus(
            State.Agenda.Count,
            State.Tokens,
            State.Scopes,
            State.Activities,
            State.Subscriptions);
    }

    private DateTimeOffset? NextTimerDue() => State.Subscriptions.Values
        .Where(subscription => subscription.Trigger == SimulationTriggerKind.Timer && subscription.DueAt is not null)
        .Select(subscription => subscription.DueAt)
        .Min();

    private ExecutionGraph GraphOf(long scopeId) => Registry.Get(State.Scopes[scopeId].GraphKey);

    private ExecutionNode NodeOf(SimulationToken token) => GraphOf(token.ScopeId).Node(token.NodeId);

    private SimulationToken CreateToken(long scopeId, string nodeId, string? arrivedVia = null)
    {
        if (State.Tokens.Count >= Options.Limits.MaxTokens)
        {
            throw Fault(SimulationDiagnosticCodes.TokenLimit, $"The instance exceeded {Options.Limits.MaxTokens} live tokens.", nodeId);
        }

        var token = new SimulationToken(State.NewId(), scopeId, nodeId, SimulationTokenState.Ready, arrivedVia);
        State.Tokens.Add(token.Id, token);
        Record(SimulationJournalEntryKind.TokenCreated, element: nodeId, token: token.Id, scope: scopeId);
        return token;
    }

    private void ConsumeToken(SimulationToken token, string? reason = null)
    {
        State.Tokens.Remove(token.Id);
        State.Agenda.RemoveAll(work => work.TokenId == token.Id);
        Record(SimulationJournalEntryKind.TokenConsumed, element: token.NodeId, token: token.Id, scope: token.ScopeId, detail: reason);
    }

    private SimulationToken SetToken(SimulationToken token)
    {
        State.Tokens[token.Id] = token;
        return token;
    }

    private void Schedule(SimulationWorkKind kind, SimulationToken token)
    {
        SetToken(token with { State = SimulationTokenState.Ready, PendingDecision = null });
        State.Agenda.Add(new SimulationWorkItem(kind, token.Id));
    }

    private static void Increment(SortedDictionary<string, int> counters, string key) =>
        counters[key] = counters.GetValueOrDefault(key) + 1;

    private ImmutableSortedDictionary<string, JsonElement> Visible(long scopeId) => State.VisibleVariables(scopeId);

    private void WriteVariables(long scopeId, IReadOnlyDictionary<string, JsonElement> variables)
    {
        if (variables.Count == 0)
        {
            return;
        }

        foreach (var (name, value) in variables)
        {
            var target = scopeId;
            for (long? current = scopeId; current is { } id && State.Scopes.TryGetValue(id, out var scope); current = scope.ParentId)
            {
                target = id;
                if (scope.Variables.ContainsKey(name) || scope.Kind is SimulationScopeKind.Process or SimulationScopeKind.CalledProcess)
                {
                    break;
                }
            }

            var owner = State.Scopes[target];
            State.Scopes[target] = owner with { Variables = owner.Variables.SetItem(name, value.Clone()) };
        }

        Record(SimulationJournalEntryKind.VariablesChanged, scope: scopeId, variables: SimulationValue.Freeze(variables));
    }

    private void Record(
        SimulationJournalEntryKind kind,
        string? element = null,
        long? token = null,
        long? scope = null,
        long? activity = null,
        long? subscription = null,
        ImmutableArray<string>? flows = null,
        string? detail = null,
        ImmutableSortedDictionary<string, JsonElement>? variables = null)
    {
        State.JournalLength++;
        _entries.Add(new SimulationJournalEntry(State.JournalLength, State.Transition, State.Clock, kind)
        {
            ElementId = element,
            TokenId = token,
            ScopeId = scope,
            ActivityId = activity,
            SubscriptionId = subscription,
            FlowIds = flows,
            Detail = detail,
            Variables = variables,
        });
    }

    private static SimulationFaultException Fault(string code, string message, string? elementId) =>
        new(new SimulationDiagnostic(code, SimulationDiagnosticSeverity.Error, message, elementId));

    private static SimulationFaultException Fault(SimulationDiagnostic diagnostic) =>
        new(diagnostic with { Severity = SimulationDiagnosticSeverity.Error });

    private static string Format(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);

    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);
}
