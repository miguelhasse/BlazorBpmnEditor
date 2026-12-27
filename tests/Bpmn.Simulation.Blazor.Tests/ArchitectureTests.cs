using System.Reflection;
using Hasseware.Bpmn.Simulation;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation.Tests;

/// <summary>Package boundaries of the optional Blazor integration.</summary>
public sealed class ArchitectureTests
{
    [Fact]
    public void DependsOnCoreAndTheEngineButOnNoUiKit()
    {
        var references = typeof(BpmnSimulationController).Assembly.GetReferencedAssemblies().Select(name => name.Name).ToList();

        Assert.Contains("Hasseware.AspNetCore.Components.Bpmn", references);
        Assert.Contains("Hasseware.Bpmn.Simulation", references);
        Assert.DoesNotContain(references, name => name is not null && (name.Contains("BpmnEditor", StringComparison.Ordinal) || name.Contains("FluentUI", StringComparison.Ordinal)));
    }

    [Fact]
    public void TheEngineStillKnowsNothingOfBlazor()
    {
        var references = typeof(SimulationSession).Assembly.GetReferencedAssemblies().Select(name => name.Name).ToList();

        Assert.DoesNotContain(references, name => name is not null && (name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal) || name.StartsWith("Microsoft.JSInterop", StringComparison.Ordinal) || name.StartsWith("Hasseware.AspNetCore", StringComparison.Ordinal)));
    }

    [Fact]
    public void DeclaresNoJavaScriptInterop()
    {
        // BpmnCanvas owns the JS object reference and BpmnCanvasEventBridge the [JSInvokable] methods; the
        // integration reaches the canvas only through the editor session's execution overlay.
        var types = typeof(BpmnSimulationController).Assembly.GetTypes();

        Assert.DoesNotContain(types, type => type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Any(method => method.GetCustomAttributes().Any(attribute => attribute.GetType().Name == "JSInvokableAttribute")));
        Assert.DoesNotContain(types, type => type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Any(field => field.FieldType.FullName?.StartsWith("Microsoft.JSInterop.IJS", StringComparison.Ordinal) == true));
    }
}
