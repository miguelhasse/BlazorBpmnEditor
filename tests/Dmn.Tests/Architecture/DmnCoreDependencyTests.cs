using System.Reflection;
using System.Xml.Linq;

using Hasseware.AspNetCore.Components.Dmn.Validation;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Architecture;

public sealed class DmnCoreDependencyTests
{
    private static readonly Assembly Core = typeof(DmnValidationReport).Assembly;
    private static readonly string[] ForbiddenPrefixes =
    [
        "Hasseware.AspNetCore.Components.Bpmn",
        "Hasseware.AspNetCore.Components.DmnEditor",
        "Hasseware.FluentUI.",
        "Microsoft.FluentUI.",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.Data.",
        "Microsoft.Extensions.Http",
        "Microsoft.AspNetCore.SignalR",
        "Azure.",
        "AWSSDK.",
        "Npgsql",
        "MySql",
        "StackExchange.Redis",
        "RabbitMQ",
        "ModelContextProtocol",
        "FeelSharp",
        "Camunda",
        "Drools",
    ];

    [Fact]
    public void CoreReferencesNoBpmnKitsRuntimeOrStorageServices()
    {
        var offenders = Core.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(IsForbidden)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void CoreProjectDeclaresNoBpmnKitsRuntimeOrStorageDependencies()
    {
        var sourceRoot = FindSourceRoot();
        var project = XDocument.Load(Path.Combine(sourceRoot, "Dmn", "Hasseware.AspNetCore.Components.Dmn.csproj"));
        var dependencies = project.Descendants()
            .Where(element => element.Name.LocalName is "PackageReference" or "ProjectReference")
            .Select(element =>
            {
                var name = (string?)element.Attribute("Include") ?? string.Empty;
                return element.Name.LocalName == "ProjectReference" ? Path.GetFileNameWithoutExtension(name) : name;
            })
            .Where(IsForbidden)
            .ToArray();

        Assert.Empty(dependencies);
    }

    private static bool IsForbidden(string name) =>
        ForbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static string FindSourceRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "src");
            if (Directory.Exists(Path.Combine(candidate, "Dmn")) && Directory.Exists(Path.Combine(candidate, "Bpmn")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository 'src' directory from the test output folder.");
    }
}
