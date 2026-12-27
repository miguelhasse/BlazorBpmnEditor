using System.Text;
using System.Text.RegularExpressions;
using Hasseware.AspNetCore.Components.Bpmn.E2E.Tests.Fixtures;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace Hasseware.AspNetCore.Components.Bpmn.E2E.Tests;

/// <summary>
/// The <c>/dmn</c> page, which hosts the DMN editor kits with the same chrome as <c>/editor</c>.
/// </summary>
public sealed class DmnDemoTests(DemoAppFixture app) : PageTest, IClassFixture<DemoAppFixture>
{
    private const string DiagramSelector = ".dmn-joint-diagram [data-dmn-key]";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SelectionActionsAndContextMenuShareSemanticEditsAndReadOnlyInspection(bool plain)
    {
        await GoToDmnAsync(plain);
        await Page.GetByRole(AriaRole.Switch, new() { Name = "Properties", Exact = true }).SetCheckedAsync(true);
        var decision = Page.Locator(".dmn-joint-diagram [data-dmn-type='shape'][aria-label='Decision: Risk category']");
        var key = await decision.GetAttributeAsync("data-dmn-key");
        var selected = Page.Locator($".dmn-joint-diagram [data-dmn-key='{key}']");
        await decision.ClickAsync();
        await Page.Locator(".dmn-actions [data-dmn-action='rename']").ClickAsync();
        var label = Page.Locator(".dmn-label-editor textarea");
        await Expect(label).ToBeFocusedAsync();
        await label.FillAsync("Updated risk");
        await label.PressAsync("Enter");
        await Expect(selected).ToHaveAttributeAsync("aria-label", "Decision: Updated risk");

        await Page.Locator(".dmn-actions [data-dmn-action='more']").ClickAsync();
        var menu = Page.Locator(".dmn-menu");
        await Expect(menu).ToBeVisibleAsync();
        await Expect(Page.Locator(".dmn-canvas-context-menu")).ToHaveCountAsync(0);
        await Expect(menu.Locator("[data-dmn-command='delete']")).ToBeVisibleAsync();
        var name = menu.Locator("[data-dmn-field$=':Name'] input").First;
        await name.FillAsync("Edited in menu");
        await name.PressAsync("Tab");
        await Expect(selected).ToHaveAttributeAsync("aria-label", "Decision: Edited in menu");
        await Expect(menu).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(menu).ToHaveCountAsync(0);
        await Expect(selected).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Shift+F10");
        await Expect(menu).ToBeVisibleAsync();
        await Expect(name).ToHaveValueAsync("Edited in menu");
        await name.FillAsync("Edited before leaving menu");
        var panelName = Page.Locator(".dmn-editor__panel [data-dmn-field$=':Name'] input").First;
        await panelName.ClickAsync();
        await Expect(menu).ToHaveCountAsync(0);
        await Expect(selected).ToHaveAttributeAsync("aria-label", "Decision: Edited before leaving menu");
        await Expect(panelName).ToBeFocusedAsync();
        await selected.ClickAsync(new() { Button = MouseButton.Right });
        await Expect(menu).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Page.SetDemoSwitchAsync("Read only");
        await selected.ClickAsync(new() { Button = MouseButton.Right });
        await Expect(menu).ToBeVisibleAsync();
        await Expect(menu.Locator("[data-dmn-command='rename']")).ToHaveCountAsync(0);
        await Expect(menu.Locator("[data-dmn-command='copy']")).ToBeEnabledAsync();
        await Expect(menu.Locator("[data-dmn-command='inspect']")).ToHaveCountAsync(0);
        await Expect(menu.Locator("[data-dmn-command='delete']")).ToHaveCountAsync(0);
        await Expect(name).ToHaveAttributeAsync("readonly", "");
        await Page.Keyboard.PressAsync("Escape");
        await Page.SetDemoSwitchAsync("Read only", false);
        await selected.ClickAsync();
        var shapes = Page.Locator(".dmn-joint-diagram .dmn-shape");
        var edges = Page.Locator(".dmn-joint-diagram .dmn-edge");
        var count = await shapes.CountAsync();
        var edgeCount = await edges.CountAsync();
        await Page.Locator(".dmn-actions [data-dmn-action='delete']").ClickAsync();
        await Expect(Page.Locator(".dmn-canvas-confirmation")).ToBeVisibleAsync();
        await Page.Locator(".dmn-canvas-confirmation").GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        await Expect(shapes).ToHaveCountAsync(count - 1);
        await Expect(selected).ToHaveCountAsync(0);
        Assert.True(await edges.CountAsync() < edgeCount);
        await Page.Locator("[data-dmn-action='undo']").ClickAsync();
        await Expect(shapes).ToHaveCountAsync(count);
        await Expect(edges).ToHaveCountAsync(edgeCount);
        await Expect(selected).ToHaveAttributeAsync("aria-label", "Decision: Edited before leaving menu");
        await Page.Locator("[data-dmn-action='undo']").ClickAsync();
        await Expect(selected).ToHaveAttributeAsync("aria-label", "Decision: Edited in menu");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ContextualAppendToolbarReplacesShortcutsAndKeepsAtomicUndo(bool plain)
    {
        await GoToDmnAsync(plain);
        var decision = Page.Locator(".dmn-joint-diagram [data-dmn-type='shape'][aria-label='Decision: Risk category']");
        var toolbar = Page.Locator(".dmn-actions");
        var shapes = Page.Locator(".dmn-joint-diagram .dmn-shape");
        var edges = Page.Locator(".dmn-joint-diagram .dmn-edge");
        var originalShapes = await shapes.CountAsync();
        var originalEdges = await edges.CountAsync();

        await decision.HoverAsync();
        await Expect(toolbar).ToHaveCountAsync(0);
        await Expect(Page.Locator("[data-dmn-handle='connect']")).ToHaveCountAsync(1);
        await decision.ClickAsync();
        await Expect(toolbar).ToBeVisibleAsync();
        await Expect(toolbar.Locator("[data-dmn-append]")).ToHaveCountAsync(3);
        await Expect(decision).ToBeFocusedAsync();
        await Expect(Page.Locator("[data-dmn-handle='append']")).ToHaveCountAsync(0);
        var before = (await toolbar.BoundingBoxAsync())!;
        var source = (await decision.Locator("[joint-selector='body']").BoundingBoxAsync())!;
        Assert.InRange(Math.Abs(before.X - source.X - source.Width - 26f), 0f, 2f);
        Assert.InRange(Math.Abs(before.Y - source.Y), 0f, 2f);
        var button = (await toolbar.Locator("[data-dmn-append='2']").BoundingBoxAsync())!;
        Assert.InRange(button.Width, 23f, 25f);
        Assert.InRange(button.Height, 23f, 25f);

        await toolbar.Locator("[data-dmn-append='2']").HoverAsync();
        await Expect(toolbar).ToBeVisibleAsync();
        await toolbar.Locator("[data-dmn-append='2']").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(shapes).ToHaveCountAsync(originalShapes + 1);
        await Expect(edges).ToHaveCountAsync(originalEdges + 1);
        await Expect(Page.Locator(".dmn-joint-diagram [data-dmn-type='shape']:focus")).ToHaveCountAsync(1);
        await Page.Locator("[data-dmn-action='undo']").ClickAsync();
        await Expect(shapes).ToHaveCountAsync(originalShapes);
        await Expect(edges).ToHaveCountAsync(originalEdges);

        await decision.ClickAsync();
        await Expect(toolbar).ToBeVisibleAsync();
        var position = await toolbar.GetAttributeAsync("style");
        await Page.Locator("[data-dmn-action='zoom-in']").ClickAsync();
        await Expect(toolbar).ToBeVisibleAsync();
        await Expect(toolbar).Not.ToHaveAttributeAsync("style", position!);
        var zoomedToolbar = (await toolbar.BoundingBoxAsync())!;
        var zoomedSource = (await decision.Locator("[joint-selector='body']").BoundingBoxAsync())!;
        Assert.InRange(Math.Abs(zoomedToolbar.X - zoomedSource.X - zoomedSource.Width - 26f), 0f, 2f);
        Assert.InRange(Math.Abs(zoomedToolbar.Y - zoomedSource.Y), 0f, 2f);
        var lightBackground = await toolbar.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor");
        if (plain)
        {
            await Page.Locator(".dmn-editor").EvaluateAsync("element => element.dataset.dmnTheme = 'dark'");
        }
        else
        {
            await Page.Locator(".dmn-editor").EvaluateAsync(
                "element => element.style.setProperty('--colorNeutralBackground1', '#23262a')");
        }
        await Expect(toolbar).Not.ToHaveCSSAsync("background-color", lightBackground);
        var foreground = await toolbar.EvaluateAsync<string>("element => getComputedStyle(element).color");
        await Expect(toolbar.Locator("svg path").First).ToHaveCSSAsync("fill", foreground);
        await Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        await Expect(toolbar).ToBeVisibleAsync();
        await Expect(toolbar.Locator("svg path").First).ToHaveCSSAsync("fill",
            await toolbar.EvaluateAsync<string>("element => getComputedStyle(element).color"));
        await Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.None });
        await Page.Locator(".dmn-joint-diagram [data-dmn-type='shape'][aria-label='Decision: Loan approval']")
            .ClickAsync(new() { Modifiers = [KeyboardModifier.Control] });
        await Expect(toolbar).ToHaveCountAsync(0);
        await decision.ClickAsync();
        await Expect(toolbar).ToBeVisibleAsync();
        await Page.SetDemoSwitchAsync("Read only");
        await Expect(toolbar).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OpensTheDefaultSampleAndSwitchesSamples(bool plain)
    {
        await GoToDmnAsync(plain);
        await Expect(Page.Locator(".demo-status")).ToContainTextAsync("loan-approval.dmn");
        await Expect(Page.GetByRole(AriaRole.Region, new() { Name = "Decision requirements diagram", Exact = true }).First)
            .ToBeVisibleAsync();

        await SelectSampleAsync("ticket-routing.dmn");

        await Expect(Page.Locator(".demo-status")).ToContainTextAsync("ticket-routing.dmn");
        await Expect(Page.Locator(DiagramSelector).First).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DrillsIntoDecisionLogicAndBack(bool plain)
    {
        await GoToDmnAsync(plain);
        await Page.GetByRole(AriaRole.Switch, new() { Name = "Properties", Exact = true }).SetCheckedAsync(true);
        await Page.Locator(".dmn-joint-diagram [data-dmn-type='shape'][aria-label='Decision: Risk category']").ClickAsync();
        await Page.Locator("[data-dmn-action='open-logic']").ClickAsync();

        await Expect(Page.Locator(".dmn-editor__drill")).ToBeVisibleAsync();
        await Expect(Page.Locator(".demo-edit-status")).ToContainTextAsync("Risk category");

        await Page.Locator("[data-dmn-action='close-logic']").ClickAsync();

        await Expect(Page.Locator(".dmn-editor__drill")).ToHaveCountAsync(0);
        await Expect(Page.Locator(DiagramSelector).First).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadOnlyHidesTheStencilAndDisablesSaving(bool plain)
    {
        await GoToDmnAsync(plain);
        await Expect(Page.Locator(".dmn-stencil")).ToBeVisibleAsync();

        await Page.SetDemoSwitchAsync("Read only");

        await Expect(Page.Locator(".dmn-stencil")).ToHaveCountAsync(0);
        await Page.OpenDemoFilesAsync();
        await Page.Locator(".demo-save").ExpectDisabledAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NewDiagramUsesTheCanvasWithoutReportingElementsFromOtherDiagrams(bool plain)
    {
        await GoToDmnAsync(plain);
        var canvas = Page.Locator(".dmn-joint-diagram[data-dmn-mounted='true']");
        var decisions = canvas.Locator("[data-dmn-kind='decision']");
        var picker = Page.GetByRole(AriaRole.Combobox, new() { Name = "Diagram", Exact = true });
        var originalCount = await decisions.CountAsync();

        await Page.Locator("[data-dmn-action='create-diagram']").ClickAsync();
        await Expect(decisions).ToHaveCountAsync(0);
        await Expect(canvas).ToBeVisibleAsync();
        await Expect(Page.Locator(".dmn-diagram__message")).Not.ToBeVisibleAsync();
        await Expect(Page.Locator(".dmn-diagram__unpositioned, .dmn-diagram__issues")).ToHaveCountAsync(0);
        await Expect(Page.Locator(".dmn-validation__list--projection").GetByText("UnplacedElement", new() { Exact = true }))
            .ToHaveCountAsync(0);

        var region = (await Page.Locator(".dmn-editor__canvas").BoundingBoxAsync())!;
        var paper = (await canvas.BoundingBoxAsync())!;
        Assert.InRange(Math.Abs(region.Y - paper.Y), 0, 1);
        Assert.InRange(Math.Abs(region.Height - paper.Height), 0, 1);

        var tool = Page.Locator("[data-dmn-stencil='1']");
        await tool.ClickAsync();
        await Expect(tool).ToHaveAttributeAsync("aria-selected", "true");
        await canvas.ClickAsync();
        await Expect(decisions).ToHaveCountAsync(1);
        await Expect(Page.Locator(".dmn-diagram__unpositioned")).ToHaveCountAsync(0);

        await Page.PickAsync(picker, 0);
        await Expect(decisions).ToHaveCountAsync(originalCount);
        await Page.PickAsync(picker, 1);
        await Expect(decisions).ToHaveCountAsync(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReplacingAnEditedModelAsksForConfirmation(bool plain)
    {
        await GoToDmnAsync(plain);
        await Page.Locator("[data-dmn-action='create-diagram']").ClickAsync();
        await Expect(Page.Locator(".demo-save-status")).ToContainTextAsync("Unsaved changes");

        await SelectSampleAsync("discount.dmn");
        var confirmation = Page.Locator(".demo-dmn-replace");
        await Expect(confirmation).ToContainTextAsync("discount.dmn");
        await confirmation.Locator(".demo-dmn-replace-cancel").ClickAsync();

        await Expect(confirmation).ToHaveCountAsync(0);
        await Expect(Page.Locator(".demo-status")).ToContainTextAsync("loan-approval.dmn");
        await Expect(Page.Locator(".demo-save-status")).ToContainTextAsync("Unsaved changes");

        await SelectSampleAsync("discount.dmn");
        await confirmation.Locator(".demo-dmn-replace-confirm").ClickAsync();

        await Expect(Page.Locator(".demo-status")).ToContainTextAsync("discount.dmn");
        await Expect(Page.Locator(".demo-save-status")).ToContainTextAsync("Saved");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExportsTheCurrentModelAsDmnXml(bool plain)
    {
        await GoToDmnAsync(plain);
        await Page.OpenDemoFilesAsync();
        await Page.Locator(".demo-export").ClickAsync();

        await Expect(Page.Locator(".demo-export-xml")).ToContainTextAsync("loan_approval_diagram");
        var download = await Page.RunAndWaitForDownloadAsync(() => Page.Locator(".demo-download").ClickAsync());
        var exported = Encoding.UTF8.GetString(
            await File.ReadAllBytesAsync(await download.PathAsync(), TestContext.Current.CancellationToken));
        Assert.Contains("https://www.omg.org/spec/DMN/20240513/MODEL/", exported, StringComparison.Ordinal);
        Assert.Contains("loan_approval_diagram", exported, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TextAnnotationIsSelectedByClickingAnywhereInsideIt(bool plain)
    {
        await GoToDmnAsync(plain);
        await SelectSampleAsync("discount.dmn");
        await Expect(Page.Locator(".demo-status")).ToContainTextAsync("discount.dmn");
        var annotation = Page.Locator(".dmn-joint-diagram [data-dmn-kind='text annotation']");
        await Expect(annotation).ToBeVisibleAsync();

        await annotation.ClickAsync(new() { Position = new() { X = 30, Y = 12 } });
        await Expect(annotation).ToHaveClassAsync(new Regex("dmn-is-selected"));
        await Page.Locator(".dmn-joint-diagram [data-dmn-kind='decision']").First.ClickAsync();
        await Expect(annotation).Not.ToHaveClassAsync(new Regex("dmn-is-selected"));

        await annotation.ClickAsync(new() { Position = new() { X = 160, Y = 50 } });
        await Expect(annotation).ToHaveClassAsync(new Regex("dmn-is-selected"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AppendingDecisionInsideServiceGrowsServiceAndKeepsMembership(bool plain)
    {
        await GoToDmnAsync(plain);
        var decision = Page.Locator(".dmn-joint-diagram [data-dmn-type='shape'][aria-label='Decision: Risk category']");
        var service = Page.Locator(".dmn-joint-diagram [data-dmn-kind='decision service']").First;
        var shapes = Page.Locator(".dmn-joint-diagram .dmn-shape");
        var edges = Page.Locator(".dmn-joint-diagram .dmn-edge");
        var originalShapes = await shapes.CountAsync();
        var originalEdges = await edges.CountAsync();
        var before = (await service.Locator("[joint-selector='body']").BoundingBoxAsync())!;

        await decision.ClickAsync();
        await Page.Locator(".dmn-actions [data-dmn-append='1']").ClickAsync();

        await Expect(shapes).ToHaveCountAsync(originalShapes + 1);
        await Expect(edges).ToHaveCountAsync(originalEdges + 1);
        var appended = Page.Locator(".dmn-joint-diagram [data-dmn-type='shape']:focus");
        await Expect(appended).ToHaveCountAsync(1);
        var after = (await service.Locator("[joint-selector='body']").BoundingBoxAsync())!;
        var created = (await appended.Locator("[joint-selector='body']").BoundingBoxAsync())!;
        Assert.True(after.Width > before.Width || after.Height > before.Height);
        Assert.InRange(created.X, after.X, after.X + after.Width - created.Width);
        Assert.InRange(created.Y, after.Y, after.Y + after.Height - created.Height);

        await Page.Locator("[data-dmn-action='undo']").ClickAsync();
        await Expect(shapes).ToHaveCountAsync(originalShapes);
        var restored = (await service.Locator("[joint-selector='body']").BoundingBoxAsync())!;
        Assert.InRange(Math.Abs(restored.Width - before.Width) + Math.Abs(restored.Height - before.Height), 0f, 1f);
    }

    private async Task GoToDmnAsync(bool plain)
    {
        var output = TestContext.Current.TestOutputHelper;
        Page.Console += (_, message) =>
        {
            if (message.Type == "error") output?.WriteLine(message.Text);
        };
        Page.PageError += (_, error) => output?.WriteLine(error);
        await Page.GotoAsync($"{app.Origin(plain)}/dmn");
        await Expect(Page.Locator(DiagramSelector).First).ToBeVisibleAsync(new() { Timeout = 45_000 });
    }

    private async Task SelectSampleAsync(string fileName)
    {
        await Page.OpenDemoFilesAsync();
        await Page.PickAsync(Page.GetByRole(AriaRole.Combobox, new() { Name = "Sample diagram" }), fileName);
    }
}
