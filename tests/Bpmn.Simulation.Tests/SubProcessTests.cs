using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class SubProcessTests
{
    [Fact]
    public async Task NestedSubProcessesOpenAndCloseScopes()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <subProcess id="outer">
              <startEvent id="os"/>
              <subProcess id="inner">
                <startEvent id="is"/><userTask id="deep"/><endEvent id="ie"/>
                {Flow("i0", "is", "deep")}{Flow("i1", "deep", "ie")}
              </subProcess>
              <endEvent id="oe"/>
              {Flow("o0", "os", "inner")}{Flow("o1", "inner", "oe")}
            </subProcess>
            <endEvent id="end"/>
            {Flow("f0", "start", "outer")}{Flow("f1", "outer", "end")}
            """);
        await using var session = await StartedAsync(document);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(3, session.Snapshot.Scopes.Count);
        var deep = session.Snapshot.Waiting("deep");
        var scope = session.Snapshot.Scopes[deep.ScopeId];
        Assert.Equal(SimulationScopeKind.SubProcess, scope.Kind);
        Assert.Equal("inner", scope.ContainerId);

        await session.CompleteActivityAsync(deep.Id, Vars(("result", "ok")), ct);
        await session.RunAsync(cancellationToken: ct);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Single(session.Snapshot.Scopes);
        Assert.Equal("ok", session.Snapshot.Variables["result"].GetString());
        Assert.Equal(3, session.Journal.Count(entry => entry.Kind == SimulationJournalEntryKind.ScopeCompleted));
    }

    [Fact]
    public async Task TerminateInsideSubProcessEndsOnlyThatScope()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <subProcess id="sub">
              <startEvent id="ss"/><parallelGateway id="fork"/><userTask id="slow"/>
              <endEvent id="stop"><terminateEventDefinition/></endEvent>
              {Flow("s0", "ss", "fork")}{Flow("s1", "fork", "slow")}{Flow("s2", "fork", "stop")}
            </subProcess>
            <endEvent id="end"/>
            {Flow("f0", "start", "sub")}{Flow("f1", "sub", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(1, session.Snapshot.Visits("end"));
    }

    [Fact]
    public async Task CancellingTheInstancePropagatesThroughNestedScopes()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <subProcess id="sub">
              <startEvent id="ss"/><userTask id="deep"/><endEvent id="se"/>
              {Flow("s0", "ss", "deep")}{Flow("s1", "deep", "se")}
            </subProcess>
            <endEvent id="end"/>
            {Flow("f0", "start", "sub")}{Flow("f1", "sub", "end")}
            """);
        await using var session = await StartedAsync(document);

        var result = await session.CancelAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Accepted);
        Assert.Equal(SimulationStatus.Cancelled, session.Snapshot.Status);
        Assert.Empty(session.Snapshot.Tokens);
        Assert.Empty(session.Snapshot.Activities);
        Assert.Single(session.Snapshot.Scopes);
        Assert.Contains(result.Entries, entry => entry.Kind == SimulationJournalEntryKind.ActivityCancelled && entry.ElementId == "deep");
        Assert.Contains(result.Entries, entry => entry.Kind == SimulationJournalEntryKind.ScopeCancelled);
    }

    private static readonly string CallDefinitions = $"""
        <process id="parent" isExecutable="true">
          <startEvent id="start"/><callActivity id="call" calledElement="child"/><endEvent id="end"/>
          {Flow("f0", "start", "call")}{Flow("f1", "call", "end")}
        </process>
        <process id="child" isExecutable="false">
          <startEvent id="cs"/><serviceTask id="compute"/><endEvent id="ce"/>
          {Flow("c0", "cs", "compute")}{Flow("c1", "compute", "ce")}
        </process>
        """;

    [Fact]
    public async Task CallActivityRunsCalledProcessWithVariableCopies()
    {
        var handler = new MockSimulationActivityHandler().Enqueue("compute", SimulationActivityOutcome.Complete(Vars(("total", 42))));

        await using var session = await StartedAsync(
            Definitions(CallDefinitions),
            new SimulationOptions { ProcessId = "parent", ActivityHandler = handler },
            variables: Vars(("input", 1)));

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Equal(42, session.Snapshot.Variables["total"].GetInt64());
        Assert.Contains(session.Journal, entry => entry.Kind == SimulationJournalEntryKind.ScopeStarted && entry.Detail == "CalledProcess");
    }

    [Fact]
    public async Task CallActivityResolvesProcessesFromOtherDocuments()
    {
        var parent = Definitions($"""
            <process id="parent" isExecutable="true">
              <startEvent id="start"/><callActivity id="call" calledElement="external"/><endEvent id="end"/>
              {Flow("f0", "start", "call")}{Flow("f1", "call", "end")}
            </process>
            """);
        var library = Process($"""
            <startEvent id="es"/><userTask id="approve"/><endEvent id="ee"/>
            {Flow("e0", "es", "approve")}{Flow("e1", "approve", "ee")}
            """, id: "external");
        var options = new SimulationOptions { ProcessResolver = new DocumentSimulationProcessResolver(library) };

        await using var session = await StartedAsync(parent, options);
        Assert.Equal(SimulationStatus.Waiting, session.Snapshot.Status);
        await session.CompleteActivityAsync(session.Snapshot.Waiting("approve").Id, cancellationToken: TestContext.Current.CancellationToken);
        await session.RunAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
    }

    [Fact]
    public async Task UnresolvedCallActivityFaultsExplicitly()
    {
        var document = Process($"""
            <startEvent id="start"/><callActivity id="call" calledElement="missing"/><endEvent id="end"/>
            {Flow("f0", "start", "call")}{Flow("f1", "call", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Equal(SimulationStatus.Faulted, session.Snapshot.Status);
        Assert.Equal(SimulationDiagnosticCodes.CallTargetUnresolved, Assert.Single(session.Snapshot.Incidents).Code);
    }
}
