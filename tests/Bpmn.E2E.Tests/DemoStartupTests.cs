using System.Collections.Concurrent;
using Hasseware.AspNetCore.Components.Bpmn.E2E.Tests.Fixtures;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace Hasseware.AspNetCore.Components.Bpmn.E2E.Tests;

public sealed class DemoStartupTests(DemoAppFixture app) : PageTest, IClassFixture<DemoAppFixture>
{
    [Theory]
    [InlineData(true, "/", "main h1")]
    [InlineData(false, "/", "main h1")]
    [InlineData(true, "/editor", ".bpmn-canvas .joint-cell")]
    [InlineData(false, "/editor", ".bpmn-canvas .joint-cell")]
    [InlineData(true, "/dmn", ".dmn-joint-diagram .dmn-shape")]
    [InlineData(false, "/dmn", ".dmn-joint-diagram .dmn-shape")]
    public async Task ClientContentLoadsBeyondServerRenderedShell(bool plain, string route, string contentSelector)
    {
        var errors = new ConcurrentQueue<string>();
        Page.PageError += (_, error) => errors.Enqueue(error);
        Page.Response += (_, response) =>
        {
            if (response.Status >= 400
                && (response.Request.ResourceType is "script" or "stylesheet"
                    || new Uri(response.Url).AbsolutePath.EndsWith(".wasm", StringComparison.Ordinal)))
            {
                errors.Enqueue($"{response.Status}: {response.Url}");
            }
        };
        Page.RequestFailed += (_, request) => errors.Enqueue($"{request.Failure}: {request.Url}");

        await Page.GotoAsync($"{app.Origin(plain)}{route}");
        await Expect(Page.Locator(contentSelector).First).ToBeVisibleAsync();
        await Expect(Page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
        Assert.Equal(string.Empty, string.Join(Environment.NewLine, errors));
    }
}
