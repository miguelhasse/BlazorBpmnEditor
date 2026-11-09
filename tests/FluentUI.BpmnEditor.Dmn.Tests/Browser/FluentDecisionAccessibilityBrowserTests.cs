using System.Text.Json;
using Microsoft.Playwright;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Browser.Tests;

public sealed class FluentDecisionAccessibilityBrowserTests(BrowserHostFixture host)
    : IClassFixture<BrowserHostFixture>, IAsyncLifetime
{
    private IPlaywright _playwright = default!;
    private IBrowserContext _browser = default!;
    private IPage _page = default!;
    private string _profile = string.Empty;

    public async ValueTask InitializeAsync()
    {
        _profile = Path.Combine(host.RepositoryRoot, "tests", "FluentUI.BpmnEditor.Dmn.Tests", "Browser",
            ".browser-profile-" + Guid.NewGuid().ToString("N"));
        _playwright = await Playwright.CreateAsync();
        try
        {
            _browser = await _playwright.Chromium.LaunchPersistentContextAsync(_profile, new() { Headless = true });
        }
        catch (PlaywrightException)
        {
            _browser = await _playwright.Chromium.LaunchPersistentContextAsync(_profile, new() { Headless = true });
        }

        _page = await _browser.NewPageAsync();
        await _page.SetContentAsync("<button>Connection check</button>");
        Assert.Equal(1, await _page.GetByRole(AriaRole.Button, new() { Name = "Connection check", Exact = true }).CountAsync());
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null) await _browser.CloseAsync();
        _playwright?.Dispose();
        if (Directory.Exists(_profile)) Directory.Delete(_profile, recursive: true);
    }

    [Fact]
    public async Task FocusedRequiredInputExposesAndClearsItsValidationError()
    {
        var input = await ShowInvalidBindingAsync();
        var accessibility = await ReadFocusedInputAccessibilityAsync("[data-decision-field=result-variable]");

        Assert.True(await input.EvaluateAsync<bool>("element => element.matches(':focus')"));
        Assert.Equal("textbox", accessibility.Role);
        Assert.Equal("Result variable", accessibility.Name);
        Assert.True(accessibility.Required);
        Assert.Equal("true", accessibility.Invalid);
        Assert.Contains("A Zeebe result variable is required.", accessibility.Description ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("A Zeebe result variable is required.",
            await _page.Locator("[data-decision-edit-status][role=alert]").InnerTextAsync(), StringComparison.Ordinal);

        await _page.EvaluateAsync("() => document.documentElement.style.setProperty('--colorNeutralBackground1', 'rgb(13, 27, 41)')");
        Assert.Equal("rgb(13, 27, 41)",
            await input.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));

        await input.FillAsync("shippingResult");
        await Assertions.Expect(input).Not.ToHaveAttributeAsync("aria-invalid", "true");
        accessibility = await ReadFocusedInputAccessibilityAsync("[data-decision-field=result-variable]");
        Assert.NotEqual("true", accessibility.Invalid);
        Assert.Null(accessibility.Description);
    }

    [Fact]
    public async Task FocusedSelectExposesValidationAndPreservesUnknownImportedValue()
    {
        await OpenPickerAsync("?binding=vendorMode");
        var picker = _page.Locator("[data-bpmn-decision-picker]");
        var binding = picker.GetByRole(AriaRole.Combobox, new() { Name = "Binding", Exact = true });
        Assert.Equal("vendorMode", await binding.InputValueAsync());
        await picker.Locator("[data-decision-field=result-variable]").FillAsync("shippingResult");
        await picker.Locator("[data-decision-action=select]").ClickAsync();
        await picker.Locator("[data-decision-action=apply]").ClickAsync();
        await picker.Locator("[data-decision-edit-status][role=alert]").WaitForAsync();
        await binding.FocusAsync();

        var accessibility = await ReadFocusedInputAccessibilityAsync("[data-decision-field=binding]");
        Assert.Equal("combobox", accessibility.Role);
        Assert.Equal("Binding", accessibility.Name);
        Assert.Equal("true", accessibility.Invalid);
        Assert.Contains("Use latest, deployment or versionTag.", accessibility.Description ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal("vendorMode", await binding.InputValueAsync());
        await binding.SelectOptionAsync("latest");
        await Assertions.Expect(binding).Not.ToHaveAttributeAsync("aria-invalid", "true");
        accessibility = await ReadFocusedInputAccessibilityAsync("[data-decision-field=binding]");
        Assert.NotEqual("true", accessibility.Invalid);
        Assert.Null(accessibility.Description);
    }

    [Fact]
    public async Task KeyboardSelectMakesVersionTagRequiredAndAccessible()
    {
        await OpenPickerAsync("?binding=deployment");
        var picker = _page.Locator("[data-bpmn-decision-picker]");
        await picker.Locator("[data-decision-field=result-variable]").FillAsync("shippingResult");
        await picker.Locator("[data-decision-action=select]").ClickAsync();
        var binding = picker.GetByRole(AriaRole.Combobox, new() { Name = "Binding", Exact = true });
        Assert.Equal("deployment", await binding.InputValueAsync());
        await binding.FocusAsync();
        await binding.PressAsync("End");
        await Assertions.Expect(binding).ToHaveValueAsync("versionTag");
        var tag = picker.GetByRole(AriaRole.Textbox, new() { Name = "Version tag", Exact = true });
        await Assertions.Expect(tag).ToHaveAttributeAsync("required", "");
        await picker.Locator("[data-decision-action=apply]").ClickAsync();
        await picker.Locator("[data-decision-edit-status][role=alert]").WaitForAsync();
        await tag.FocusAsync();

        var accessibility = await ReadFocusedInputAccessibilityAsync("[data-decision-field=version-tag]");
        Assert.Equal("textbox", accessibility.Role);
        Assert.Equal("Version tag", accessibility.Name);
        Assert.True(accessibility.Required);
        Assert.Equal("true", accessibility.Invalid);
        Assert.Contains("requires a version tag", accessibility.Description ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReadOnlyLinkedDecisionCanBeOpenedButNotEdited()
    {
        await OpenPickerAsync();
        var picker = _page.Locator("[data-bpmn-decision-picker]");
        var result = picker.Locator("[data-decision-action=select]");
        await result.ClickAsync();
        await Assertions.Expect(result).ToHaveAttributeAsync("aria-pressed", "true");
        await picker.Locator("[data-decision-field=result-variable]").FillAsync("shippingResult");
        await picker.Locator("[data-decision-action=apply]").ClickAsync();
        var choose = picker.GetByRole(AriaRole.Button, new() { Name = "Choose or edit decision", Exact = true });
        await Assertions.Expect(picker.Locator("[data-decision-field=result-variable]")).ToHaveCountAsync(0);
        await _page.Locator("#readonly").ClickAsync();
        await Assertions.Expect(choose).ToHaveCountAsync(0);
        var current = picker.Locator("input[data-decision-field=current]");
        Assert.False(await current.IsEditableAsync());
        Assert.Equal("Shipping", await current.InputValueAsync());
        var open = picker.GetByRole(AriaRole.Button, new() { Name = "Open linked decision", Exact = true });
        await Assertions.Expect(open).ToBeEnabledAsync();
        await open.ClickAsync();
        await Assertions.Expect(picker.Locator("[data-decision-open-status]")).ToContainTextAsync("Decision opened.");
        Assert.Equal("Shipping", await current.InputValueAsync());
    }

    private async Task<ILocator> ShowInvalidBindingAsync()
    {
        await OpenPickerAsync();
        var picker = _page.Locator("[data-bpmn-decision-picker]");
        await picker.Locator("[data-decision-action=select]").ClickAsync();
        await picker.Locator("[data-decision-action=apply]").ClickAsync();
        await picker.Locator("[data-decision-edit-status][role=alert]").WaitForAsync();
        var input = picker.Locator("input[data-decision-field=result-variable]");
        await input.FocusAsync();
        return input;
    }

    private async Task OpenPickerAsync(string query = "")
    {
        await _page.GotoAsync(host.BaseUrl + query);
        var picker = _page.Locator("[data-bpmn-decision-picker]");
        await picker.GetByRole(AriaRole.Button, new() { Name = "Choose or edit decision", Exact = true }).ClickAsync();
        await picker.GetByRole(AriaRole.Searchbox, new() { Name = "Search decisions", Exact = true }).WaitForAsync();
    }

    private async Task<FocusedInputAccessibility> ReadFocusedInputAccessibilityAsync(string selector)
    {
        await using var cdp = await _page.Context.NewCDPSessionAsync(_page);
        var document = Result(await cdp.SendAsync("DOM.getDocument", new() { ["depth"] = -1, ["pierce"] = true }));
        var root = document.GetProperty("root").GetProperty("nodeId").GetInt32();
        var input = Result(await cdp.SendAsync("DOM.querySelector",
            new() { ["nodeId"] = root, ["selector"] = selector }))
            .GetProperty("nodeId").GetInt32();
        Assert.NotEqual(0, input);
        var tree = Result(await cdp.SendAsync("Accessibility.getPartialAXTree",
            new() { ["nodeId"] = input, ["fetchRelatives"] = false }));
        var node = tree.GetProperty("nodes")[0];
        var properties = node.GetProperty("properties").EnumerateArray().ToArray();
        var invalidProperty = properties.FirstOrDefault(item => item.GetProperty("name").GetString() == "invalid");
        var invalid = invalidProperty.ValueKind == JsonValueKind.Undefined ? null
            : invalidProperty.GetProperty("value").GetProperty("value").GetString();
        var requiredProperty = properties.FirstOrDefault(item => item.GetProperty("name").GetString() == "required");
        var required = requiredProperty.ValueKind != JsonValueKind.Undefined
            && requiredProperty.GetProperty("value").GetProperty("value").GetBoolean();
        var description = node.TryGetProperty("description", out var value)
            ? value.GetProperty("value").GetString() : null;
        return new(node.GetProperty("role").GetProperty("value").GetString(),
            node.GetProperty("name").GetProperty("value").GetString(), invalid, required, description);
    }

    private static JsonElement Result(JsonElement? response) =>
        response ?? throw new InvalidOperationException("Chromium returned an empty accessibility response.");

    private sealed record FocusedInputAccessibility(string? Role, string? Name, string? Invalid, bool Required, string? Description);
}
