using System.Text;
using System.Text.RegularExpressions;
using Hasseware.AspNetCore.Components.Bpmn.E2E.Tests.Fixtures;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace Hasseware.AspNetCore.Components.Bpmn.E2E.Tests;

/// <summary>
/// The <c>/dmn/integration</c> page: a BPMN Business Rule Task bound to a decision of an editable DMN model.
/// </summary>
public sealed class DmnIntegrationDemoTests(DemoAppFixture app) : PageTest, IClassFixture<DemoAppFixture>
{
    private static readonly Regex OpenDecision = new("^Open (linked )?decision$");

    [Fact]
    public async Task FluentThemeUpdatesDecisionTableAndMountedCanvases()
    {
        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light, ForcedColors = ForcedColors.None });
        await GoToDmnAsync(plain: false);
        var host = Page.Locator(".demo-dmn-integration");
        var editor = ModelSection().Locator(".fluent-dmn-editor");
        var tableHeader = editor.Locator(".fluent-dmn-table thead th").First;
        const string applyPalette = "(element, tokens) => Object.entries(tokens).forEach(([name, value]) => element.style.setProperty(name, value))";
        await host.EvaluateAsync(applyPalette, new Dictionary<string, string>
        {
            ["--colorNeutralForeground1"] = "#202830",
            ["--colorNeutralBackground1"] = "#f4f6f8",
            ["--colorNeutralBackground2"] = "#e8ecf0",
            ["--colorNeutralBackground3"] = "#dae0e6",
            ["--colorNeutralStroke2"] = "#c0c8d0",
        });
        await editor.EvaluateAsync("element => element.dataset.dmnTheme = 'dark'");
        await Expect(tableHeader).ToHaveCSSAsync("background-color", "rgb(218, 224, 230)");
        await DmnAction("close-logic").ClickAsync();

        var bpmn = BpmnSection().Locator(".bpmn-canvas");
        var bpmnTask = bpmn.Locator("[model-id='check_eligibility']");
        var dmn = editor.Locator(".dmn-joint-diagram");
        var decision = dmn.Locator("[data-dmn-type='shape'][aria-label='Decision: Eligibility']");
        var decisionBody = decision.Locator(".dmn-shape__body");
        var fallback = editor.Locator(".dmn-diagram-fallback .dmn-diagram__canvas");
        var fallbackDecision = fallback.Locator("[data-dmn-semantic-id='eligibility_decision']");
        var fallbackBody = fallbackDecision.Locator(".dmn-diagram__outline");
        await Expect(decisionBody).ToHaveCSSAsync("fill", "rgb(244, 246, 248)");
        await Expect(fallbackBody).ToHaveCSSAsync("fill", "rgb(244, 246, 248)");
        await decision.ClickAsync();

        await host.EvaluateAsync(applyPalette, new Dictionary<string, string>
        {
            ["--colorNeutralForeground1"] = "#e0e8f0",
            ["--colorNeutralBackground1"] = "#202830",
            ["--colorNeutralBackground2"] = "#101820",
            ["--colorNeutralStroke2"] = "#404850",
            ["--colorBrandBackground"] = "#63afe0",
        });

        await Expect(bpmnTask.Locator("[joint-selector='body']")).ToHaveCSSAsync("fill", "rgb(32, 40, 48)");
        await Expect(decisionBody).ToHaveCSSAsync("fill", "rgb(32, 40, 48)");
        await Expect(decision.Locator(".dmn-shape__label")).ToHaveCSSAsync("fill", "rgb(224, 232, 240)");
        await Expect(dmn.Locator(".dmn-edge__line").First).ToHaveCSSAsync("stroke", "rgb(224, 232, 240)");
        await Expect(bpmn.Locator(".bpmn-canvas__paper")).ToHaveCSSAsync("background-color", "rgb(16, 24, 32)");
        await Expect(dmn.Locator(".dmn-joint-paper")).ToHaveCSSAsync("background-color", "rgb(16, 24, 32)");
        await Expect(bpmn.Locator("pattern rect").First).ToHaveCSSAsync("fill", "rgb(64, 72, 80)");
        await Expect(dmn.Locator("pattern rect").First).ToHaveCSSAsync("fill", "rgb(64, 72, 80)");
        await Expect(dmn.Locator(".joint-highlight-mask")).ToHaveCSSAsync("fill", "rgb(99, 175, 224)");
        await Expect(fallbackBody).ToHaveCSSAsync("fill", "rgb(32, 40, 48)");
        await Expect(fallbackDecision.Locator(".dmn-diagram__text")).ToHaveCSSAsync("fill", "rgb(224, 232, 240)");
        await Expect(fallback).ToHaveCSSAsync("background-color", "rgb(16, 24, 32)");
        await Expect(editor.Locator(".dmn-editor__toolbar")).ToHaveCSSAsync("border-bottom-color", "rgb(64, 72, 80)");

        await dmn.EvaluateAsync("element => element.dataset.dmnContrast = 'high'");
        await Expect(decisionBody).ToHaveCSSAsync("fill", "rgb(255, 255, 255)");
        await Expect(dmn.Locator("pattern rect").First).ToHaveCSSAsync("fill", "rgb(118, 118, 118)");
        await dmn.EvaluateAsync("element => delete element.dataset.dmnContrast");
        await Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        Assert.Equal("#e6e6e6", await editor.EvaluateAsync<string>(
            "element => getComputedStyle(element).getPropertyValue('--dmn-stroke').trim()"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DecisionTableEditsCanBeUndoneRedoneAndSaved(bool plain)
    {
        await GoToDmnAsync(plain);
        var cell = RuleCell();
        await Expect(cell).ToHaveValueAsync("<= 1000");

        await EditFirstRuleAsync("<= 2000");
        await Expect(Page.Locator("[data-dmn-dirty]")).ToContainTextAsync("Unsaved");
        await DmnAction("undo").ClickAsync();
        await Expect(cell).ToHaveValueAsync("<= 1000");
        await DmnAction("redo").ClickAsync();
        await Expect(cell).ToHaveValueAsync("<= 2000");

        await Page.Locator("#dmn-save").ClickAsync();
        await Expect(Page.Locator("[data-dmn-status]")).ToContainTextAsync("Saved the decision model");
        await Expect(Page.Locator("[data-dmn-dirty]")).ToContainTextAsync("matches the saved snapshot");

        await DmnAction("export").ClickAsync();
        var exported = Encoding.UTF8.GetString(await DownloadAsync());
        Assert.Contains("&lt;= 2000", exported, StringComparison.Ordinal);
        Assert.Contains("eligibility_decision", exported, StringComparison.Ordinal);

        await EditFirstRuleAsync(">= 3000");
        await Page.Locator("#dmn-reload").ClickAsync();
        await Expect(Page.GetByText("Reload replaces unsaved changes.", new() { Exact = true })).ToBeVisibleAsync();
        await Page.Locator("#dmn-cancel-reload").ClickAsync();
        await Expect(Page.Locator("#dmn-reload")).ToBeFocusedAsync();
        await Expect(cell).ToHaveValueAsync(">= 3000");
        await Page.Locator("#dmn-reload").ClickAsync();
        await Page.Locator("#dmn-confirm-reload").ClickAsync();
        await Expect(Page.Locator("[data-dmn-dirty]")).ToContainTextAsync("matches the saved snapshot");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LinkedDecisionNavigationOpensTheLogicAndRespectsReadOnly(bool plain)
    {
        await GoToDmnAsync(plain);
        await DmnAction("close-logic").ClickAsync();
        await Expect(Page.Locator(".dmn-editor__drill")).ToHaveCountAsync(0);
        await Page.Locator("#dmn-readonly").CheckAsync();

        var open = BpmnSection().GetByRole(AriaRole.Button, new() { NameRegex = OpenDecision });
        await Expect(open).ToBeVisibleAsync();
        await open.ClickAsync();

        await Expect(Page.Locator(".dmn-editor__drill")).ToBeFocusedAsync();
        await Expect(Page.Locator("[data-dmn-status]")).ToContainTextAsync("Opened decision Eligibility");
        await Page.Locator("#dmn-save").ExpectDisabledAsync();
        await DmnAction("import").ExpectDisabledAsync();
        Assert.False(await RuleCell().IsEditableAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CatalogSelectionAppliesAnUndoableBpmnBinding(bool plain)
    {
        await GoToDmnAsync(plain);
        var picker = await ApplyBpmnResultAsync("selectedResult");

        await BpmnSection().GetByRole(AriaRole.Button, new() { Name = "Undo", Exact = true }).ClickAsync();
        await OpenBpmnResultAsync(picker, plain);
        await Expect(picker.GetByRole(AriaRole.Textbox, new() { Name = "Result variable", Exact = true }))
            .Not.ToHaveValueAsync("selectedResult");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeyboardHistoryStaysWithinTheFocusedEditorAndPreservesInputUndo(bool plain)
    {
        await GoToDmnAsync(plain);
        var picker = await ApplyBpmnResultAsync("selectedResult");
        await EditFirstRuleAsync("<= 2000");
        var cell = RuleCell();
        await Expect(Page.Locator("[data-dmn-history-active]")).ToBeAttachedAsync();

        await DmnAction("validate").FocusAsync();
        await Page.Keyboard.PressAsync("Control+Z");
        await Expect(cell).ToHaveValueAsync("<= 1000");
        await Page.Keyboard.PressAsync("Control+Y");
        await Expect(cell).ToHaveValueAsync("<= 2000");
        await Page.Keyboard.PressAsync("Control+Z");
        await Expect(cell).ToHaveValueAsync("<= 1000");
        await Page.Keyboard.PressAsync("Control+Shift+Z");
        await Expect(cell).ToHaveValueAsync("<= 2000");

        await cell.FocusAsync();
        await cell.PressAsync("Control+A");
        await cell.PressSequentiallyAsync("draft");
        await cell.PressAsync("Control+Z");
        await Expect(cell).ToHaveValueAsync("<= 2000");
        await DmnAction("undo").ExpectDisabledAsync(false);

        await OpenBpmnResultAsync(picker, plain);
        await Expect(picker.GetByRole(AriaRole.Textbox, new() { Name = "Result variable", Exact = true }))
            .ToHaveValueAsync("selectedResult");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NormalizedExportIsStableAndImportRequiresConfirmation(bool plain)
    {
        await GoToDmnAsync(plain);
        var response = await Page.APIRequest.GetAsync($"{app.Origin(plain)}/samples/eligibility.dmn");
        Assert.True(response.Ok);
        var original = await response.BodyAsync();

        await Expect(ModelSection().Locator(".dmn-editor__notices")).ToContainTextAsync("DMN_DRD_SIZE_NORMALIZED");
        await DmnAction("export").ClickAsync();
        var normalized = await DownloadAsync();
        await DmnAction("export").ClickAsync();
        Assert.Equal(normalized, await DownloadAsync());

        var imported = Encoding.UTF8.GetString(original)
            .Replace("name=\"Eligibility\"", "name=\"Imported eligibility\"", StringComparison.Ordinal);
        await DmnAction("import").ClickAsync();
        await Expect(Page.Locator("#dmn-import-heading")).ToBeFocusedAsync();
        await Page.Locator("#dmn-file").SetInputFilesAsync(new FilePayload
        {
            Name = "imported.dmn",
            MimeType = "application/xml",
            Buffer = Encoding.UTF8.GetBytes(imported),
        });

        await Expect(Page.Locator("#dmn-confirm-import")).ToBeVisibleAsync();
        await Expect(ModelSection()).Not.ToContainTextAsync("Imported eligibility");
        await Page.Locator("#dmn-confirm-import").ClickAsync();
        await Expect(ModelSection()).ToContainTextAsync("Imported eligibility");
        await Expect(Page.Locator("[data-dmn-dirty]")).ToContainTextAsync("Unsaved");

        await DmnAction("export").ClickAsync();
        Assert.Contains("Imported eligibility", Encoding.UTF8.GetString(await DownloadAsync()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SupersededFileReadCannotReplaceTheLatestImportOffer(bool plain)
    {
        await GoToDmnAsync(plain);
        var response = await Page.APIRequest.GetAsync($"{app.Origin(plain)}/samples/eligibility.dmn");
        Assert.True(response.Ok);
        var source = Encoding.UTF8.GetString(await response.BodyAsync());
        await DmnAction("import").ClickAsync();

        await Page.EvaluateAsync("""
            () => {
                const originalSlice = Blob.prototype.slice;
                let release;
                const gate = new Promise(resolve => { release = resolve; });
                window.dmnSlowImport = { started: false, finished: false, release: () => release() };
                Blob.prototype.slice = function (...args) {
                    const chunk = originalSlice.apply(this, args);
                    if (this instanceof File && this.name === "slow.dmn") {
                        const read = chunk.arrayBuffer.bind(chunk);
                        chunk.arrayBuffer = async () => {
                            window.dmnSlowImport.started = true;
                            await gate;
                            const result = await read();
                            window.dmnSlowImport.finished = true;
                            return result;
                        };
                    }
                    return chunk;
                };
            }
            """);

        var input = Page.Locator("#dmn-file");
        await input.SetInputFilesAsync(new FilePayload
        {
            Name = "slow.dmn",
            MimeType = "application/xml",
            Buffer = Encoding.UTF8.GetBytes(source.Replace("name=\"Eligibility\"", "name=\"Slow decision\"", StringComparison.Ordinal)),
        });
        await Page.WaitForFunctionAsync("() => window.dmnSlowImport.started");
        await input.SetInputFilesAsync(new FilePayload
        {
            Name = "latest.dmn",
            MimeType = "application/xml",
            Buffer = Encoding.UTF8.GetBytes(source.Replace("name=\"Eligibility\"", "name=\"Latest decision\"", StringComparison.Ordinal)),
        });

        var latestOffer = Page.GetByText("Replace the current model with latest.dmn? Unsaved changes will be lost.", new() { Exact = true });
        await Expect(latestOffer).ToBeVisibleAsync();
        await Page.EvaluateAsync("() => window.dmnSlowImport.release()");
        await Page.WaitForFunctionAsync("() => window.dmnSlowImport.finished");
        await Expect(latestOffer).ToBeVisibleAsync();
        await Page.Locator("#dmn-confirm-import").ClickAsync();
        await Expect(ModelSection()).ToContainTextAsync("Latest decision");
    }

    private ILocator ModelSection() => Page.Locator("section[aria-labelledby='dmn-model-heading']");

    private ILocator BpmnSection() => Page.Locator("section[aria-labelledby='dmn-bpmn-heading']");

    private ILocator DmnAction(string action) => ModelSection().Locator($"[data-dmn-action='{action}']");

    private ILocator RuleCell() => Page.GetByRole(AriaRole.Textbox, new() { Name = "Rule 1, input 1", Exact = true });

    private async Task GoToDmnAsync(bool plain)
    {
        await Page.GotoAsync($"{app.Origin(plain)}/dmn/integration");
        await Expect(Page.Locator(".bpmn-canvas .joint-cell[model-id='check_eligibility']")).ToBeVisibleAsync(new() { Timeout = 45_000 });
        await Expect(RuleCell()).ToBeVisibleAsync();
    }

    private async Task<byte[]> DownloadAsync()
    {
        var download = await Page.RunAndWaitForDownloadAsync(() => Page.Locator("#dmn-download").ClickAsync());
        return await File.ReadAllBytesAsync(await download.PathAsync(), TestContext.Current.CancellationToken);
    }

    private async Task EditFirstRuleAsync(string value)
    {
        var cell = RuleCell();
        await cell.FillAsync(value);
        await cell.PressAsync("Tab");
        await Expect(Page.Locator("[data-dmn-dirty]")).ToContainTextAsync("Unsaved");
    }

    private async Task<ILocator> ApplyBpmnResultAsync(string value)
    {
        var picker = BpmnSection().Locator("[data-bpmn-decision-picker]");
        await picker.Locator("[data-decision-action='choose']").ClickAsync();
        await picker.Locator("[data-decision-action='search']").ClickAsync();
        await picker.Locator("[data-decision-action='select']").ClickAsync();
        await picker.GetByRole(AriaRole.Textbox, new() { Name = "Result variable", Exact = true }).FillAsync(value);
        await picker.Locator("[data-decision-action='apply']").ClickAsync();
        await Expect(picker.Locator("[data-decision-status]").Last).ToContainTextAsync(
            new Regex("applied|updated", RegexOptions.IgnoreCase));
        return picker;
    }

    private static async Task OpenBpmnResultAsync(ILocator picker, bool plain)
    {
        await picker.Locator("[data-decision-action='choose']").ClickAsync();
        if (plain)
        {
            await picker.Locator("[data-decision-action='search']").ClickAsync();
            await picker.Locator("[data-decision-action='select']").ClickAsync();
        }
    }
}
