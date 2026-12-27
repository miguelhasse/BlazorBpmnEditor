using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

using Hasseware.AspNetCore.Components.Bpmn.Serialization;
using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Scenarios;

using static Hasseware.Bpmn.Simulation.Tests.BpmnFixture;

namespace Hasseware.Bpmn.Simulation.Tests;

public sealed class ArchitectureTests
{
    private static readonly Assembly Simulation = typeof(SimulationSession).Assembly;

    [Fact]
    public void ReferencesOnlyTheBpmnModelAndTheBaseClassLibrary()
    {
        var references = Simulation.GetReferencedAssemblies().Select(reference => reference.Name!).ToList();

        Assert.Contains("Hasseware.Bpmn.Model", references);
        Assert.All(references, name => Assert.True(
            name == "Hasseware.Bpmn.Model" || name.StartsWith("System", StringComparison.Ordinal) || name is "netstandard" or "mscorlib",
            $"Unexpected dependency '{name}'."));
    }

    [Fact]
    public void DoesNotTouchBpmnDiGeometry()
    {
        using var stream = File.OpenRead(Simulation.Location);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        string[] geometry = ["BpmnDiagram", "BpmnPlane", "BpmnShape", "BpmnEdge", "BpmnLabel", "BpmnLabelStyle"];

        var typeReferences = metadata.TypeReferences.Select(handle => metadata.GetString(metadata.GetTypeReference(handle).Name)).ToList();
        var memberReferences = metadata.MemberReferences.Select(handle => metadata.GetString(metadata.GetMemberReference(handle).Name)).ToList();

        Assert.DoesNotContain(typeReferences, geometry.Contains);
        Assert.DoesNotContain("get_Diagrams", memberReferences);
    }

    [Fact]
    public void TargetsDotNet10()
    {
        var framework = Simulation.GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>();

        Assert.Equal(".NETCoreApp,Version=v10.0", framework?.FrameworkName);
    }

    [Fact]
    public void DefaultServicesHaveNoSideEffects()
    {
        var options = new SimulationOptions();

        Assert.IsType<DefaultSimulationActivityHandler>(options.ActivityHandler);
        Assert.IsType<BasicSimulationExpressionEvaluator>(options.ExpressionEvaluator);
        Assert.IsType<DocumentSimulationProcessResolver>(options.ProcessResolver);
        Assert.IsType<Iso8601SimulationTimerResolver>(options.TimerResolver);
        Assert.False(options.AdvanceTimeAutomatically);
    }

    [Theory]
    [InlineData("simple-process.bpmn")]
    [InlineData("order-process.bpmn")]
    [InlineData("nested-subprocesses.bpmn")]
    public async Task SimulatingSamplesNeverMutatesTheDocument(string sample)
    {
        var document = Sample(sample);
        var before = BpmnJsonWriter.Write(document);
        var result = await SimulationScenarioRunner.RunAsync(document, new SimulationScenario(), new SimulationOptions { AdvanceTimeAutomatically = true }, TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.Transitions);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Severity == SimulationDiagnosticSeverity.Error);
        Assert.Equal(before, BpmnJsonWriter.Write(document));
    }

    [Fact]
    public void PublicTypesLiveInDocumentedNamespaces()
    {
        string[] namespaces =
        [
            "Hasseware.Bpmn.Simulation",
            "Hasseware.Bpmn.Simulation.Hosting",
            "Hasseware.Bpmn.Simulation.Journal",
            "Hasseware.Bpmn.Simulation.Scenarios",
        ];

        Assert.All(Simulation.GetExportedTypes(), type => Assert.Contains(type.Namespace, namespaces));
    }
}
