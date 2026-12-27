using System.Text.Json;

using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class LoopTests
{
    [Fact]
    public async Task ParallelMultiInstanceRunsEveryInstanceConcurrently()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <userTask id="review">
              <multiInstanceLoopCharacteristics isSequential="false">
                <loopCardinality xsi:type="tFormalExpression">3</loopCardinality>
              </multiInstanceLoopCharacteristics>
            </userTask>
            <endEvent id="end"/>
            {Flow("f0", "start", "review")}{Flow("f1", "review", "end")}
            """);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        var instances = session.Snapshot.Activities.Values.Where(activity => activity.State == SimulationActivityState.Waiting).ToList();
        Assert.Equal(3, instances.Count);
        Assert.Equal([0, 1, 2], instances.Select(activity => session.Snapshot.Scopes[activity.ScopeId].IterationIndex!.Value));

        foreach (var instance in instances)
        {
            Assert.Equal(SimulationStatus.Waiting, session.Snapshot.Status);
            await session.CompleteActivityAsync(instance.Id, cancellationToken: ct);
            await session.RunAsync(cancellationToken: ct);
        }

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("end"));
    }

    [Fact]
    public async Task SequentialMultiInstanceIteratesCollectionAndCollectsOutputs()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <serviceTask id="price">
              <multiInstanceLoopCharacteristics isSequential="true">
                <loopDataInputRef>items</loopDataInputRef>
                <loopDataOutputRef>prices</loopDataOutputRef>
                <inputDataItem id="itemIn" name="item"/>
                <outputDataItem id="priceOut" name="price"/>
              </multiInstanceLoopCharacteristics>
            </serviceTask>
            <endEvent id="end"/>
            {Flow("f0", "start", "price")}{Flow("f1", "price", "end")}
            """);
        var seen = new List<string>();
        var handler = new RecordingHandler(context =>
        {
            Assert.Equal(1, context.Variables.Values.Count(value => value.ValueKind == JsonValueKind.Array));
            var item = context.Variables["item"].GetString()!;
            seen.Add(item);
            return SimulationActivityOutcome.Complete(Vars(("price", item.Length)));
        });

        await using var session = await StartedAsync(
            document,
            new SimulationOptions { ActivityHandler = handler },
            variables: Vars(("items", SimulationValue.Parse("""["a","bb","ccc"]"""))));

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(["a", "bb", "ccc"], seen);
        Assert.Equal("[1,2,3]", session.Snapshot.Variables["prices"].GetRawText());
        Assert.False(session.Snapshot.Variables.ContainsKey("item"));
        Assert.Equal(3, session.Journal.Count(entry => entry.Kind == SimulationJournalEntryKind.LoopIterationStarted));
    }

    [Fact]
    public async Task CompletionConditionCancelsRemainingInstances()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <userTask id="vote">
              <multiInstanceLoopCharacteristics isSequential="false">
                <loopCardinality xsi:type="tFormalExpression">5</loopCardinality>
                <completionCondition xsi:type="tFormalExpression">{"${nrOfCompletedInstances >= 2}"}</completionCondition>
              </multiInstanceLoopCharacteristics>
            </userTask>
            <endEvent id="end"/>
            {Flow("f0", "start", "vote")}{Flow("f1", "vote", "end")}
            """);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        for (var vote = 0; vote < 2; vote++)
        {
            var next = session.Snapshot.Activities.Values.First(activity => activity.State == SimulationActivityState.Waiting);
            await session.CompleteActivityAsync(next.Id, cancellationToken: ct);
            await session.RunAsync(cancellationToken: ct);
        }

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(3, session.Journal.Count(entry => entry.Kind == SimulationJournalEntryKind.ActivityCancelled));
    }

    [Fact]
    public async Task StandardLoopRepeatsWhileConditionHolds()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <task id="work">
              <standardLoopCharacteristics testBefore="false">
                <loopCondition xsi:type="tFormalExpression">{"${loopCounter &lt; 3}"}</loopCondition>
              </standardLoopCharacteristics>
            </task>
            <endEvent id="end"/>
            {Flow("f0", "start", "work")}{Flow("f1", "work", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(3, session.Journal.Count(entry => entry.Kind == SimulationJournalEntryKind.LoopIterationStarted));
    }

    [Fact]
    public async Task MultiInstanceSubProcessRunsBodyPerInstance()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <subProcess id="each">
              <multiInstanceLoopCharacteristics isSequential="false">
                <loopCardinality xsi:type="tFormalExpression">2</loopCardinality>
              </multiInstanceLoopCharacteristics>
              <startEvent id="ss"/><task id="inner"/><endEvent id="se"/>
              {Flow("s0", "ss", "inner")}{Flow("s1", "inner", "se")}
            </subProcess>
            <endEvent id="end"/>
            {Flow("f0", "start", "each")}{Flow("f1", "each", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(2, session.Snapshot.Visits("inner"));
    }

    [Fact]
    public async Task IterationLimitStopsRunawayLoops()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <task id="work">
              <multiInstanceLoopCharacteristics isSequential="true">
                <loopCardinality xsi:type="tFormalExpression">50</loopCardinality>
              </multiInstanceLoopCharacteristics>
            </task>
            <endEvent id="end"/>
            {Flow("f0", "start", "work")}{Flow("f1", "work", "end")}
            """);

        await using var session = await StartedAsync(document, new SimulationOptions { Limits = SimulationLimits.Default with { MaxIterations = 10 } });

        Assert.Equal(SimulationStatus.Faulted, session.Snapshot.Status);
        Assert.Equal(SimulationDiagnosticCodes.IterationLimit, Assert.Single(session.Snapshot.Incidents).Code);
    }

    private sealed class RecordingHandler(Func<SimulationActivityContext, SimulationActivityOutcome> handle) : ISimulationActivityHandler
    {
        public ValueTask<SimulationActivityOutcome> HandleAsync(SimulationActivityContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult(handle(context));
    }
}
