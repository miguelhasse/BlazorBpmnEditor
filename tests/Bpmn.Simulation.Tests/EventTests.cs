using Hasseware.Bpmn.Simulation.Journal;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class EventTests
{
    private const string Definitions = """
        <message id="msgPaid" name="Paid"/>
        <signal id="sigGo" name="Go"/>
        """;

    private static string Timer(string duration) =>
        $"""<timerEventDefinition><timeDuration xsi:type="tFormalExpression">{duration}</timeDuration></timerEventDefinition>""";

    [Fact]
    public async Task MessageCatchEventWaitsForMessageAndReceivesPayload()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <intermediateCatchEvent id="wait"><messageEventDefinition messageRef="msgPaid"/></intermediateCatchEvent>
            <endEvent id="end"/>
            {Flow("f0", "start", "wait")}{Flow("f1", "wait", "end")}
            """, Definitions);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        var subscription = Assert.Single(session.Snapshot.Subscriptions.Values);
        Assert.Equal("Paid", subscription.EventName);
        Assert.False((await session.PublishMessageAsync("Unknown", cancellationToken: ct)).Accepted);

        Assert.True((await session.PublishMessageAsync("Paid", Vars(("amount", 10)), ct)).Accepted);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(10, session.Snapshot.Variables["amount"].GetInt64());
    }

    [Fact]
    public async Task TimerCatchEventFiresWhenVirtualTimeAdvances()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <intermediateCatchEvent id="wait">{Timer("PT1H")}</intermediateCatchEvent>
            <endEvent id="end"/>
            {Flow("f0", "start", "wait")}{Flow("f1", "wait", "end")}
            """);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(DateTimeOffset.UnixEpoch.AddHours(1), Assert.Single(session.Snapshot.Subscriptions.Values).DueAt);
        await session.AdvanceTimeAsync(TimeSpan.FromMinutes(59), ct);
        await session.RunAsync(cancellationToken: ct);
        Assert.Equal(SimulationStatus.Waiting, session.Snapshot.Status);

        await session.AdvanceTimeAsync(TimeSpan.FromMinutes(1), ct);
        await session.RunAsync(cancellationToken: ct);
        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(DateTimeOffset.UnixEpoch.AddHours(1), session.Snapshot.Clock);
    }

    [Fact]
    public async Task AutomaticTimeAdvanceRunsTimersWithoutInput()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <intermediateCatchEvent id="wait">{Timer("P2D")}</intermediateCatchEvent>
            <endEvent id="end"/>
            {Flow("f0", "start", "wait")}{Flow("f1", "wait", "end")}
            """);

        await using var session = await StartedAsync(document, new SimulationOptions { AdvanceTimeAutomatically = true });

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(DateTimeOffset.UnixEpoch.AddDays(2), session.Snapshot.Clock);
    }

    [Fact]
    public async Task SignalBroadcastReachesEveryListener()
    {
        var document = Process($"""
            <startEvent id="start"/><parallelGateway id="fork"/>
            <intermediateCatchEvent id="w1"><signalEventDefinition signalRef="sigGo"/></intermediateCatchEvent>
            <intermediateCatchEvent id="w2"><signalEventDefinition signalRef="sigGo"/></intermediateCatchEvent>
            <endEvent id="e1"/><endEvent id="e2"/>
            {Flow("f0", "start", "fork")}{Flow("f1", "fork", "w1")}{Flow("f2", "fork", "w2")}
            {Flow("f3", "w1", "e1")}{Flow("f4", "w2", "e2")}
            """, Definitions);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(2, session.Snapshot.Subscriptions.Count);
        await session.BroadcastSignalAsync("Go", cancellationToken: ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
    }

    [Fact]
    public async Task ThrownSignalIsCaughtInsideTheInstance()
    {
        var document = Process($"""
            <startEvent id="start"/><parallelGateway id="fork"/>
            <intermediateCatchEvent id="listen"><signalEventDefinition signalRef="sigGo"/></intermediateCatchEvent>
            <task id="work"/>
            <intermediateThrowEvent id="shout"><signalEventDefinition signalRef="sigGo"/></intermediateThrowEvent>
            <endEvent id="e1"/><endEvent id="e2"/>
            {Flow("f0", "start", "fork")}{Flow("f1", "fork", "listen")}{Flow("f2", "fork", "work")}
            {Flow("f3", "work", "shout")}{Flow("f4", "shout", "e1")}{Flow("f5", "listen", "e2")}
            """, Definitions);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("e2"));
    }

    [Fact]
    public async Task EventBasedGatewayTakesFirstEventAndClosesOthers()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <eventBasedGateway id="race"/>
            <intermediateCatchEvent id="paid"><messageEventDefinition messageRef="msgPaid"/></intermediateCatchEvent>
            <intermediateCatchEvent id="timeout">{Timer("PT30M")}</intermediateCatchEvent>
            <receiveTask id="receive" name="Cancelled"/>
            <endEvent id="ok"/><endEvent id="late"/><endEvent id="gone"/>
            {Flow("f0", "start", "race")}
            {Flow("g1", "race", "paid")}{Flow("g2", "race", "timeout")}{Flow("g3", "race", "receive")}
            {Flow("f1", "paid", "ok")}{Flow("f2", "timeout", "late")}{Flow("f3", "receive", "gone")}
            """, Definitions);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(3, session.Snapshot.Subscriptions.Count);
        await session.AdvanceTimeAsync(TimeSpan.FromHours(1), ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("late"));
        Assert.Equal(0, session.Snapshot.Visits("ok"));
        Assert.Equal(1, session.Snapshot.Traversals("g2"));
        Assert.Equal(2, session.Journal.Count(entry => entry.Kind == SimulationJournalEntryKind.SubscriptionClosed && entry.Detail == "raceLost"));
    }

    [Fact]
    public async Task EventBasedGatewayCanCompleteReceiveTask()
    {
        var document = Process($"""
            <startEvent id="start"/><eventBasedGateway id="race"/>
            <intermediateCatchEvent id="timeout">{Timer("PT30M")}</intermediateCatchEvent>
            <receiveTask id="receive" messageRef="msgPaid"/>
            <endEvent id="late"/><endEvent id="ok"/>
            {Flow("f0", "start", "race")}{Flow("g1", "race", "timeout")}{Flow("g2", "race", "receive")}
            {Flow("f1", "timeout", "late")}{Flow("f2", "receive", "ok")}
            """, Definitions);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        await session.PublishMessageAsync("msgPaid", Vars(("ref", "R1")), ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("ok"));
        Assert.Equal("R1", session.Snapshot.Variables["ref"].GetString());
    }

    [Fact]
    public async Task ReceiveTaskWaitsForItsMessage()
    {
        var document = Process($"""
            <startEvent id="start"/><receiveTask id="receive" messageRef="msgPaid"/><endEvent id="end"/>
            {Flow("f0", "start", "receive")}{Flow("f1", "receive", "end")}
            """, Definitions);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(SimulationActivityState.Waiting, Assert.Single(session.Snapshot.Activities.Values).State);
        await session.PublishMessageAsync("Paid", cancellationToken: ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
    }

    [Fact]
    public async Task LinkEventsJumpWithinTheProcess()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <intermediateThrowEvent id="go"><linkEventDefinition name="L"/></intermediateThrowEvent>
            <intermediateCatchEvent id="land"><linkEventDefinition name="L"/></intermediateCatchEvent>
            <endEvent id="end"/>
            {Flow("f0", "start", "go")}{Flow("f1", "land", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("land"));
    }

    [Fact]
    public async Task TerminateEndEventEndsEveryBranch()
    {
        var document = Process($"""
            <startEvent id="start"/><parallelGateway id="fork"/>
            <userTask id="slow"/>
            <endEvent id="stop"><terminateEventDefinition/></endEvent>
            <endEvent id="end"/>
            {Flow("f0", "start", "fork")}{Flow("f1", "fork", "slow")}{Flow("f2", "fork", "stop")}{Flow("f3", "slow", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Terminated, session.Snapshot.Status);
        Assert.Empty(session.Snapshot.Tokens);
        Assert.Empty(session.Snapshot.Activities);
        Assert.Contains(session.Journal, entry => entry.Kind == SimulationJournalEntryKind.ActivityCancelled && entry.ElementId == "slow");
    }

    [Fact]
    public async Task MessageStartEventCanBeChosenExplicitly()
    {
        var document = Process($"""
            <startEvent id="byMessage"><messageEventDefinition messageRef="msgPaid"/></startEvent>
            <endEvent id="end"/>
            {Flow("f0", "byMessage", "end")}
            """, Definitions);
        await using var session = SimulationSession.Create(document);
        var ct = TestContext.Current.CancellationToken;

        Assert.False((await session.StartAsync(cancellationToken: ct)).Accepted);
        Assert.True((await session.StartAsync("byMessage", cancellationToken: ct)).Accepted);
        await session.RunAsync(cancellationToken: ct);
        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
    }
}
