using Hasseware.Bpmn.Simulation.Journal;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class SequentialExecutionTests
{
    [Fact]
    public async Task RunsStartTaskEndToCompletion()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <task id="a"/>
            <serviceTask id="b"/>
            <endEvent id="end"/>
            {Flow("f1", "start", "a")}{Flow("f2", "a", "b")}{Flow("f3", "b", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Empty(session.Snapshot.Tokens);
        Assert.Equal(1, session.Snapshot.Visits("end"));
        Assert.Equal(["f1", "f2", "f3"], session.Snapshot.FlowTraversals.Keys);
        Assert.Equal(SimulationJournalEntryKind.ProcessCompleted, session.Journal[^1].Kind);
    }

    [Fact]
    public async Task UserTaskWaitsUntilCompleted()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <userTask id="review"/>
            <endEvent id="end"/>
            {Flow("f1", "start", "review")}{Flow("f2", "review", "end")}
            """);
        await using var session = await StartedAsync(document);
        Assert.Equal(SimulationStatus.Waiting, session.Snapshot.Status);

        var task = session.Snapshot.Waiting("review");
        var result = await session.CompleteActivityAsync(task.Id, Vars(("approved", true)), TestContext.Current.CancellationToken);
        Assert.True(result.Accepted);
        await session.RunAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.True(session.Snapshot.Variables["approved"].GetBoolean());
    }
}
