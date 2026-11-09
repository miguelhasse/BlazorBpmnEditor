using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Browser.Tests;

public sealed class BrowserHostFixture : IAsyncLifetime
{
    private readonly ConcurrentQueue<string> _errors = new();
    private Process? _process;

    public string BaseUrl { get; private set; } = string.Empty;
    public string RepositoryRoot { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        RepositoryRoot = FindRepositoryRoot();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        BaseUrl = $"http://127.0.0.1:{port.ToString(CultureInfo.InvariantCulture)}";

        var project = Path.Combine(RepositoryRoot, "tests", "FluentUI.BpmnEditor.Dmn.Tests", "Browser", "Host",
            "Hasseware.FluentUI.AspNetCore.Components.BpmnEditor.Dmn.Browser.Host.csproj");
        var configuration = AppContext.BaseDirectory.Contains(
            $"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
            ? "Release" : "Debug";
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("run");
        start.ArgumentList.Add("--project");
        start.ArgumentList.Add(project);
        start.ArgumentList.Add("--configuration");
        start.ArgumentList.Add(configuration);
        start.ArgumentList.Add("--no-build");
        start.ArgumentList.Add("--no-launch-profile");
        start.Environment["ASPNETCORE_URLS"] = BaseUrl;
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";

        _process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the browser test host.");
        _process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is { } line) _errors.Enqueue(line);
        };
        _process.BeginErrorReadLine();
        _process.BeginOutputReadLine();

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
            while (DateTimeOffset.UtcNow < deadline)
            {
                if (_process.HasExited)
                {
                    throw new InvalidOperationException($"Browser test host exited: {string.Join(Environment.NewLine, _errors)}");
                }

                try
                {
                    using var response = await client.GetAsync(new Uri(BaseUrl));
                    if (response.IsSuccessStatusCode) return;
                }
                catch (HttpRequestException)
                {
                }
                catch (TaskCanceledException)
                {
                }

                await Task.Delay(250);
            }

            throw new TimeoutException("Browser test host did not become ready.");
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public ValueTask DisposeAsync()
    {
        if (_process is { HasExited: false })
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit(10_000);
        }

        _process?.Dispose();
        return ValueTask.CompletedTask;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "FluentUI.BpmnEditor.Dmn"))
                && Directory.Exists(Path.Combine(directory.FullName, "tests", "FluentUI.BpmnEditor.Dmn.Tests")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }
}
