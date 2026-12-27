using System.Text.Json;

using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class SessionTests
{
    private const string Definitions = """<message id="msgGo" name="Go"/>""";

    private static readonly string ParallelBody = $"""
        <startEvent id="start"/>
        <parallelGateway id="fork"/><parallelGateway id="join"/>
        <task id="a"/><userTask id="b"/><serviceTask id="c"/>
        <intermediateCatchEvent id="wait"><messageEventDefinition messageRef="msgGo"/></intermediateCatchEvent>
        <exclusiveGateway id="xor"/>
        <endEvent id="e1"/><endEvent id="e2"/>
        {Flow("f0", "start", "fork")}
        {Flow("fa", "fork", "a")}{Flow("fb", "fork", "b")}{Flow("fc", "fork", "c")}
        {Flow("ja", "a", "join")}{Flow("jb", "b", "join")}{Flow("jc", "c", "join")}
        {Flow("f1", "join", "wait")}{Flow("f2", "wait", "xor")}
        {Flow("x1", "xor", "e1", "${route == 'one'}")}{Flow("x2", "xor", "e2", "${route == 'two'}")}
        """;

    private static async Task<SimulationSession> DriveAsync(string route = "two")
    {
        var ct = TestContext.Current.CancellationToken;
        var session = await StartedAsync(Process(ParallelBody, Definitions));
        await session.CompleteActivityAsync(session.Snapshot.Waiting("b").Id, Vars(("reviewed", true)), ct);
        await session.RunAsync(cancellationToken: ct);
        await session.PublishMessageAsync("Go", Vars(("route", route)), ct);
        await session.RunAsync(cancellationToken: ct);
        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        return session;
    }

    private static string Json(IEnumerable<SimulationTransition> transitions) => SimulationJournalSerializer.Serialize(transitions);

    [Fact]
    public async Task IdenticalInputsProduceIdenticalJournals()
    {
        await using var first = await DriveAsync();
        await using var second = await DriveAsync();

        Assert.Equal(Json(first.Transitions), Json(second.Transitions));
        Assert.Equal(SimulationJournalSerializer.Serialize(first.Snapshot), SimulationJournalSerializer.Serialize(second.Snapshot));
    }

    [Fact]
    public async Task TokensAreScheduledInCreationOrder()
    {
        await using var session = await DriveAsync();

        var arrivals = session.Journal.Where(entry => entry.Kind == SimulationJournalEntryKind.TokenArrived && entry.ElementId is "a" or "b" or "c")
            .Select(entry => entry.ElementId);
        Assert.Equal(["a", "b", "c"], arrivals);
        var sequences = session.Journal.Select(entry => entry.Sequence).ToList();
        Assert.Equal(Enumerable.Range(1, sequences.Count).Select(value => (long)value), sequences);
        Assert.Equal(Enumerable.Range(1, session.Transitions.Length).Select(value => (long)value), session.Transitions.Select(transition => transition.Number));
    }

    [Fact]
    public async Task ReplayReproducesTheTimelineWithoutHostServices()
    {
        await using var session = await DriveAsync();

        var replay = await session.ReplayAsync(TestContext.Current.CancellationToken);

        Assert.True(replay.IsEquivalent);
        Assert.Equal(session.Position, replay.TransitionsReplayed);
    }

    [Fact]
    public async Task RestoreRebuildsSessionFromSerializedJournal()
    {
        await using var session = await DriveAsync();
        var json = Json(session.Transitions);
        var throwing = new SimulationOptions { ActivityHandler = new ThrowingHandler() };

        await using var restored = await SimulationSession.RestoreAsync(
            Process(ParallelBody, Definitions),
            SimulationJournalSerializer.Deserialize(json),
            throwing,
            TestContext.Current.CancellationToken);

        Assert.Equal(SimulationJournalSerializer.Serialize(session.Snapshot), SimulationJournalSerializer.Serialize(restored.Snapshot));
        Assert.Equal(json, Json(restored.Transitions));
    }

    [Fact]
    public async Task RestoreRejectsRecordingsThatDoNotMatchTheDocument()
    {
        await using var session = await DriveAsync();
        var other = Process($"""<startEvent id="start"/><endEvent id="end"/>{Flow("f0", "start", "end")}""");

        await Assert.ThrowsAnyAsync<Exception>(() => SimulationSession.RestoreAsync(other, session.Transitions, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SeekReconstructsEarlierStatesAndStepRedoesRecordedTransitions()
    {
        await using var session = await DriveAsync();
        var ct = TestContext.Current.CancellationToken;
        var head = session.Position;
        var final = SimulationJournalSerializer.Serialize(session.Snapshot);
        var middle = head / 2;
        var expectedMiddle = SimulationJournalSerializer.Serialize(await session.GetSnapshotAtAsync(middle, ct));

        var seeked = await session.SeekAsync(middle, ct);

        Assert.Equal(middle, session.Position);
        Assert.Equal(head, session.Head);
        Assert.Equal(expectedMiddle, SimulationJournalSerializer.Serialize(seeked));
        Assert.Equal(SimulationStatus.NotStarted, (await session.GetSnapshotAtAsync(0, ct)).Status);

        await session.RunAsync(cancellationToken: ct);
        Assert.Equal(head, session.Position);
        Assert.Equal(final, SimulationJournalSerializer.Serialize(session.Snapshot));
    }

    [Fact]
    public async Task CommandAfterSeekTruncatesTheFuture()
    {
        await using var session = await DriveAsync("one");
        var ct = TestContext.Current.CancellationToken;
        var published = session.Transitions.First(transition => transition.Input.Kind == SimulationInputKind.PublishMessage);

        await session.SeekAsync(published.Number - 1, ct);
        await session.PublishMessageAsync("Go", Vars(("route", "two")), ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(session.Position, session.Head);
        Assert.Equal(1, session.Snapshot.Visits("e2"));
        Assert.Equal(0, session.Snapshot.Visits("e1"));
        Assert.True((await session.ReplayAsync(ct)).IsEquivalent);
    }

    [Fact]
    public async Task SnapshotsAreImmutable()
    {
        await using var session = await StartedAsync(Process(ParallelBody, Definitions));
        var before = session.Snapshot;
        var serialized = SimulationJournalSerializer.Serialize(before);

        await session.CompleteActivityAsync(before.Waiting("b").Id, Vars(("x", 1)), TestContext.Current.CancellationToken);
        await session.RunAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotSame(before, session.Snapshot);
        Assert.Equal(serialized, SimulationJournalSerializer.Serialize(before));
        Assert.False(before.Variables.ContainsKey("x"));
    }

    [Fact]
    public async Task PauseStopsRunAndResumeContinues()
    {
        await using var session = SimulationSession.Create(Process(ParallelBody, Definitions));
        var ct = TestContext.Current.CancellationToken;
        await session.StartAsync(cancellationToken: ct);

        session.Pause();
        var paused = await session.RunAsync(cancellationToken: ct);
        Assert.Equal(SimulationStopReason.Paused, paused.StopReason);
        Assert.Equal(0, paused.TransitionsExecuted);
        Assert.True((await session.StepAsync(ct)).Accepted);

        var resumed = await session.ResumeAsync(cancellationToken: ct);
        Assert.False(session.IsPaused);
        Assert.Equal(SimulationStopReason.Waiting, resumed.StopReason);
    }

    [Fact]
    public async Task RunHonoursStepBudget()
    {
        await using var session = SimulationSession.Create(Process(ParallelBody, Definitions));
        var ct = TestContext.Current.CancellationToken;
        await session.StartAsync(cancellationToken: ct);

        var run = await session.RunAsync(3, ct);

        Assert.Equal(SimulationStopReason.StepBudgetReached, run.StopReason);
        Assert.Equal(4, session.Position);
    }

    [Fact]
    public async Task ResetRestoresInitialStateAndScriptedServices()
    {
        var handler = new MockSimulationActivityHandler().Enqueue("c", SimulationActivityOutcome.Complete(Vars(("first", true))));
        await using var session = await StartedAsync(Process(ParallelBody, Definitions), new SimulationOptions { ActivityHandler = handler });
        Assert.True(session.Snapshot.Variables.ContainsKey("first"));

        await session.ResetAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, session.Position);
        Assert.Empty(session.Transitions);
        Assert.Equal(SimulationStatus.NotStarted, session.Snapshot.Status);

        await session.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
        await session.RunAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(session.Snapshot.Variables.ContainsKey("first"));
    }

    [Fact]
    public async Task TransitionLimitFaultsInfiniteLoops()
    {
        var document = Process($"""
            <startEvent id="start"/><exclusiveGateway id="spin"/><task id="t"/>
            {Flow("f0", "start", "spin")}{Flow("f1", "spin", "t")}{Flow("f2", "t", "spin")}
            """);
        var options = new SimulationOptions { Limits = SimulationLimits.Default with { MaxTransitions = 50 } };

        await using var session = await StartedAsync(document, options);

        Assert.Equal(SimulationStatus.Faulted, session.Snapshot.Status);
        Assert.Equal(SimulationDiagnosticCodes.TransitionLimit, Assert.Single(session.Snapshot.Incidents).Code);
        Assert.Equal(51, session.Position);
    }

    [Fact]
    public async Task TokenLimitFaultsRunawayForks()
    {
        var options = new SimulationOptions { Limits = SimulationLimits.Default with { MaxTokens = 2 } };

        await using var session = await StartedAsync(Process(ParallelBody, Definitions), options);

        Assert.Equal(SimulationStatus.Faulted, session.Snapshot.Status);
        Assert.Equal(SimulationDiagnosticCodes.TokenLimit, Assert.Single(session.Snapshot.Incidents).Code);
    }

    [Fact]
    public async Task HostFailuresAreRecordedAndReplayed()
    {
        var document = Process($"""<startEvent id="start"/><serviceTask id="call"/><endEvent id="end"/>{Flow("f0", "start", "call")}{Flow("f1", "call", "end")}""");

        await using var session = await StartedAsync(document, new SimulationOptions { ActivityHandler = new ThrowingHandler() });

        Assert.Equal(SimulationStatus.Faulted, session.Snapshot.Status);
        Assert.Equal(SimulationDiagnosticCodes.HostFailure, Assert.Single(session.Snapshot.Incidents).Code);
        Assert.Contains(session.Transitions[^1].HostResponses, response => response.Failure is not null);
        Assert.True((await session.ReplayAsync(TestContext.Current.CancellationToken)).IsEquivalent);
    }

    [Fact]
    public async Task ConcurrentCommandsAreSerialized()
    {
        var body = $"""
            <startEvent id="start"/>
            <userTask id="u">
              <multiInstanceLoopCharacteristics isSequential="false">
                <loopCardinality xsi:type="tFormalExpression">20</loopCardinality>
              </multiInstanceLoopCharacteristics>
            </userTask>
            <endEvent id="end"/>
            {Flow("f0", "start", "u")}{Flow("f1", "u", "end")}
            """;
        await using var session = await StartedAsync(Process(body));
        var ct = TestContext.Current.CancellationToken;
        var waiting = session.Snapshot.Activities.Values.Where(activity => activity.State == SimulationActivityState.Waiting).ToList();

        var results = await Task.WhenAll(waiting.Select(activity => Task.Run(() => session.CompleteActivityAsync(activity.Id, cancellationToken: ct), ct))
            .Concat(Enumerable.Range(0, 10).Select(_ => Task.Run(() => session.CompleteActivityAsync(waiting[0].Id, cancellationToken: ct), ct))));
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(20, results.Count(result => result.Accepted));
        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(Enumerable.Range(1, (int)session.Position).Select(value => (long)value), session.Transitions.Select(transition => transition.Number));
        Assert.True((await session.ReplayAsync(ct)).IsEquivalent);
    }

    [Fact]
    public async Task DisposedSessionRejectsFurtherUse()
    {
        var session = await StartedAsync(Process(ParallelBody, Definitions));

        await session.DisposeAsync();
        await session.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.StepAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.RunAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(session.Transitions);
    }

    [Fact]
    public async Task CancellationTokenAbortsWithoutRecordingPartialTransitions()
    {
        var handler = new BlockingHandler();
        var document = Process($"""<startEvent id="start"/><serviceTask id="call"/><endEvent id="end"/>{Flow("f0", "start", "call")}{Flow("f1", "call", "end")}""");
        await using var session = SimulationSession.Create(document, new SimulationOptions { ActivityHandler = handler });
        await session.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();

        var run = session.RunAsync(cancellationToken: cancellation.Token);
        await handler.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var position = session.Position;
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        Assert.Equal(position, session.Position);
        Assert.Equal(position, session.Head);
        Assert.True((await session.ReplayAsync(TestContext.Current.CancellationToken)).IsEquivalent);
    }

    [Fact]
    public async Task CommandsAreRejectedWithDiagnosticsInsteadOfThrowing()
    {
        await using var session = SimulationSession.Create(Process(ParallelBody, Definitions));
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(SimulationDiagnosticCodes.CommandRejected, Assert.Single((await session.StepAsync(ct)).Diagnostics).Code);
        await session.StartAsync(cancellationToken: ct);
        Assert.False((await session.StartAsync(cancellationToken: ct)).Accepted);
        Assert.Equal(SimulationDiagnosticCodes.UnknownTarget, Assert.Single((await session.CompleteActivityAsync(999, cancellationToken: ct)).Diagnostics).Code);
        Assert.False((await session.AdvanceTimeAsync(DateTimeOffset.UnixEpoch.AddDays(-1), ct)).Accepted);
        Assert.Equal(1, session.Position);
    }

    private sealed class ThrowingHandler : ISimulationActivityHandler
    {
        public ValueTask<SimulationActivityOutcome> HandleAsync(SimulationActivityContext context, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Service unavailable.");
    }

    private sealed class BlockingHandler : ISimulationActivityHandler
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask<SimulationActivityOutcome> HandleAsync(SimulationActivityContext context, CancellationToken cancellationToken)
        {
            Entered.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return SimulationActivityOutcome.Complete();
        }
    }
}
