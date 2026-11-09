using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Hasseware.AspNetCore.Components.Bpmn.E2E.Tests;

public sealed class DemoProjectArchitectureTests
{
    [Fact]
    public void PlainDemoGraphContainsNoFluentPackagesOrProjects()
    {
        var root = RepositoryRoot();
        var pending = new Stack<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        pending.Push(Path.Combine(root, "playground", "Bpmn.Demo", "Bpmn.Demo.csproj"));
        while (pending.TryPop(out var project))
        {
            if (!visited.Add(project)) continue;
            Assert.DoesNotContain("Fluent", Path.GetFileName(project), StringComparison.OrdinalIgnoreCase);
            var document = XDocument.Load(project);
            foreach (var package in document.Descendants("PackageReference"))
            {
                Assert.DoesNotContain("FluentUI", (string)package.Attribute("Include")!, StringComparison.OrdinalIgnoreCase);
            }
            foreach (var reference in document.Descendants("ProjectReference"))
            {
                var include = ((string)reference.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar);
                pending.Push(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!, include)));
            }
        }
        Assert.Contains(visited, file => Path.GetFileName(file) == "Bpmn.Demo.Shared.csproj");
    }

    [Fact]
    public void HostsExposeTheSameRoutesWithoutKitQueryParameters()
    {
        var root = RepositoryRoot();
        var plain = Routes(root, "Bpmn.Demo");
        var fluent = Routes(root, "Bpmn.Fluent.Demo");
        Assert.NotEmpty(plain);
        Assert.Equal(plain, fluent);
        Assert.Contains("/dmn/integration", plain);
        Assert.Contains("/feel-authoring-server", plain);
        foreach (var pair in new[] { "Bpmn.Demo", "Bpmn.Fluent.Demo" })
        {
            foreach (var directory in new[] { pair, $"{pair}.Client" })
            {
                foreach (var source in Sources(Path.Combine(root, "playground", directory)))
                {
                    var text = File.ReadAllText(source);
                    Assert.DoesNotContain("SupplyParameterFromQuery(Name = \"plain\")", text, StringComparison.Ordinal);
                    Assert.DoesNotContain("?plain=", text, StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void FluentDemoLinksCanonicalSamplesAndBothClientsUseSharedInfrastructure()
    {
        var playground = Path.Combine(RepositoryRoot(), "playground");
        var fluent = Path.Combine(playground, "Bpmn.Fluent.Demo");
        Assert.False(Directory.Exists(Path.Combine(fluent, "wwwroot", "samples")));
        var project = XDocument.Load(Path.Combine(fluent, "Bpmn.Fluent.Demo.csproj"));
        Assert.Contains(project.Descendants("Content"), item =>
            ((string?)item.Attribute("Include"))?.Contains(@"..\Bpmn.Demo\wwwroot\samples\", StringComparison.Ordinal) == true);
        foreach (var client in new[] { "Bpmn.Demo.Client", "Bpmn.Fluent.Demo.Client" })
        {
            var document = XDocument.Load(Path.Combine(playground, client, $"{client}.csproj"));
            Assert.Contains(document.Descendants("ProjectReference"), item =>
                ((string?)item.Attribute("Include"))?.EndsWith(@"Bpmn.Demo.Shared\Bpmn.Demo.Shared.csproj", StringComparison.Ordinal) == true);
            Assert.False(Directory.Exists(Path.Combine(playground, client, "Resources")));
        }
    }

    private static string[] Routes(string root, string host) =>
        new[] { host, $"{host}.Client" }
            .SelectMany(name => Sources(Path.Combine(root, "playground", name)))
            .Where(file => file.EndsWith(".razor", StringComparison.Ordinal))
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), "@page\\s+\"([^\"]+)\"")
                .Select(match => match.Groups[1].Value))
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static IEnumerable<string> Sources(string directory) =>
        Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj")
                && (file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".razor", StringComparison.Ordinal)));

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BlazorBpmnEditor.slnx"))) return directory.FullName;
        }
        throw new InvalidOperationException("Could not locate repository root.");
    }
}
