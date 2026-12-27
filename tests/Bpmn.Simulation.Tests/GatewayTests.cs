using Hasseware.Bpmn.Simulation.Hosting;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class GatewayTests
{
    private static readonly string ExclusiveBody = $"""
        <startEvent id="start"/>
        <exclusiveGateway id="xor" default="toC"/>
        <task id="a"/><task id="b"/><task id="c"/>
        <endEvent id="end"/>
        {Flow("f0", "start", "xor")}
        {Flow("toA", "xor", "a", "${amount > 100}")}
        {Flow("toB", "xor", "b", "${amount > 10}")}
        {Flow("toC", "xor", "c")}
        {Flow("fa", "a", "end")}{Flow("fb", "b", "end")}{Flow("fc", "c", "end")}
        """;

    [Theory]
    [InlineData(500, "a")]
    [InlineData(50, "b")]
    [InlineData(5, "c")]
    public async Task ExclusiveGatewayTakesFirstTrueConditionOrDefault(int amount, string expected)
    {
        await using var session = await StartedAsync(Process(ExclusiveBody), variables: Vars(("amount", amount)));

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits(expected));
        Assert.Equal(1, session.Snapshot.Visits("a") + session.Snapshot.Visits("b") + session.Snapshot.Visits("c"));
    }

    [Fact]
    public async Task UnknownConditionWaitsForManualDecision()
    {
        await using var session = await StartedAsync(Process(ExclusiveBody));
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(SimulationStatus.Waiting, session.Snapshot.Status);
        var token = Assert.Single(session.Snapshot.Tokens.Values);
        Assert.Equal(SimulationTokenState.AwaitingDecision, token.State);
        Assert.Equal(["toA", "toB", "toC"], token.PendingDecision!.CandidateFlowIds);

        var invalid = await session.DecideAsync(token.Id, ["toA", "toB"], ct);
        Assert.False(invalid.Accepted);
        Assert.Equal(SimulationDiagnosticCodes.InvalidDecision, Assert.Single(invalid.Diagnostics).Code);

        Assert.True((await session.DecideAsync(token.Id, ["toB"], ct)).Accepted);
        await session.RunAsync(cancellationToken: ct);
        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("b"));
    }

    [Fact]
    public async Task ScriptedDecisionProviderOverridesConditions()
    {
        var options = new SimulationOptions { DecisionProvider = new ScriptedSimulationDecisionProvider().Enqueue("xor", "toC") };

        await using var session = await StartedAsync(Process(ExclusiveBody), options, variables: Vars(("amount", 500)));

        Assert.Equal(1, session.Snapshot.Visits("c"));
        Assert.Equal(0, session.Snapshot.Visits("a"));
    }

    [Fact]
    public async Task ExclusiveGatewayWithoutMatchFaults()
    {
        var document = Process($"""
            <startEvent id="start"/><exclusiveGateway id="xor"/><endEvent id="end"/>
            {Flow("f0", "start", "xor")}{Flow("f1", "xor", "end", "${go}")}
            """);

        await using var session = await StartedAsync(document, variables: Vars(("go", false)));

        Assert.Equal(SimulationStatus.Faulted, session.Snapshot.Status);
        Assert.Equal(SimulationDiagnosticCodes.NoOutgoingFlow, Assert.Single(session.Snapshot.Incidents).Code);
    }

    [Fact]
    public async Task ParallelGatewaySplitsAndSynchronizes()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <parallelGateway id="fork"/><parallelGateway id="join"/>
            <task id="a"/><task id="b"/><task id="c"/><task id="after"/>
            <endEvent id="end"/>
            {Flow("f0", "start", "fork")}
            {Flow("fa", "fork", "a")}{Flow("fb", "fork", "b")}{Flow("fc", "fork", "c")}
            {Flow("ja", "a", "join")}{Flow("jb", "b", "join")}{Flow("jc", "c", "join")}
            {Flow("f1", "join", "after")}{Flow("f2", "after", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("after"));
        Assert.Equal(3, session.Snapshot.Visits("join"));
        Assert.Single(session.Journal, entry => entry.Kind == Journal.SimulationJournalEntryKind.JoinFired);
    }

    [Fact]
    public async Task ParallelJoinWaitsForEveryBranch()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <parallelGateway id="fork"/><parallelGateway id="join"/>
            <task id="a"/><userTask id="b"/>
            <endEvent id="end"/>
            {Flow("f0", "start", "fork")}{Flow("fa", "fork", "a")}{Flow("fb", "fork", "b")}
            {Flow("ja", "a", "join")}{Flow("jb", "b", "join")}{Flow("f1", "join", "end")}
            """);
        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Waiting, session.Snapshot.Status);
        Assert.Contains(session.Snapshot.Tokens.Values, token => token.State == SimulationTokenState.WaitingAtJoin);

        await session.CompleteActivityAsync(session.Snapshot.Waiting("b").Id, cancellationToken: TestContext.Current.CancellationToken);
        await session.RunAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("end"));
    }

    private static readonly string InclusiveBody = $"""
        <startEvent id="start"/>
        <inclusiveGateway id="split" default="toC"/><inclusiveGateway id="merge"/>
        <task id="a"/><userTask id="b"/><task id="c"/><task id="after"/>
        <endEvent id="end"/>
        {Flow("f0", "start", "split")}
        {Flow("toA", "split", "a", "${a}")}{Flow("toB", "split", "b", "${b}")}{Flow("toC", "split", "c")}
        {Flow("ma", "a", "merge")}{Flow("mb", "b", "merge")}{Flow("mc", "c", "merge")}
        {Flow("f1", "merge", "after")}{Flow("f2", "after", "end")}
        """;

    [Fact]
    public async Task InclusiveJoinWaitsOnlyForActivatedBranches()
    {
        await using var session = await StartedAsync(Process(InclusiveBody), variables: Vars(("a", true), ("b", true)));
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(SimulationStatus.Waiting, session.Snapshot.Status);
        Assert.Equal(0, session.Snapshot.Visits("after"));
        Assert.Equal(0, session.Snapshot.Visits("c"));

        await session.CompleteActivityAsync(session.Snapshot.Waiting("b").Id, cancellationToken: ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("after"));
    }

    [Fact]
    public async Task InclusiveSplitFallsBackToDefault()
    {
        await using var session = await StartedAsync(Process(InclusiveBody), variables: Vars(("a", false), ("b", false)));

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("c"));
        Assert.Equal(1, session.Snapshot.Visits("after"));
    }

    [Fact]
    public async Task InclusiveJoinInsideLoopFiresOncePerIteration()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <exclusiveGateway id="loop"/>
            <inclusiveGateway id="split"/><inclusiveGateway id="merge"/>
            <task id="a"/><task id="b"/><serviceTask id="count"/>
            <exclusiveGateway id="again" default="exit"/>
            <endEvent id="end"/>
            {Flow("f0", "start", "loop")}{Flow("f1", "loop", "split")}
            {Flow("toA", "split", "a", "${true}")}{Flow("toB", "split", "b", "${true}")}
            {Flow("ma", "a", "merge")}{Flow("mb", "b", "merge")}
            {Flow("f2", "merge", "count")}{Flow("f3", "count", "again")}
            {Flow("back", "again", "loop", "${n < 3}")}{Flow("exit", "again", "end")}
            """);
        var handler = new MockSimulationActivityHandler()
            .Enqueue("count", SimulationActivityOutcome.Complete(Vars(("n", 1))))
            .Enqueue("count", SimulationActivityOutcome.Complete(Vars(("n", 2))))
            .Enqueue("count", SimulationActivityOutcome.Complete(Vars(("n", 3))));

        await using var session = await StartedAsync(document, new SimulationOptions { ActivityHandler = handler });

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(3, session.Snapshot.Visits("count"));
        Assert.Equal(3, session.Snapshot.Traversals("f2"));
        Assert.Equal(2, session.Snapshot.Traversals("back"));
    }

    [Fact]
    public async Task UnsatisfiableParallelJoinStalls()
    {
        var document = Process($"""
            <startEvent id="start"/><exclusiveGateway id="xor"/><parallelGateway id="join"/>
            <task id="a"/><task id="b"/><endEvent id="end"/>
            {Flow("f0", "start", "xor")}{Flow("toA", "xor", "a", "${true}")}{Flow("toB", "xor", "b", "${false}")}
            {Flow("ja", "a", "join")}{Flow("jb", "b", "join")}{Flow("f1", "join", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Stalled, session.Snapshot.Status);
        Assert.Equal(SimulationTokenState.WaitingAtJoin, Assert.Single(session.Snapshot.Tokens.Values).State);
    }

    [Fact]
    public async Task ConditionalSequenceFlowsFromActivity()
    {
        var document = Process($"""
            <startEvent id="start"/><task id="t" default="d"/>
            <endEvent id="e1"/><endEvent id="e2"/><endEvent id="e3"/>
            {Flow("f0", "start", "t")}
            {Flow("always", "t", "e1")}{Flow("cond", "t", "e2", "${x}")}{Flow("d", "t", "e3")}
            """);

        await using var session = await StartedAsync(document, variables: Vars(("x", true)));

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("e1"));
        Assert.Equal(1, session.Snapshot.Visits("e2"));
        Assert.Equal(0, session.Snapshot.Visits("e3"));
    }
}
