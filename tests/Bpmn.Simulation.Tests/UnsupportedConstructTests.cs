using Hasseware.Bpmn.Simulation.Journal;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class UnsupportedConstructTests
{
    [Fact]
    public async Task ReachingUnsupportedElementFaultsWithItsDiagnostic()
    {
        var document = Process($"""
            <startEvent id="start"/><complexGateway id="complex"/><endEvent id="end"/>
            {Flow("f0", "start", "complex")}{Flow("f1", "complex", "end")}
            """);
        await using var session = SimulationSession.Create(document);

        var warning = Assert.Single(session.Compilation.Diagnostics, diagnostic => diagnostic.ElementId == "complex");
        Assert.Equal(SimulationDiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(SimulationDiagnosticCodes.UnsupportedElement, warning.Code);

        await session.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
        await session.RunAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(SimulationStatus.Faulted, session.Snapshot.Status);
        var incident = Assert.Single(session.Snapshot.Incidents);
        Assert.Equal(SimulationDiagnosticCodes.UnsupportedElement, incident.Code);
        Assert.Equal(SimulationDiagnosticSeverity.Error, incident.Severity);
        Assert.Equal(1, session.Snapshot.Visits("start"));
    }

    [Fact]
    public async Task RejectUnsupportedConstructsRefusesToStart()
    {
        var document = Process($"""
            <startEvent id="start"/><transaction id="tx"><startEvent id="ts"/></transaction><endEvent id="end"/>
            {Flow("f0", "start", "tx")}{Flow("f1", "tx", "end")}
            """);
        await using var session = SimulationSession.Create(document, new SimulationOptions { RejectUnsupportedConstructs = true });

        var result = await session.StartAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(result.Accepted);
        Assert.True(session.Compilation.HasUnsupportedConstructs);
        Assert.Equal(0, session.Position);
    }

    [Theory]
    [InlineData("""<intermediateCatchEvent id="x"><conditionalEventDefinition><condition xsi:type="tFormalExpression">${a}</condition></conditionalEventDefinition></intermediateCatchEvent>""", SimulationDiagnosticCodes.UnsupportedEventDefinition)]
    [InlineData("""<intermediateCatchEvent id="x"><timerEventDefinition><timeCycle xsi:type="tFormalExpression">R3/PT1H</timeCycle></timerEventDefinition></intermediateCatchEvent>""", SimulationDiagnosticCodes.UnsupportedTimer)]
    [InlineData("""<adHocSubProcess id="x"/>""", SimulationDiagnosticCodes.UnsupportedElement)]
    [InlineData("""<eventBasedGateway id="x" instantiate="true"/>""", SimulationDiagnosticCodes.UnsupportedElement)]
    public void UnsupportedConstructsAreReportedAtCompileTime(string element, string code)
    {
        var document = Process($"""
            <startEvent id="start"/>{element}<endEvent id="end"/>
            {Flow("f0", "start", "x")}{Flow("f1", "x", "end")}
            """);

        var compilation = SimulationCompiler.Compile(document);

        Assert.False(compilation.HasErrors);
        Assert.Contains(compilation.Diagnostics, diagnostic => diagnostic.ElementId == "x" && diagnostic.Code == code);
    }

    [Fact]
    public async Task EventSubProcessBlocksItsScopeExplicitly()
    {
        var document = Process($"""
            <startEvent id="start"/><endEvent id="end"/>{Flow("f0", "start", "end")}
            <subProcess id="handler" triggeredByEvent="true"><startEvent id="hs"/></subProcess>
            """);
        await using var session = SimulationSession.Create(document);

        var result = await session.StartAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(result.Accepted);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ElementId == "handler");
    }

    [Fact]
    public async Task StructuralErrorsPreventStarting()
    {
        var document = Process($"""<task id="t"/><endEvent id="end"/>{Flow("f0", "t", "end")}""");
        await using var session = SimulationSession.Create(document);

        Assert.True(session.Compilation.HasErrors);
        Assert.Contains(session.Compilation.Diagnostics, diagnostic => diagnostic.Code == SimulationDiagnosticCodes.NoStartEvent);
        Assert.False((await session.StartAsync(cancellationToken: TestContext.Current.CancellationToken)).Accepted);
    }

    [Fact]
    public void MissingProcessIsReported()
    {
        var compilation = SimulationCompiler.Compile(Process("""<startEvent id="s"/>"""), "nope");

        Assert.True(compilation.HasErrors);
        Assert.Null(compilation.ProcessId);
        Assert.Equal(SimulationDiagnosticCodes.ProcessNotFound, Assert.Single(compilation.Diagnostics).Code);
    }

    [Fact]
    public async Task ScriptsAreNeverExecuted()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <scriptTask id="script" scriptFormat="javascript"><script>throw new Error("must not run")</script></scriptTask>
            <endEvent id="end"/>
            {Flow("f0", "start", "script")}{Flow("f1", "script", "end")}
            """);

        await using var session = await StartedAsync(document);

        Assert.Contains(session.Compilation.Diagnostics, diagnostic => diagnostic.Code == SimulationDiagnosticCodes.ScriptNotExecuted);
        Assert.Equal(SimulationStatus.Completed, session.Snapshot.Status);
        Assert.Contains(session.Journal, entry => entry.Kind == SimulationJournalEntryKind.ScriptSkipped);
    }
}
