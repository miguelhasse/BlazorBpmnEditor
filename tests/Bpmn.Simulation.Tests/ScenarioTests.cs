using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;
using Hasseware.Bpmn.Simulation.Scenarios;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class ScenarioTests
{
    private static readonly string Body = $"""
        <startEvent id="start"/>
        <userTask id="review"/>
        <exclusiveGateway id="decide"/>
        <serviceTask id="charge"/>
        <intermediateCatchEvent id="shipped"><messageEventDefinition messageRef="msgShipped"/></intermediateCatchEvent>
        <intermediateCatchEvent id="cool"><timerEventDefinition><timeDuration xsi:type="tFormalExpression">P1D</timeDuration></timerEventDefinition></intermediateCatchEvent>
        <endEvent id="done"/><endEvent id="rejected"/>
        {Flow("f0", "start", "review")}{Flow("f1", "review", "decide")}
        {Flow("accept", "decide", "charge")}{Flow("reject", "decide", "rejected")}
        {Flow("f2", "charge", "shipped")}{Flow("f3", "shipped", "cool")}{Flow("f4", "cool", "done")}
        """;

    private const string Definitions = """<message id="msgShipped" name="Shipped"/>""";

    private static SimulationScenario Scenario() => new()
    {
        Name = "Happy path",
        StartTime = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
        Variables = SimulationValue.Freeze(Vars(("customer", "ACME"))),
        Decisions = [new SimulationScenarioDecision("decide", ["accept"])],
        ActivityOutcomes =
        [
            new SimulationScenarioActivityOutcome("review", SimulationActivityOutcomeKind.Complete) { Variables = SimulationValue.Freeze(Vars(("approved", true))) },
            new SimulationScenarioActivityOutcome("charge", SimulationActivityOutcomeKind.Delay) { Delay = TimeSpan.FromHours(2), Variables = SimulationValue.Freeze(Vars(("receipt", "R-1"))) },
        ],
        Events =
        [
            new SimulationScenarioEvent(SimulationScenarioEventKind.AdvanceTime) { Duration = TimeSpan.FromHours(2) },
            new SimulationScenarioEvent(SimulationScenarioEventKind.Message) { Name = "Shipped", Variables = SimulationValue.Freeze(Vars(("carrier", "DHL"))) },
            new SimulationScenarioEvent(SimulationScenarioEventKind.AdvanceTime) { Duration = TimeSpan.FromDays(1) },
        ],
    };

    [Fact]
    public async Task RunsScenarioHeadlesslyToCompletion()
    {
        var result = await SimulationScenarioRunner.RunAsync(Process(Body, Definitions), Scenario(), cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.Equal(3, result.EventsApplied);
        Assert.Equal("DHL", result.Snapshot.Variables["carrier"].GetString());
        Assert.Equal("R-1", result.Snapshot.Variables["receipt"].GetString());
        Assert.Equal(new DateTimeOffset(2025, 1, 2, 2, 0, 0, TimeSpan.Zero), result.Snapshot.Clock);
        Assert.Equal(1, result.Snapshot.Traversals("accept"));
    }

    [Fact]
    public async Task ScenarioRunsAreDeterministicAndReplayable()
    {
        var document = Process(Body, Definitions);
        var first = await SimulationScenarioRunner.RunAsync(document, Scenario(), cancellationToken: TestContext.Current.CancellationToken);
        var second = await SimulationScenarioRunner.RunAsync(document, Scenario(), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(SimulationJournalSerializer.Serialize(first.Transitions), SimulationJournalSerializer.Serialize(second.Transitions));

        await using var restored = await SimulationSession.RestoreAsync(document, first.Transitions, new SimulationOptions { StartTime = Scenario().StartTime!.Value }, TestContext.Current.CancellationToken);
        Assert.Equal(SimulationJournalSerializer.Serialize(first.Snapshot), SimulationJournalSerializer.Serialize(restored.Snapshot));
        await Assert.ThrowsAsync<SimulationReplayException>(() => SimulationSession.RestoreAsync(document, first.Transitions, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UnmatchedScenarioEventStopsWithDiagnostic()
    {
        var scenario = Scenario() with
        {
            Events = [new SimulationScenarioEvent(SimulationScenarioEventKind.Message) { Name = "Nobody" }],
        };

        var result = await SimulationScenarioRunner.RunAsync(Process(Body, Definitions), scenario, cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(0, result.EventsApplied);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == SimulationDiagnosticCodes.UnmatchedMessage);
    }

    [Fact]
    public void ScenarioJsonRoundTrips()
    {
        var json = SimulationScenarioSerializer.Serialize(Scenario());

        var parsed = SimulationScenarioSerializer.Deserialize(json);

        Assert.Equal(json, SimulationScenarioSerializer.Serialize(parsed));
        Assert.Contains("\"version\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"AdvanceTime\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ScenarioJsonFromHandWrittenFileIsAccepted()
    {
        var scenario = SimulationScenarioSerializer.Deserialize("""
            {
              "version": 1,
              "variables": { "amount": 250 },
              "decisions": [ { "elementId": "decide", "flowIds": [ "reject" ] } ],
              "activityOutcomes": [ { "elementId": "review", "kind": "Complete" } ]
            }
            """);

        Assert.Empty(scenario.Events);
        Assert.Equal(250, scenario.Variables!["amount"].GetInt32());
    }

    [Fact]
    public void UnsupportedScenarioVersionIsRejected()
    {
        Assert.Throws<NotSupportedException>(() => SimulationScenarioSerializer.Deserialize("""{ "version": 2 }"""));
    }

    [Fact]
    public async Task ScenarioCanExpectNonCompletedStatus()
    {
        var scenario = new SimulationScenario
        {
            Decisions = [new SimulationScenarioDecision("decide", ["accept"])],
            ExpectedStatus = SimulationStatus.Waiting,
        };

        var result = await SimulationScenarioRunner.RunAsync(Process(Body, Definitions), scenario, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("review", Assert.Single(result.Snapshot.Activities.Values).NodeId);
    }
}
