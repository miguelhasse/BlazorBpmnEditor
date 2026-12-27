using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class BoundaryEventTests
{
    private const string Definitions = """
        <message id="msgPing" name="Ping"/>
        <error id="errFail" errorCode="E42"/>
        <escalation id="escLate" escalationCode="LATE"/>
        """;

    private const string Timer = """<timerEventDefinition><timeDuration xsi:type="tFormalExpression">PT1H</timeDuration></timerEventDefinition>""";

    [Fact]
    public async Task InterruptingTimerCancelsTheActivity()
    {
        var document = Process($"""
            <startEvent id="start"/><userTask id="review"/>
            <boundaryEvent id="expire" attachedToRef="review">{Timer}</boundaryEvent>
            <endEvent id="done"/><endEvent id="expired"/>
            {Flow("f0", "start", "review")}{Flow("f1", "review", "done")}{Flow("f2", "expire", "expired")}
            """);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        await session.AdvanceTimeAsync(TimeSpan.FromHours(2), ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("expired"));
        Assert.Equal(0, session.Snapshot.Visits("done"));
        Assert.Contains(session.Journal, entry => entry.Kind == SimulationJournalEntryKind.ActivityCancelled && entry.ElementId == "review");
    }

    [Fact]
    public async Task CompletingTheActivityClosesBoundarySubscriptions()
    {
        var document = Process($"""
            <startEvent id="start"/><userTask id="review"/>
            <boundaryEvent id="expire" attachedToRef="review">{Timer}</boundaryEvent>
            <endEvent id="done"/><endEvent id="expired"/>
            {Flow("f0", "start", "review")}{Flow("f1", "review", "done")}{Flow("f2", "expire", "expired")}
            """);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        await session.CompleteActivityAsync(session.Snapshot.Waiting("review").Id, cancellationToken: ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Empty(session.Snapshot.Subscriptions);
    }

    [Fact]
    public async Task NonInterruptingMessageSpawnsParallelTokenRepeatedly()
    {
        var document = Process($"""
            <startEvent id="start"/><userTask id="review"/>
            <boundaryEvent id="ping" attachedToRef="review" cancelActivity="false"><messageEventDefinition messageRef="msgPing"/></boundaryEvent>
            <task id="notify"/>
            <endEvent id="done"/><endEvent id="notified"/>
            {Flow("f0", "start", "review")}{Flow("f1", "review", "done")}{Flow("f2", "ping", "notify")}{Flow("f3", "notify", "notified")}
            """, Definitions);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        await session.PublishMessageAsync("Ping", cancellationToken: ct);
        await session.RunAsync(cancellationToken: ct);
        await session.PublishMessageAsync("Ping", cancellationToken: ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Waiting, session.Snapshot.Status);
        Assert.Equal(2, session.Snapshot.Visits("notified"));
        var review = session.Snapshot.Waiting("review");
        await session.CompleteActivityAsync(review.Id, cancellationToken: ct);
        await session.RunAsync(cancellationToken: ct);
        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
    }

    [Fact]
    public async Task FailedActivityIsCaughtByErrorBoundary()
    {
        var document = Process($"""
            <startEvent id="start"/><serviceTask id="call"/>
            <boundaryEvent id="onError" attachedToRef="call"><errorEventDefinition errorRef="errFail"/></boundaryEvent>
            <endEvent id="done"/><endEvent id="failed"/>
            {Flow("f0", "start", "call")}{Flow("f1", "call", "done")}{Flow("f2", "onError", "failed")}
            """, Definitions);
        var handler = new MockSimulationActivityHandler().Enqueue("call", SimulationActivityOutcome.Fail("E42"));

        await using var session = await StartedAsync(document, new SimulationOptions { ActivityHandler = handler });

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("failed"));
        Assert.Contains(session.Journal, entry => entry.Kind == SimulationJournalEntryKind.ErrorCaught && entry.Detail == "E42");
    }

    [Fact]
    public async Task UncaughtErrorFaultsTheInstance()
    {
        var document = Process($"""
            <startEvent id="start"/><userTask id="call"/>
            <boundaryEvent id="onError" attachedToRef="call"><errorEventDefinition errorRef="errFail"/></boundaryEvent>
            <endEvent id="done"/><endEvent id="failed"/>
            {Flow("f0", "start", "call")}{Flow("f1", "call", "done")}{Flow("f2", "onError", "failed")}
            """, Definitions);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        await session.FailActivityAsync(session.Snapshot.Waiting("call").Id, "OTHER", ct);

        Assert.Equal(SimulationStatus.Faulted, session.Snapshot.Status);
        Assert.Equal(SimulationDiagnosticCodes.UncaughtError, Assert.Single(session.Snapshot.Incidents).Code);
        Assert.False((await session.StepAsync(ct)).Accepted);
    }

    [Fact]
    public async Task ErrorEndEventPropagatesToEnclosingSubProcessBoundary()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <subProcess id="outer">
              <startEvent id="os"/>
              <subProcess id="inner">
                <startEvent id="is"/>
                <parallelGateway id="fork"/>
                <userTask id="pending"/>
                <endEvent id="boom"><errorEventDefinition errorRef="errFail"/></endEvent>
                {Flow("i0", "is", "fork")}{Flow("i1", "fork", "pending")}{Flow("i2", "fork", "boom")}
              </subProcess>
              <endEvent id="oe"/>
              {Flow("o0", "os", "inner")}{Flow("o1", "inner", "oe")}
            </subProcess>
            <boundaryEvent id="caught" attachedToRef="outer"><errorEventDefinition errorRef="errFail"/></boundaryEvent>
            <endEvent id="done"/><endEvent id="handled"/>
            {Flow("f0", "start", "outer")}{Flow("f1", "outer", "done")}{Flow("f2", "caught", "handled")}
            """, Definitions);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("handled"));
        Assert.Equal(0, session.Snapshot.Visits("done"));
        Assert.Single(session.Snapshot.Scopes);
        Assert.Contains(session.Journal, entry => entry.Kind == SimulationJournalEntryKind.ActivityCancelled && entry.ElementId == "pending");
        Assert.Equal(2, session.Journal.Count(entry => entry.Kind == SimulationJournalEntryKind.ScopeCancelled));
    }

    [Fact]
    public async Task NonInterruptingEscalationContinuesTheSubProcess()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <subProcess id="sub">
              <startEvent id="ss"/>
              <intermediateThrowEvent id="raise"><escalationEventDefinition escalationRef="escLate"/></intermediateThrowEvent>
              <endEvent id="se"/>
              {Flow("s0", "ss", "raise")}{Flow("s1", "raise", "se")}
            </subProcess>
            <boundaryEvent id="watch" attachedToRef="sub" cancelActivity="false"><escalationEventDefinition escalationRef="escLate"/></boundaryEvent>
            <endEvent id="done"/><endEvent id="escalated"/>
            {Flow("f0", "start", "sub")}{Flow("f1", "sub", "done")}{Flow("f2", "watch", "escalated")}
            """, Definitions);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("escalated"));
        Assert.Equal(1, session.Snapshot.Visits("done"));
    }

    [Fact]
    public async Task UncaughtEscalationIsJournaledAndExecutionContinues()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <intermediateThrowEvent id="raise"><escalationEventDefinition escalationRef="escLate"/></intermediateThrowEvent>
            <endEvent id="end"/>
            {Flow("f0", "start", "raise")}{Flow("f1", "raise", "end")}
            """, Definitions);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Contains(session.Journal, entry => entry.Kind == SimulationJournalEntryKind.EscalationUnhandled);
    }
}
