using Hasseware.AspNetCore.Components.Bpmn.E2E.Tests.Fixtures;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace Hasseware.AspNetCore.Components.Bpmn.E2E.Tests;

public sealed class CompatibilityTests(DemoAppFixture app) : PageTest, IClassFixture<DemoAppFixture>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CustomRegistryRetainsParametersInjectionAndCallbacksInBothKits(bool plain)
    {
        var origin = app.Origin(plain);
        await Page.GotoAsync($"{origin}/compatibility");
        var section = plain ? "#compatibility-standard" : "#compatibility-fluent";
        var input = Page.Locator(section).GetByRole(AriaRole.Textbox);
        await Expect(input).ToHaveValueAsync("Preserved parameter", new() { Timeout = 30_000 });
        await Expect(Page.Locator($"{section} [data-injected-navigation]")).ToHaveTextAsync($"{origin}/compatibility");

        await input.FillAsync("Preserved callback");
        await input.PressAsync("Tab");
        await Expect(Page.Locator("#compatibility-value")).ToHaveTextAsync("Preserved callback");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Toggle read-only" }).ClickAsync();
        await Expect(input).ToHaveAttributeAsync("readonly", "");
    }
}
