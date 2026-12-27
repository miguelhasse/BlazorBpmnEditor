using System.Collections.Immutable;

using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation.Hosting;

namespace Hasseware.Bpmn.Simulation.Scenarios;

/// <summary>Runs <see cref="SimulationScenario"/>s headlessly to completion.</summary>
public static class SimulationScenarioRunner
{
    /// <summary>
    /// Runs a scenario: starts the instance, runs it until it waits, applies the next scenario
    /// event, and repeats until the instance finishes or no event is left.
    /// </summary>
    /// <param name="document">The BPMN document; it is never modified.</param>
    /// <param name="scenario">The scenario.</param>
    /// <param name="options">
    /// Base options. The scenario's activity outcomes and decisions are layered over
    /// <see cref="SimulationOptions.ActivityHandler"/>; its decisions replace
    /// <see cref="SimulationOptions.DecisionProvider"/>.
    /// </param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The final state, the replayable timeline, and any rejections.</returns>
    public static async Task<SimulationScenarioResult> RunAsync(
        BpmnDocument document,
        SimulationScenario scenario,
        SimulationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(scenario);
        if (scenario.Version != SimulationScenario.CurrentVersion)
        {
            throw new NotSupportedException($"Scenario version {scenario.Version} is not supported; expected {SimulationScenario.CurrentVersion}.");
        }

        options ??= new SimulationOptions();
        var handler = new MockSimulationActivityHandler(options.ActivityHandler);
        foreach (var outcome in scenario.ActivityOutcomes)
        {
            handler.Enqueue(outcome.ElementId, outcome.ToOutcome());
        }

        var decisions = new ScriptedSimulationDecisionProvider();
        foreach (var decision in scenario.Decisions)
        {
            decisions.Enqueue(decision.ElementId, decision.FlowIds);
        }

        options = options with
        {
            ProcessId = scenario.ProcessId ?? options.ProcessId,
            StartTime = scenario.StartTime ?? options.StartTime,
            ActivityHandler = handler,
            DecisionProvider = decisions,
        };

        await using var session = SimulationSession.Create(document, options);
        var diagnostics = ImmutableArray.CreateBuilder<SimulationDiagnostic>();
        diagnostics.AddRange(session.Compilation.Diagnostics);
        var applied = 0;
        var started = await session.StartAsync(scenario.StartEventId, scenario.Variables, cancellationToken).ConfigureAwait(false);
        if (!started.Accepted)
        {
            diagnostics.AddRange(started.Diagnostics);
            return new SimulationScenarioResult(scenario, session.Snapshot, session.Transitions, diagnostics.ToImmutable(), applied);
        }

        while (true)
        {
            var budget = scenario.MaxSteps is { } max ? max - (int)session.Position : (int?)null;
            if (budget <= 0)
            {
                break;
            }

            var run = await session.RunAsync(budget, cancellationToken).ConfigureAwait(false);
            if (run.StopReason is SimulationStopReason.Finished or SimulationStopReason.StepBudgetReached || applied == scenario.Events.Length)
            {
                break;
            }

            var result = await ApplyAsync(session, scenario.Events[applied], cancellationToken).ConfigureAwait(false);
            if (!result.Accepted)
            {
                diagnostics.AddRange(result.Diagnostics);
                break;
            }

            applied++;
        }

        return new SimulationScenarioResult(scenario, session.Snapshot, session.Transitions, diagnostics.ToImmutable(), applied);
    }

    private static Task<SimulationCommandResult> ApplyAsync(SimulationSession session, SimulationScenarioEvent stimulus, CancellationToken cancellationToken)
    {
        switch (stimulus.Kind)
        {
            case SimulationScenarioEventKind.Message:
                return session.PublishMessageAsync(stimulus.Name ?? string.Empty, stimulus.Variables, cancellationToken);
            case SimulationScenarioEventKind.Signal:
                return session.BroadcastSignalAsync(stimulus.Name ?? string.Empty, stimulus.Variables, cancellationToken);
            case SimulationScenarioEventKind.AdvanceTime:
                return session.AdvanceTimeAsync(stimulus.Until ?? session.Snapshot.Clock + (stimulus.Duration ?? TimeSpan.Zero), cancellationToken);
            case SimulationScenarioEventKind.SetVariables:
                return session.SetVariablesAsync(stimulus.Variables ?? ImmutableSortedDictionary<string, System.Text.Json.JsonElement>.Empty, cancellationToken);
            case SimulationScenarioEventKind.CompleteActivity:
                var waiting = session.Snapshot.Activities.Values.FirstOrDefault(activity => activity.State == SimulationActivityState.Waiting
                    && string.Equals(activity.NodeId, stimulus.Name, StringComparison.Ordinal));
                return session.CompleteActivityAsync(waiting?.Id ?? -1, stimulus.Variables, cancellationToken);
            case SimulationScenarioEventKind.Cancel:
                return session.CancelAsync(cancellationToken);
            default:
                throw new NotSupportedException($"Scenario event {stimulus.Kind} is not supported.");
        }
    }
}
