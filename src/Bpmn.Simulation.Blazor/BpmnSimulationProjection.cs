using Hasseware.AspNetCore.Components.Bpmn.Execution;
using Hasseware.Bpmn.Simulation;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>
/// Projects an engine snapshot onto the canvas's execution overlay contract.
/// </summary>
/// <remarks>
/// <para>
/// A pure function of the snapshot, the journal up to it and the transition that produced it, so
/// the same position always draws the same overlay, whether it was reached by stepping, playing,
/// seeking or replaying. Nothing here decides what the process does; it only says how what the
/// engine recorded looks.
/// </para>
/// <para>
/// The overlay is a whole snapshot rather than a delta, which is what lets a single interop call
/// carry every token and every flow of a step, and what makes a lost or rejected update harmless.
/// </para>
/// </remarks>
public static class BpmnSimulationProjection
{
    /// <summary>Builds the overlay for one simulation position.</summary>
    /// <param name="snapshot">The engine state at the position.</param>
    /// <param name="journal">The journal entries recorded up to the position, oldest first.</param>
    /// <param name="latest">The transition that produced <paramref name="snapshot"/>, which decides the recent and decision highlights.</param>
    /// <param name="tokenAnimationMilliseconds">How long a moving token takes to cross a recent flow; presentation only.</param>
    /// <returns>The overlay; empty before the instance starts.</returns>
    public static BpmnExecutionState ToExecutionState(
        SimulationSnapshot snapshot,
        IEnumerable<SimulationJournalEntry> journal,
        SimulationTransition? latest,
        int tokenAnimationMilliseconds = 0)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(journal);

        var instanceId = $"simulation:{snapshot.ProcessId}";
        if (snapshot.Status == SimulationStatus.NotStarted && snapshot.Tokens.IsEmpty && snapshot.NodeActivations.IsEmpty)
        {
            return new BpmnExecutionState(instanceId);
        }

        var statuses = new SortedDictionary<string, BpmnActivityStatus>(StringComparer.Ordinal);
        foreach (var entry in journal)
        {
            if (entry.ElementId is not { } elementId) continue;
            switch (entry.Kind)
            {
                case SimulationJournalEntryKind.ActivityCompleted:
                    statuses[elementId] = BpmnActivityStatus.Completed;
                    break;
                case SimulationJournalEntryKind.ActivityCancelled:
                    statuses[elementId] = BpmnActivityStatus.Canceled;
                    break;
                case SimulationJournalEntryKind.ActivityFailed:
                    statuses[elementId] = BpmnActivityStatus.Failed;
                    break;
            }
        }

        // Events and gateways have no activity lifecycle: having been reached is what completed them.
        foreach (var nodeId in snapshot.NodeActivations.Keys) statuses.TryAdd(nodeId, BpmnActivityStatus.Completed);

        var tokens = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var token in snapshot.Tokens.Values)
        {
            tokens[token.NodeId] = tokens.GetValueOrDefault(token.NodeId) + 1;
            statuses[token.NodeId] = Combine(statuses.GetValueOrDefault(token.NodeId), Live(token, snapshot));
        }

        var incidents = new SortedDictionary<string, List<BpmnIncident>>(StringComparer.Ordinal);
        var incidentNumber = 0;
        foreach (var incident in snapshot.Incidents)
        {
            incidentNumber++;
            if (incident.ElementId is not { } elementId) continue;
            if (!incidents.TryGetValue(elementId, out var list)) incidents[elementId] = list = [];
            list.Add(new BpmnIncident($"{incident.Code}-{incidentNumber}", incident.Message, Severity(incident.Severity)));
            if (incident.Severity == SimulationDiagnosticSeverity.Error) statuses[elementId] = BpmnActivityStatus.Failed;
        }

        var elements = statuses.Keys
            .Union(tokens.Keys, StringComparer.Ordinal)
            .Union(incidents.Keys, StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(elementId => new BpmnElementExecution(
                elementId,
                statuses.GetValueOrDefault(elementId),
                tokens.GetValueOrDefault(elementId),
                incidents.TryGetValue(elementId, out var raised) ? raised : null))
            .ToList();

        var recent = new HashSet<string>(StringComparer.Ordinal);
        var decided = new HashSet<string>(StringComparer.Ordinal);
        if (latest is not null)
        {
            foreach (var entry in latest.Entries)
            {
                if (entry.FlowIds is not { } flowIds) continue;
                if (entry.Kind == SimulationJournalEntryKind.TokenMoved) recent.UnionWith(flowIds);
                else if (entry.Kind == SimulationJournalEntryKind.FlowsSelected) decided.UnionWith(flowIds);
            }
        }

        var flows = snapshot.FlowTraversals
            .Select(pair => new BpmnFlowExecution(pair.Key, Traversed: true, TraversalCount: pair.Value)
            {
                IsRecent = recent.Contains(pair.Key),
                IsDecision = decided.Contains(pair.Key),
            })
            .ToList();

        return new BpmnExecutionState(instanceId, elements, flows) { TokenAnimationMilliseconds = Math.Max(0, tokenAnimationMilliseconds) };
    }

    /// <summary>What a live token says about the node it sits on.</summary>
    private static BpmnActivityStatus Live(SimulationToken token, SimulationSnapshot snapshot) => token.State switch
    {
        SimulationTokenState.Ready => BpmnActivityStatus.Ready,
        SimulationTokenState.InActivity => snapshot.Activities.Values.Any(activity =>
            activity.TokenId == token.Id && activity.State == SimulationActivityState.Waiting)
            ? BpmnActivityStatus.Waiting
            : BpmnActivityStatus.Active,
        _ => BpmnActivityStatus.Waiting,
    };

    /// <summary>Two tokens on one node: the most urgent status wins, so a waiting token is never hidden by a ready one.</summary>
    private static BpmnActivityStatus Combine(BpmnActivityStatus existing, BpmnActivityStatus live) =>
        Rank(live) >= Rank(existing) ? live : existing;

    private static int Rank(BpmnActivityStatus status) => status switch
    {
        BpmnActivityStatus.Waiting => 4,
        BpmnActivityStatus.Active => 3,
        BpmnActivityStatus.Ready => 2,
        // A live token outranks anything historical.
        _ => 0,
    };

    private static BpmnIncidentSeverity Severity(SimulationDiagnosticSeverity severity) => severity switch
    {
        SimulationDiagnosticSeverity.Error => BpmnIncidentSeverity.Error,
        SimulationDiagnosticSeverity.Warning => BpmnIncidentSeverity.Warning,
        _ => BpmnIncidentSeverity.Info,
    };
}
