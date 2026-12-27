using Hasseware.AspNetCore.Components.Bpmn.Execution;
using Hasseware.Bpmn.Simulation;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation.Tests;

/// <summary>The overlay projection: a pure function from engine state to what the canvas draws.</summary>
public sealed class BpmnSimulationProjectionTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task IsEmptyBeforeTheInstanceStarts()
    {
        await using var session = SimulationSession.Create(SimulationHost.Walkthrough());

        var overlay = BpmnSimulationProjection.ToExecutionState(session.Snapshot, session.Journal, latest: null);

        Assert.True(overlay.IsEmpty);
    }

    [Fact]
    public async Task MarksTheMostRecentMoveAndAMovingTokenDuration()
    {
        await using var session = SimulationSession.Create(SimulationHost.Walkthrough());
        await session.StartAsync(cancellationToken: Token);
        var overlay = BpmnSimulationProjection.ToExecutionState(session.Snapshot, session.Journal, latest: null, 420);
        for (var steps = 0; steps < 10 && !overlay.Flows.Any(flow => flow.IsRecent); steps++)
        {
            var step = await session.StepAsync(Token);
            overlay = BpmnSimulationProjection.ToExecutionState(session.Snapshot, session.Journal, step.Transitions[^1], 420);
        }

        var recent = Assert.Single(overlay.Flows, flow => flow.IsRecent);
        Assert.Equal("Flow_ToReview", recent.FlowId);
        Assert.Equal(420, overlay.TokenAnimationMilliseconds);
        Assert.Contains(overlay.Elements, element => element.ElementId == "Start_Order" && element.Status == BpmnActivityStatus.Completed);
    }

    [Fact]
    public async Task MarksTheBranchAGatewayDecisionTook()
    {
        await using var session = SimulationSession.Create(SimulationHost.Walkthrough());
        await session.StartAsync(cancellationToken: Token);
        await session.RunAsync(cancellationToken: Token);
        var task = Assert.Single(session.Snapshot.Activities.Values);
        await session.CompleteActivityAsync(task.Id, cancellationToken: Token);
        await session.RunAsync(cancellationToken: Token);
        var waiting = Assert.Single(session.Snapshot.Tokens.Values, token => token.PendingDecision is not null);

        var decided = await session.DecideAsync(waiting.Id, ["Flow_Rejected"], Token);
        var overlay = BpmnSimulationProjection.ToExecutionState(session.Snapshot, session.Journal, decided.Transitions[^1]);

        Assert.Contains(overlay.Flows, flow => flow.FlowId == "Flow_Rejected" && flow.IsDecision);
        Assert.DoesNotContain(overlay.Flows, flow => flow.FlowId == "Flow_Approved");
    }

    [Fact]
    public async Task TheSamePositionAlwaysDrawsTheSameOverlay()
    {
        await using var session = SimulationSession.Create(SimulationHost.Walkthrough());
        await session.StartAsync(cancellationToken: Token);
        await session.RunAsync(cancellationToken: Token);
        var position = session.Position;
        var first = BpmnSimulationProjection.ToExecutionState(session.Snapshot, session.Journal, session.Transitions[(int)position - 1]);

        await session.SeekAsync(0, Token);
        await session.SeekAsync(position, Token);
        var second = BpmnSimulationProjection.ToExecutionState(session.Snapshot, session.Journal, session.Transitions[(int)position - 1]);

        Assert.Equal(first.Elements, second.Elements);
        Assert.Equal(first.Flows, second.Flows);
    }
}
