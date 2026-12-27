using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Bpmn.CamundaFeel;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Microsoft.JSInterop;

namespace Hasseware.AspNetCore.Components.Bpmn.Tests.Components;

public sealed class PackageArchitectureTests
{
    private static readonly Assembly Core = typeof(BpmnCanvas).Assembly;
    private static readonly Assembly Model = typeof(BpmnDocument).Assembly;
    private static readonly string Engine = typeof(Hasseware.Bpmn.Simulation.SimulationSession).Assembly.GetName().Name!;
    private static readonly string Simulation = typeof(Hasseware.AspNetCore.Components.Bpmn.Simulation.BpmnSimulationController).Assembly.GetName().Name!;

    /// <summary>Each package's allowed Hasseware assemblies, and the project references that supply them.</summary>
    /// <remarks>
    /// The kits reach the simulation engine only through the optional integration layer, whose
    /// shared panel base they render; neither kit references the other.
    /// </remarks>
    public static TheoryData<Type, string, string[], string[]> Packages => new()
    {
        { typeof(BpmnDocument), "Bpmn.Model", [], [] },
        { typeof(BpmnCanvas), "Bpmn", [Model.GetName().Name!], [Model.GetName().Name!] },
        { typeof(Hasseware.AspNetCore.Components.Bpmn.Simulation.BpmnSimulationController), "Bpmn.Simulation.Blazor", [Core.GetName().Name!, Engine], [Core.GetName().Name!, Engine] },
        { typeof(BpmnEditor), "BpmnEditor", [Core.GetName().Name!, Simulation, Engine], [Core.GetName().Name!, Simulation] },
        { typeof(FluentBpmnEditor), "FluentUI.BpmnEditor", [Core.GetName().Name!, Simulation, Engine], [Core.GetName().Name!, Simulation] },
        { typeof(BpmnFeelCodeEditor), "Bpmn.CamundaFeel", [Core.GetName().Name!], [Core.GetName().Name!] },
    };

    [Theory, MemberData(nameof(Packages))]
    public void AssemblyAndProjectDependenciesRespectPackageBoundaries(Type marker, string folder, string[] allowed, string[] allowedProjects)
    {
        var references = marker.Assembly.GetReferencedAssemblies();
        var runtime = references.Where(name => name.Name!.StartsWith("Hasseware.", StringComparison.Ordinal))
            .Select(name => name.Name!)
            .Where(name => name != Model.GetName().Name! || marker == typeof(BpmnCanvas));
        Assert.Equal(allowed.Order(), runtime.Order());
        if (marker != typeof(FluentBpmnEditor))
            Assert.DoesNotContain(references, name => name.Name!.StartsWith("Microsoft.FluentUI.", StringComparison.Ordinal));
        else
        {
            Assert.Contains(references, name => name.Name == "Microsoft.FluentUI.AspNetCore.Components");
            Assert.Contains(references, name => name.Name!.StartsWith("Microsoft.FluentUI.AspNetCore.Components.Icons", StringComparison.Ordinal));
        }
        var project = XDocument.Load(Directory.GetFiles(Path.Combine(RepositoryRoot(), "src", folder), "*.csproj").Single());
        var projects = project.Descendants("ProjectReference")
            .Where(element => (string?)element.Attribute("ReferenceOutputAssembly") != "false")
            .Select(element => (string)element.Attribute("Include")!)
            .Where(path => path.EndsWith(".csproj", StringComparison.Ordinal))
            .Select(path => Path.GetFileNameWithoutExtension(path));
        Assert.Equal(allowedProjects.Order(), projects.Order());
        var fluent = project.Descendants("PackageReference").Select(element => (string)element.Attribute("Include")!)
            .Where(name => name.StartsWith("Microsoft.FluentUI.", StringComparison.Ordinal)).Order();
        Assert.Equal(marker == typeof(FluentBpmnEditor)
            ? ["Microsoft.FluentUI.AspNetCore.Components", "Microsoft.FluentUI.AspNetCore.Components.Icons"]
            : [], fluent);
    }

    [Fact]
    public void ModelTargetsNet10AndReferencesOnlyTheBaseClassLibrary()
    {
        Assert.Equal(".NETCoreApp,Version=v10.0", Model.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName);
        Assert.All(Model.GetReferencedAssemblies(), reference =>
            Assert.StartsWith("System.", reference.Name, StringComparison.Ordinal));

        var project = XDocument.Load(Path.Combine(RepositoryRoot(), "src", "Bpmn.Model", "Hasseware.Bpmn.Model.csproj"));
        Assert.DoesNotContain(project.Descendants(), element =>
            element.Name.LocalName is "ProjectReference" or "FrameworkReference" or "PackageReference");
    }

    [Fact]
    public void LegacyCoreTypeNamesResolveToTheModelContracts()
    {
        var exported = Model.GetExportedTypes();
        Assert.Contains(typeof(BpmnDocument), exported);
        Assert.Equal(exported.OrderBy(type => type.FullName), Core.GetForwardedTypes().OrderBy(type => type.FullName));
        Assert.All(exported, type =>
            Assert.Same(type, Type.GetType($"{type.FullName}, {Core.FullName}", throwOnError: true)));
    }

    [Theory]
    [InlineData(typeof(BpmnEditor))]
    [InlineData(typeof(FluentBpmnEditor))]
    [InlineData(typeof(BpmnFeelCodeEditor))]
    public void JavaScriptModuleOwnershipStaysInCanvasAndFeelEditor(Type marker)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var owners = marker.Assembly.GetTypes().Where(type => type.GetCustomAttribute<CompilerGeneratedAttribute>() is null)
            .Where(type => type.GetFields(flags).Any(field => typeof(IJSObjectReference).IsAssignableFrom(field.FieldType))
                || type.GetProperties(flags).Any(property => typeof(IJSObjectReference).IsAssignableFrom(property.PropertyType)));
        Assert.Equal(marker == typeof(BpmnFeelCodeEditor) ? new[] { marker } : [], owners);
    }

    [Theory]
    [InlineData(typeof(BpmnEditorSession))]
    [InlineData(typeof(BpmnEditorState))]
    [InlineData(typeof(BpmnCanvasSurface))]
    [InlineData(typeof(BpmnPropertyScope))]
    public void ContextsCannotBeConstructedByConsumers(Type type) => Assert.Empty(type.GetConstructors());

    [Fact]
    public void CoreInternalsAreVisibleOnlyToTestsAndBenchmarks()
    {
        var friends = Core.GetCustomAttributes<InternalsVisibleToAttribute>().Select(attribute => new AssemblyName(attribute.AssemblyName).Name!);
        Assert.All(friends, name => Assert.True(name.EndsWith(".Tests", StringComparison.Ordinal)
            || name is "Hasseware.AspNetCore.Components.Bpmn.Benchmarks"
                or "Hasseware.AspNetCore.Components.Bpmn.Tools"
                or "Bpmn.AotSmoke", $"Unexpected friend assembly: {name}"));
        Assert.DoesNotContain(typeof(BpmnEditor).Assembly.GetName().Name!, friends);
        Assert.DoesNotContain(typeof(FluentBpmnEditor).Assembly.GetName().Name!, friends);
    }

    [Theory]
    [InlineData("EditorDemo.razor")]
    [InlineData("Gallery.razor")]
    [InlineData("FeelAuthoringHarness.razor")]
    public void DemoEditorSurfacesRenderDialogProviderInsideInteractiveScope(string page)
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(), "playground", "Bpmn.Fluent.Demo.Client", "Pages", page));
        Assert.Equal(1, source.Split("<FluentDialogProvider />", StringSplitOptions.None).Length - 1);
        if (page != "FeelAuthoringHarness.razor")
        {
            Assert.Contains("@rendermode @(new InteractiveWebAssemblyRenderMode(prerender: false))", source, StringComparison.Ordinal);
        }
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "Bpmn"))) return directory.FullName;
        throw new InvalidOperationException("Cannot locate repository root.");
    }
}
