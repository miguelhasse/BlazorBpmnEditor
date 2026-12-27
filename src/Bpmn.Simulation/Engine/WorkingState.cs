using System.Collections.Immutable;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>The mutable copy of a snapshot one transition works on before it is frozen again.</summary>
internal sealed class WorkingState
{
    private WorkingState(SimulationSnapshot snapshot)
    {
        Transition = snapshot.Transition;
        Status = snapshot.Status;
        Clock = snapshot.Clock;
        ProcessId = snapshot.ProcessId;
        RootScopeId = snapshot.RootScopeId;
        Tokens = new SortedDictionary<long, SimulationToken>(snapshot.Tokens);
        Scopes = new SortedDictionary<long, SimulationScope>(snapshot.Scopes);
        Activities = new SortedDictionary<long, SimulationActivityInstance>(snapshot.Activities);
        Subscriptions = new SortedDictionary<long, SimulationSubscription>(snapshot.Subscriptions);
        Agenda = [.. snapshot.Agenda];
        FlowTraversals = new SortedDictionary<string, int>(snapshot.FlowTraversals, StringComparer.Ordinal);
        NodeActivations = new SortedDictionary<string, int>(snapshot.NodeActivations, StringComparer.Ordinal);
        Incidents = [.. snapshot.Incidents];
        NextId = snapshot.NextId;
        JournalLength = snapshot.JournalLength;
    }

    public long Transition { get; set; }

    public SimulationStatus Status { get; set; }

    public DateTimeOffset Clock { get; set; }

    public string ProcessId { get; }

    public long? RootScopeId { get; set; }

    public SortedDictionary<long, SimulationToken> Tokens { get; }

    public SortedDictionary<long, SimulationScope> Scopes { get; }

    public SortedDictionary<long, SimulationActivityInstance> Activities { get; }

    public SortedDictionary<long, SimulationSubscription> Subscriptions { get; }

    public List<SimulationWorkItem> Agenda { get; }

    public SortedDictionary<string, int> FlowTraversals { get; }

    public SortedDictionary<string, int> NodeActivations { get; }

    public List<SimulationDiagnostic> Incidents { get; }

    public long NextId { get; set; }

    public long JournalLength { get; set; }

    public static WorkingState From(SimulationSnapshot snapshot) => new(snapshot);

    public long NewId() => NextId++;

    public SimulationSnapshot Freeze() => new()
    {
        Transition = Transition,
        Status = Status,
        Clock = Clock,
        ProcessId = ProcessId,
        RootScopeId = RootScopeId,
        Tokens = Tokens.ToImmutableSortedDictionary(),
        Scopes = Scopes.ToImmutableSortedDictionary(),
        Activities = Activities.ToImmutableSortedDictionary(),
        Subscriptions = Subscriptions.ToImmutableSortedDictionary(),
        Agenda = [.. Agenda],
        FlowTraversals = FlowTraversals.ToImmutableSortedDictionary(StringComparer.Ordinal),
        NodeActivations = NodeActivations.ToImmutableSortedDictionary(StringComparer.Ordinal),
        Incidents = [.. Incidents],
        NextId = NextId,
        JournalLength = JournalLength,
    };

    /// <summary>The depth of a scope: one for the Process instance.</summary>
    public int Depth(long scopeId)
    {
        var depth = 0;
        for (long? current = scopeId; current is { } id && Scopes.TryGetValue(id, out var scope); current = scope.ParentId)
        {
            depth++;
        }

        return depth;
    }

    public ImmutableSortedDictionary<string, System.Text.Json.JsonElement> VisibleVariables(long scopeId)
    {
        var chain = new List<SimulationScope>();
        for (long? current = scopeId; current is { } id && Scopes.TryGetValue(id, out var scope); current = scope.ParentId)
        {
            chain.Add(scope);
            if (scope.Kind is SimulationScopeKind.Process or SimulationScopeKind.CalledProcess)
            {
                break;
            }
        }

        var builder = ImmutableSortedDictionary.CreateBuilder<string, System.Text.Json.JsonElement>(StringComparer.Ordinal);
        for (var index = chain.Count - 1; index >= 0; index--)
        {
            foreach (var (name, value) in chain[index].Variables)
            {
                builder[name] = value;
            }
        }

        return builder.ToImmutable();
    }
}
