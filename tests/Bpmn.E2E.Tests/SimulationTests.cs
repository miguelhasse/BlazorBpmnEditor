using System.Collections.Concurrent;

using Hasseware.AspNetCore.Components.Bpmn.E2E.Tests.Fixtures;

using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace Hasseware.AspNetCore.Components.Bpmn.E2E.Tests;

/// <summary>
/// Simulation mode on a real paper, driven through the simulation panel in the demo's panel slot.
/// </summary>
/// <remarks>
/// The engine runs in .NET; the browser only draws what it reports. What these prove is the whole
/// loop: controls reach the engine, the engine's state reaches the SVG as a visual-only overlay,
/// and leaving Simulation mode hands back exactly the diagram that was there before.
/// </remarks>
public class SimulationTests(DemoAppFixture app) : PageTest, IClassFixture<DemoAppFixture>
{
    [Fact]
    public async Task SimulatesAWalkthroughAndReturnsToModelingWithTheDiagramUnchanged()
    {
        var errors = CaptureErrors();

        // 1. Open a BPMN diagram.
        await GoToSimulationAsync();
        var geometry = await GeometryAsync();

        // 2. Enter Simulation mode.
        await Action("enter").ClickAsync();
        await Expect(Page.Locator(".bpmn-editor[data-bpmn-mode='simulation'], .fluent-bpmn-editor[data-bpmn-mode='simulation']")).ToHaveCountAsync(1);
        await Expect(Page.GetByRole(AriaRole.Toolbar, new() { Name = "Simulation controls", Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator(".bpmn-editor__stencil")).ToHaveCountAsync(0);

        // 3. Start the simulation.
        await Action("start").ClickAsync();
        await Expect(Page.Locator("[data-simulation-status='Running'], [data-simulation-status='Waiting']")).ToHaveCountAsync(1);

        // 4. Step through activities until the User Task waits.
        await StepUntilAsync("[data-simulation-complete='Task_Review']");
        await Expect(Page.Locator(".joint-element[model-id='Task_Review'] .bpmn-exec--waiting, .joint-element[model-id='Task_Review'].bpmn-exec--waiting")).Not.ToHaveCountAsync(0);
        await Expect(Page.Locator(".joint-link[model-id='Flow_ToReview'] .bpmn-exec-flow--traversed")).Not.ToHaveCountAsync(0);

        // 6. Complete the user task (before the gateway it leads to can be reached).
        await Page.Locator("[data-simulation-complete='Task_Review']").ClickAsync();

        // 5. Resolve the gateway decision.
        await StepUntilAsync("[data-simulation-branch='Flow_Approved']");
        await Page.Locator("[data-simulation-branch='Flow_Approved']").ClickAsync();
        await StepUntilAsync("[data-simulation-status='Completed']");
        await Expect(Page.Locator(".joint-link[model-id='Flow_Approved'] .bpmn-exec-flow--traversed")).Not.ToHaveCountAsync(0);
        await Expect(Page.Locator(".joint-link[model-id='Flow_Rejected'] .bpmn-exec-flow--traversed")).ToHaveCountAsync(0);
        await Expect(Page.Locator("[role='status'][aria-live='polite']").Filter(new() { HasText = "Completed" })).ToHaveCountAsync(1);

        // 7. Inspect the journal.
        await Page.Locator("[data-simulation-section='journal'] > summary").ClickAsync();
        await Expect(Page.Locator("[data-simulation-journal='FlowsSelected']")).Not.ToHaveCountAsync(0);
        await Expect(Page.Locator("[data-simulation-journal='ProcessCompleted']")).ToHaveCountAsync(1);

        // Timeline navigation by keyboard.
        var timeline = Page.GetByRole(AriaRole.Listbox, new() { Name = "Timeline", Exact = true });
        await timeline.FocusAsync();
        await Page.Keyboard.PressAsync("Home");
        await Expect(timeline.GetByRole(AriaRole.Option).First).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page.Locator(".bpmn-canvas [class*='bpmn-exec--']")).ToHaveCountAsync(0);
        await Page.Keyboard.PressAsync("End");
        await Expect(timeline.GetByRole(AriaRole.Option).Last).ToHaveAttributeAsync("aria-selected", "true");

        // 8. Replay the simulation: it is verified, then played back to where it was.
        await Action("replay").ClickAsync();
        await Expect(Page.Locator("[data-simulation-replay='equivalent']")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
        await Expect(Page.Locator("[data-simulation-status='Completed']")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
        await Expect(Action("play")).ToHaveAttributeAsync("aria-pressed", "false", new() { Timeout = 30_000 });

        // 9. Stop the simulation.
        await Action("stop").ClickAsync();
        await Expect(Page.Locator("[data-simulation-status='NotStarted']")).ToHaveCountAsync(1);
        await Expect(Page.Locator(".bpmn-canvas [class*='bpmn-exec']")).ToHaveCountAsync(0);

        // 10. Return to Modeling mode.
        await Action("exit").ClickAsync();
        await Expect(Page.Locator("[data-bpmn-mode='simulation']")).ToHaveCountAsync(0);
        await Expect(Action("enter")).ToBeVisibleAsync();
        await Expect(Page.Locator(".joint-element[model-id='Task_Review']")).ToHaveCountAsync(1);

        // No document change: same elements in the same places, and nothing to undo.
        Assert.Equal(geometry, await GeometryAsync());
        await Page.GetByRole(AriaRole.Button, new() { Name = "Undo", Exact = true }).ExpectDisabledAsync();
        Assert.Empty(errors);
    }

    [Fact]
    public async Task ReducedMotionDrawsNoMovingTokens()
    {
        await Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await GoToSimulationAsync();
        await Action("enter").ClickAsync();
        await Action("start").ClickAsync();

        await StepUntilAsync("[data-simulation-complete='Task_Review']");

        await Expect(Page.Locator(".joint-link[model-id='Flow_ToReview'] .bpmn-exec-flow--traversed")).Not.ToHaveCountAsync(0);
        await Expect(Page.Locator(".bpmn-exec-moving-token")).ToHaveCountAsync(0);
    }

    private ILocator Action(string name) => Page.Locator($"[data-simulation-action='{name}']");

    private async Task GoToSimulationAsync()
    {
        await Page.GotoAsync($"{app.Origin(KitRoute.For(this) == KitRoute.Plain)}/simulation");
        await Expect(Page.Locator(".bpmn-canvas__paper > svg")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        await Expect(Page.Locator(".joint-element[model-id='Task_Review']")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
    }

    private async Task StepUntilAsync(string selector)
    {
        for (var steps = 0; steps < 30 && await Page.Locator(selector).CountAsync() == 0; steps++)
        {
            await Action("step").ClickAsync();
            await Page.WaitForTimeoutAsync(50);
        }

        await Expect(Page.Locator(selector)).Not.ToHaveCountAsync(0);
    }

    private Task<string[]> GeometryAsync() => Page.EvaluateAsync<string[]>(
        """
        () => [...document.querySelectorAll('.bpmn-canvas .joint-cell[model-id]')]
          .map(cell => `${cell.getAttribute('model-id')}|${cell.getAttribute('transform') ?? ''}|${cell.querySelector('[joint-selector="line"]')?.getAttribute('d') ?? ''}`)
          .sort()
        """);

    private ConcurrentQueue<string> CaptureErrors()
    {
        var errors = new ConcurrentQueue<string>();
        Page.PageError += (_, error) => errors.Enqueue(error);
        Page.Console += (_, message) =>
        {
            if (message.Type == "error" || message.Text.Contains("Unhandled exception", StringComparison.Ordinal))
            {
                errors.Enqueue(message.Text);
            }
        };
        return errors;
    }
}
