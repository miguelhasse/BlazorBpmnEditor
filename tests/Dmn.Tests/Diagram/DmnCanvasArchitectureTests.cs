using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.JSInterop;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnCanvasArchitectureTests
{
    [Fact]
    public void CanvasBridgeAndStencilPreserveCoreBoundaries()
    {
        var assembly = typeof(DmnJointDiagram).Assembly;
        var callbacks = assembly.GetTypes().SelectMany(type => type.GetMethods())
            .Where(method => method.IsDefined(typeof(JSInvokableAttribute))).ToArray();
        Assert.NotEmpty(callbacks);
        Assert.All(callbacks, method => Assert.Equal(typeof(DmnJointDiagramEventBridge), method.DeclaringType));
        Assert.DoesNotContain(typeof(DmnStencilPanelBase).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public),
            field => typeof(IJSObjectReference).IsAssignableFrom(field.FieldType));
        Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference =>
            reference.Name!.Contains(".Bpmn", StringComparison.Ordinal)
            || reference.Name.Contains("Fluent", StringComparison.Ordinal)
            || reference.Name.EndsWith(".DmnEditor", StringComparison.Ordinal));
    }

    [Fact]
    public void CanvasScriptsMirrorBpmnModuleLayoutWithoutBpmnDependencies()
    {
        var source = Path.Combine(FindRepositoryRoot().FullName, "src", "Dmn.Scripts", "src");
        foreach (var module in new[]
        {
            "a11y", "canvas", "editing", "graph", "icons", "input", "interop", "labels", "markers", "routing", "rules", "shapes",
            "snapping", "viewport",
        })
        {
            Assert.True(Directory.Exists(Path.Combine(source, module)), module);
        }

        Assert.False(File.Exists(Path.Combine(source, "canvas-editor.ts")));
        Assert.False(File.Exists(Path.Combine(source, "dmn-joint-diagram.ts")));
        Assert.All(Directory.EnumerateFiles(source, "*.ts", SearchOption.AllDirectories), file =>
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("Bpmn.Scripts", text, StringComparison.Ordinal);
            Assert.DoesNotContain("@joint/plus", text, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void AuthoredDmnTypeScriptBelongsOnlyToScriptsProject()
    {
        var root = FindRepositoryRoot();
        foreach (var project in new[] { "Dmn", "DmnEditor", "FluentUI.DmnEditor" })
        {
            var directory = Path.Combine(root.FullName, "src", project);
            Assert.DoesNotContain(Directory.EnumerateFiles(directory, "*.ts", SearchOption.AllDirectories),
                file => !Path.GetRelativePath(directory, file).Split(Path.DirectorySeparatorChar)
                    .Any(segment => segment is "obj" or "bin"));
        }
    }

    [Fact]
    public void CanvasCreationSizesMatchShapeDefaults()
    {
        var constants = File.ReadAllText(Path.Combine(
            FindRepositoryRoot().FullName, "src", "Dmn.Scripts", "src", "shapes", "constants.ts"));
        var decision = Regex.Match(
            constants, @"DECISION_SIZE = Object\.freeze\(\{ width: (\d+), height: (\d+) \}\)");
        Assert.True(decision.Success);
        var sizes = Regex.Matches(
                constants, @"(\d): (?:Object\.freeze\(\{ width: (\d+), height: (\d+) \}\)|DECISION_SIZE)")
            .ToDictionary(
                match => (DmnDiagramShapeKind)int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                match => match.Groups[2].Success
                    ? (double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture), double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture))
                    : (double.Parse(decision.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(decision.Groups[2].Value, CultureInfo.InvariantCulture)));

        var kinds = Enum.GetValues<DmnDiagramShapeKind>().Where(kind => (int)kind > 0).ToArray();
        Assert.Equal(kinds.Length, sizes.Count);
        Assert.All(kinds, kind => Assert.Equal(DmnDiagramShapeDefaults.SizeOf(kind), sizes[kind]));
    }

    private static DirectoryInfo FindRepositoryRoot()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "src", "Dmn.Scripts")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return root;
    }
}
