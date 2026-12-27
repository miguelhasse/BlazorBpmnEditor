using System.Collections.Immutable;
using System.Text.Json;

using Hasseware.Bpmn.Simulation.Hosting;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class HostingTests
{
    private static SimulationExpressionResult Evaluate(string expression, params (string Name, object? Value)[] variables) =>
        BasicSimulationExpressionEvaluator.Instance.Evaluate(new SimulationExpressionContext(
            expression,
            null,
            SimulationExpressionPurpose.Condition,
            "x",
            SimulationValue.Freeze(Vars(variables))!));

    [Theory]
    [InlineData("${amount > 100}", true)]
    [InlineData("#{amount <= 100}", false)]
    [InlineData("= status == \"open\" and amount >= 150", true)]
    [InlineData("!(status != 'open') && order.priority == 2", true)]
    [InlineData("order.priority = 3 || amount < 0", false)]
    [InlineData("missing == null", true)]
    public void BasicEvaluatorHandlesComparisonsAndLogic(string expression, bool expected)
    {
        var result = Evaluate(expression, ("amount", 150), ("status", "open"), ("order", SimulationValue.Parse("""{"priority":2}""")), ("missing", null));

        Assert.True(result.IsKnown, result.Reason);
        Assert.Equal(expected, result.Value.GetBoolean());
    }

    [Theory]
    [InlineData("${undefinedVariable}")]
    [InlineData("${amount + 1 > 2}")]
    [InlineData("${execution.getVariable('x')}")]
    [InlineData("${amount > 'text'}")]
    public void BasicEvaluatorReportsUnknownInsteadOfGuessing(string expression)
    {
        Assert.False(Evaluate(expression, ("amount", 5)).IsKnown);
    }

    [Fact]
    public async Task CustomExpressionEvaluatorDrivesConditions()
    {
        var document = Process($"""
            <startEvent id="start"/><exclusiveGateway id="xor" default="no"/>
            <endEvent id="e1"/><endEvent id="e2"/>
            {Flow("f0", "start", "xor")}{Flow("yes", "xor", "e1", "riskScore() > 0.5")}{Flow("no", "xor", "e2")}
            """);
        var options = new SimulationOptions { ExpressionEvaluator = new ConstantEvaluator(true) };

        await using var session = await StartedAsync(document, options);

        Assert.Equal(1, session.Snapshot.Visits("e1"));
    }

    [Fact]
    public async Task TimerCyclesStayUnsupportedEvenWithCustomResolver()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <intermediateCatchEvent id="wait"><timerEventDefinition><timeCycle xsi:type="tFormalExpression">0 0 * * *</timeCycle></timerEventDefinition></intermediateCatchEvent>
            <endEvent id="end"/>
            {Flow("f0", "start", "wait")}{Flow("f1", "wait", "end")}
            """);
        var options = new SimulationOptions { TimerResolver = new FixedTimer(TimeSpan.FromMinutes(5)), AdvanceTimeAutomatically = true };

        await using var session = SimulationSession.Create(document, options);
        Assert.Contains(session.Compilation.Diagnostics, diagnostic => diagnostic.Code == SimulationDiagnosticCodes.UnsupportedTimer);
        await session.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
        await session.RunAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(SimulationStatus.Faulted, session.Snapshot.Status);
        Assert.Equal(SimulationDiagnosticCodes.UnsupportedTimer, Assert.Single(session.Snapshot.Incidents).Code);
    }

    [Fact]
    public async Task CustomTimerResolverControlsDueTimes()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <intermediateCatchEvent id="wait"><timerEventDefinition><timeDuration xsi:type="tFormalExpression">{"${sla}"}</timeDuration></timerEventDefinition></intermediateCatchEvent>
            <endEvent id="end"/>
            {Flow("f0", "start", "wait")}{Flow("f1", "wait", "end")}
            """);
        var options = new SimulationOptions { TimerResolver = new FixedTimer(TimeSpan.FromMinutes(5)) };

        await using var session = await StartedAsync(document, options);

        Assert.Equal(DateTimeOffset.UnixEpoch.AddMinutes(5), Assert.Single(session.Snapshot.Subscriptions.Values).DueAt);
    }

    [Fact]
    public async Task MockHandlerRepeatsAndFallsBack()
    {
        var document = Process($"""
            <startEvent id="start"/>
            <serviceTask id="svc">
              <multiInstanceLoopCharacteristics isSequential="true">
                <loopCardinality xsi:type="tFormalExpression">3</loopCardinality>
              </multiInstanceLoopCharacteristics>
            </serviceTask>
            <userTask id="human"/>
            <endEvent id="end"/>
            {Flow("f0", "start", "svc")}{Flow("f1", "svc", "human")}{Flow("f2", "human", "end")}
            """);
        var handler = new MockSimulationActivityHandler { RepeatLastOutcome = true }
            .Enqueue("svc", SimulationActivityOutcome.CompleteAfter(TimeSpan.FromMinutes(10)));

        await using var session = await StartedAsync(document, new SimulationOptions { ActivityHandler = handler, AdvanceTimeAutomatically = true });

        Assert.Equal(DateTimeOffset.UnixEpoch.AddMinutes(30), session.Snapshot.Clock);
        Assert.Equal(SimulationActivityState.Waiting, Assert.Single(session.Snapshot.Activities.Values).State);
    }

    [Fact]
    public async Task ActivityContextExposesDocumentElementAndVariables()
    {
        SimulationActivityContext? seen = null;
        var document = Process($"""<startEvent id="start"/><businessRuleTask id="rule" name="Score"/><endEvent id="end"/>{Flow("f0", "start", "rule")}{Flow("f1", "rule", "end")}""");
        var options = new SimulationOptions { ActivityHandler = new CapturingHandler(context => seen = context) };

        await using var session = await StartedAsync(document, options, variables: Vars(("customer", "ACME")));

        Assert.NotNull(seen);
        Assert.Same(document, seen.Document);
        Assert.Equal("Score", seen.Element.Name);
        Assert.Equal("ACME", seen.Variables["customer"].GetString());
    }

    private sealed class ConstantEvaluator(bool value) : ISimulationExpressionEvaluator
    {
        public SimulationExpressionResult Evaluate(SimulationExpressionContext context) =>
            SimulationExpressionResult.Known(SimulationValue.From(value));
    }

    private sealed class FixedTimer(TimeSpan delay) : ISimulationTimerResolver
    {
        public DateTimeOffset? Resolve(SimulationTimerContext context) => context.Now + delay;
    }

    private sealed class CapturingHandler(Action<SimulationActivityContext> capture) : ISimulationActivityHandler
    {
        public ValueTask<SimulationActivityOutcome> HandleAsync(SimulationActivityContext context, CancellationToken cancellationToken)
        {
            capture(context);
            return ValueTask.FromResult(SimulationActivityOutcome.Complete());
        }
    }
}
