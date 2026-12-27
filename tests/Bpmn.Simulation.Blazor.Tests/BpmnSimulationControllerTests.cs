using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Execution;
using Hasseware.Bpmn.Simulation;
using Hasseware.Bpmn.Simulation.Journal;
using Microsoft.Extensions.Time.Testing;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation.Tests;

/// <summary>The controller: mode, commands, isolation, staleness, playback and disposal against a real editor session.</summary>
public sealed class BpmnSimulationControllerTests : BunitContext
{
    private static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    [Fact]
    public async Task EnteringPutsTheEditorInSimulationModeAndExitingRestoresModeling()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        var editor = scope.Instance.Session;
        await using var controller = new BpmnSimulationController(editor);

        await scope.InvokeAsync(() => controller.EnterAsync(Token));

        Assert.True(controller.State.IsActive);
        Assert.Equal(BpmnEditorMode.Simulation, editor.Mode);
        Assert.True(editor.State.IsReadOnly);
        Assert.Equal("Process_Walkthrough", controller.State.ProcessId);

        await scope.InvokeAsync(controller.ExitAsync);

        Assert.False(controller.State.IsActive);
        Assert.Equal(BpmnEditorMode.Modeling, editor.Mode);
        Assert.False(editor.State.IsReadOnly);
        Assert.Null(editor.ExecutionState);
    }

    [Fact]
    public async Task WalksTheProcessThroughUserTaskAndGatewayDecision()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        await using var controller = new BpmnSimulationController(scope.Instance.Session);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));

        await scope.InvokeAsync(() => controller.StartAsync(cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => state.WaitingTasks.Any()));

        var task = Assert.Single(controller.State.WaitingTasks);
        Assert.Equal("Task_Review", task.ElementId);
        Assert.Equal("Review order", task.ElementName);
        Assert.Equal(BpmnActivityStatus.Waiting, Status(scope.Instance.Session, "Task_Review"));

        await scope.InvokeAsync(() => controller.CompleteActivityAsync(task.Id, cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => !state.Decisions.IsEmpty));

        var decision = Assert.Single(controller.State.Decisions);
        Assert.Equal("Gateway_Approved", decision.GatewayId);
        Assert.Equal(["Flow_Approved", "Flow_Rejected"], decision.Branches.Select(branch => branch.FlowId).Order());

        await scope.InvokeAsync(() => controller.DecideAsync(decision.TokenId, ["Flow_Approved"], Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => state.IsFinished));

        Assert.Equal(SimulationStatus.Completed, controller.State.Status);
        var overlay = scope.Instance.Session.ExecutionState;
        Assert.NotNull(overlay);
        Assert.Contains(overlay.Flows, flow => flow.FlowId == "Flow_Approved");
        Assert.DoesNotContain(overlay.Flows, flow => flow.FlowId == "Flow_Rejected");
        Assert.Equal(BpmnActivityStatus.Completed, Status(scope.Instance.Session, "Task_Ship"));
    }

    [Fact]
    public async Task NeverChangesTheDocumentOrItsGeometryOrHistory()
    {
        var document = SimulationHost.Walkthrough();
        var before = SimulationHost.Xml(document);
        var scope = this.RenderScope(document);
        var editor = scope.Instance.Session;
        await using var controller = new BpmnSimulationController(editor);

        await scope.InvokeAsync(() => controller.EnterAsync(Token));
        await scope.InvokeAsync(() => controller.StartAsync(cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => state.WaitingTasks.Any()));
        await scope.InvokeAsync(() => controller.CompleteActivityAsync(controller.State.WaitingTasks.First().Id, cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => !state.Decisions.IsEmpty));
        await scope.InvokeAsync(() => controller.DecideAsync(controller.State.Decisions[0].TokenId, ["Flow_Rejected"], Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => state.IsFinished));
        await scope.InvokeAsync(() => controller.SeekAsync(1, Token));
        await scope.InvokeAsync(controller.ExitAsync);

        Assert.Same(document, editor.EditedDocument);
        Assert.Equal(before, SimulationHost.Xml(editor.EditedDocument!));
        Assert.False(editor.CanUndo);
        Assert.False(editor.CanRedo);
        Assert.False(editor.State.IsDirty);
    }

    [Fact]
    public async Task EachEditorOwnsAnIsolatedSession()
    {
        var first = this.RenderScope(SimulationHost.Walkthrough());
        var second = Render<BpmnEditorScope>(parameters => parameters.Add(scope => scope.Document, SimulationHost.Walkthrough()));
        await using var left = new BpmnSimulationController(first.Instance.Session);
        await using var right = new BpmnSimulationController(second.Instance.Session);

        await first.InvokeAsync(() => left.EnterAsync(Token));
        await second.InvokeAsync(() => right.EnterAsync(Token));
        await first.InvokeAsync(() => left.StartAsync(cancellationToken: Token));
        await first.InvokeAsync(() => left.StepUntilAsync(state => state.WaitingTasks.Any()));

        Assert.NotSame(left.Session, right.Session);
        Assert.True(left.State.Position > 0);
        Assert.Equal(0, right.State.Position);
        Assert.Equal(SimulationStatus.NotStarted, right.State.Status);
        Assert.Null(second.Instance.Session.ExecutionState);
    }

    [Fact]
    public async Task SteppingBackAndSeekingKeepTheRecording()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        await using var controller = new BpmnSimulationController(scope.Instance.Session);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));
        await scope.InvokeAsync(() => controller.StartAsync(cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => state.WaitingTasks.Any()));
        var head = controller.State.Head;

        await scope.InvokeAsync(() => controller.StepBackAsync(Token));

        Assert.Equal(head - 1, controller.State.Position);
        Assert.Equal(head, controller.State.Head);
        Assert.True(controller.State.IsReviewing);
        Assert.Equal(head, controller.State.Timeline.Length);

        await scope.InvokeAsync(() => controller.SeekAsync(0, Token));
        Assert.Equal(0, controller.State.Position);
        Assert.Empty(controller.State.Journal);

        await scope.InvokeAsync(() => controller.SeekAsync(head, Token));
        Assert.Single(controller.State.WaitingTasks);
    }

    [Fact]
    public async Task ReplayVerifiesTheRecordingAndPlaysItBack()
    {
        var time = new FakeTimeProvider();
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        await using var controller = new BpmnSimulationController(scope.Instance.Session, timeProvider: time);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));
        await scope.InvokeAsync(() => controller.StartAsync(cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => state.WaitingTasks.Any()));
        var head = controller.State.Head;

        await scope.InvokeAsync(() => controller.ReplayAsync(Token));

        Assert.True(controller.State.LastReplay?.IsEquivalent);
        await PlayToEndAsync(controller, time);
        Assert.Equal(head, controller.State.Position);
        Assert.Equal(head, controller.State.Head);
        Assert.Single(controller.State.WaitingTasks);
    }

    [Fact]
    public async Task PlaybackRunsOnVirtualTimeUntilTheInstanceWaits()
    {
        var time = new FakeTimeProvider();
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        await using var controller = new BpmnSimulationController(scope.Instance.Session, timeProvider: time);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));

        await scope.InvokeAsync(controller.PlayAsync);
        Assert.Equal(BpmnSimulationPlayback.Playing, controller.State.Playback);
        await PlayToEndAsync(controller, time);

        Assert.Equal(BpmnSimulationPlayback.Stopped, controller.State.Playback);
        Assert.Single(controller.State.WaitingTasks);
    }

    [Fact]
    public async Task SpeedChangesAnimationTimingOnly()
    {
        var slow = await RecordAsync(speed: 0.5);
        var fast = await RecordAsync(speed: 4);

        Assert.Equal(slow.Transitions, fast.Transitions);
        Assert.True(slow.AnimationMilliseconds > fast.AnimationMilliseconds);
    }

    [Fact]
    public async Task RejectsANonPositiveSpeed()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        await using var controller = new BpmnSimulationController(scope.Instance.Session);

        Assert.Throws<ArgumentOutOfRangeException>(() => controller.SetSpeed(0));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task TriggeringAWaitingMessageDeliversIt()
    {
        var scope = this.RenderScope(SimulationHost.Process("""
            <startEvent id="Start"/>
            <intermediateCatchEvent id="Paid" name="Payment received"><messageEventDefinition messageRef="Message_Paid"/></intermediateCatchEvent>
            <endEvent id="End"/>
            <sequenceFlow id="f1" sourceRef="Start" targetRef="Paid"/>
            <sequenceFlow id="f2" sourceRef="Paid" targetRef="End"/>
            """));
        await using var controller = new BpmnSimulationController(scope.Instance.Session);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));
        await scope.InvokeAsync(() => controller.StartAsync(cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => !state.Events.IsEmpty));

        var waiting = Assert.Single(controller.State.Events);
        Assert.Equal(SimulationTriggerKind.Message, waiting.Trigger);

        await scope.InvokeAsync(() => controller.TriggerEventAsync(waiting.SubscriptionId, Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => state.IsFinished));

        Assert.Equal(SimulationStatus.Completed, controller.State.Status);
    }

    [Fact]
    public async Task AdvancingVirtualTimeFiresADueTimer()
    {
        var scope = this.RenderScope(SimulationHost.Process("""
            <startEvent id="Start"/>
            <intermediateCatchEvent id="Wait"><timerEventDefinition><timeDuration>PT30M</timeDuration></timerEventDefinition></intermediateCatchEvent>
            <endEvent id="End"/>
            <sequenceFlow id="f1" sourceRef="Start" targetRef="Wait"/>
            <sequenceFlow id="f2" sourceRef="Wait" targetRef="End"/>
            """));
        await using var controller = new BpmnSimulationController(scope.Instance.Session);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));
        await scope.InvokeAsync(() => controller.StartAsync(cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => !state.Events.IsEmpty));
        var clock = controller.State.Clock;

        await scope.InvokeAsync(() => controller.AdvanceTimeAsync(cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => state.IsFinished));

        Assert.Equal(SimulationStatus.Completed, controller.State.Status);
        Assert.True(controller.State.Clock >= clock + TimeSpan.FromMinutes(30));
    }

    [Fact]
    public async Task ConcurrentCommandsAreSerialized()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        await using var controller = new BpmnSimulationController(scope.Instance.Session);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));

        await scope.InvokeAsync(() => Task.WhenAll(Enumerable.Range(0, 6).Select(_ => controller.StepAsync(Token))));

        Assert.Equal(controller.State.Head, controller.State.Position);
        Assert.Equal(controller.State.Head, controller.State.Timeline.Length);
        Assert.Equal(Enumerable.Range(1, (int)controller.State.Head).Select(number => (long)number), controller.State.Timeline.Select(entry => entry.Number));
    }

    [Fact]
    public async Task ACancelledCommandDoesNothing()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        await using var controller = new BpmnSimulationController(scope.Instance.Session);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scope.InvokeAsync(() => controller.StepAsync(cancelled.Token)));

        Assert.Equal(0, controller.State.Position);
    }

    [Fact]
    public async Task ANewDocumentReplacesTheSessionAndRejectsStaleState()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        var editor = scope.Instance.Session;
        await using var controller = new BpmnSimulationController(editor);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));
        await scope.InvokeAsync(() => controller.StartAsync(cancellationToken: Token));
        var stale = controller.Session;
        var generation = controller.State.Generation;

        var replacement = SimulationHost.Walkthrough();
        scope.Render(parameters => parameters.Add(component => component.Document, replacement));

        await WaitForAsync(() => !ReferenceEquals(controller.Session, stale) && controller.State.Generation > generation);
        Assert.Equal(0, controller.State.Position);
        Assert.Equal(SimulationStatus.NotStarted, controller.State.Status);
        Assert.Equal(BpmnEditorMode.Simulation, editor.Mode);
    }

    [Fact]
    public async Task LeavingSimulationModeFromTheEditorEndsTheSimulation()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        var editor = scope.Instance.Session;
        await using var controller = new BpmnSimulationController(editor);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));

        await scope.InvokeAsync(() => editor.SetModeAsync(BpmnEditorMode.Modeling));

        await WaitForAsync(() => !controller.State.IsActive);
        Assert.Null(controller.Session);
        await Assert.ThrowsAsync<InvalidOperationException>(controller.PlayAsync);
    }

    [Fact]
    public async Task DisposingRestoresTheEditorAndRefusesFurtherCommands()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        var editor = scope.Instance.Session;
        var controller = new BpmnSimulationController(editor);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));
        await scope.InvokeAsync(() => controller.StartAsync(cancellationToken: Token));
        var session = controller.Session!;

        await scope.InvokeAsync(() => controller.DisposeAsync().AsTask());
        await scope.InvokeAsync(() => controller.DisposeAsync().AsTask());

        Assert.Equal(BpmnEditorMode.Modeling, editor.Mode);
        Assert.False(editor.State.IsReadOnly);
        Assert.Null(editor.ExecutionState);
        Assert.Null(controller.Session);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.StepAsync(Token));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => controller.StepAsync(Token));
    }

    [Fact]
    public async Task CommandsOutsideSimulationModeAreRefused()
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        await using var controller = new BpmnSimulationController(scope.Instance.Session);

        await Assert.ThrowsAsync<InvalidOperationException>(() => controller.StepAsync(Token));
        Assert.False(controller.State.IsActive);
    }

    private async Task<(IReadOnlyList<(SimulationInputKind, SimulationStatus)> Transitions, int AnimationMilliseconds)> RecordAsync(double speed)
    {
        var scope = this.RenderScope(SimulationHost.Walkthrough());
        await using var controller = new BpmnSimulationController(scope.Instance.Session);
        controller.SetSpeed(speed);
        await scope.InvokeAsync(() => controller.EnterAsync(Token));
        await scope.InvokeAsync(() => controller.StartAsync(cancellationToken: Token));
        await scope.InvokeAsync(() => controller.StepUntilAsync(state => state.WaitingTasks.Any()));
        var animation = scope.Instance.Session.ExecutionState?.TokenAnimationMilliseconds ?? -1;
        return ([.. controller.State.Timeline.Select(entry => (entry.Input, entry.Status))], animation);
    }

    private static BpmnActivityStatus? Status(BpmnEditorSession editor, string elementId) =>
        editor.ExecutionState?.Elements.FirstOrDefault(element => element.ElementId == elementId)?.Status;

    private static async Task PlayToEndAsync(BpmnSimulationController controller, FakeTimeProvider time)
    {
        for (var attempt = 0; attempt < 500 && controller.State.Playback == BpmnSimulationPlayback.Playing; attempt++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(5, Token);
        }

        Assert.NotEqual(BpmnSimulationPlayback.Playing, controller.State.Playback);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 200 && !condition(); attempt++) await Task.Delay(10, Token);
        Assert.True(condition());
    }
}
