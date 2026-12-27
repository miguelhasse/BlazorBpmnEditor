using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation.Tests;

/// <summary>Hosts an editor scope without a canvas, so a controller can drive a real <see cref="BpmnEditorSession"/>.</summary>
internal static class SimulationHost
{
    public static BpmnDocument Walkthrough() =>
        Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "simulation-walkthrough.bpmn")));

    public static BpmnDocument Process(string body) => Read($"""
        <?xml version="1.0" encoding="UTF-8"?>
        <definitions xmlns="http://www.omg.org/spec/BPMN/20100524/MODEL" id="defs" targetNamespace="urn:test">
          <message id="Message_Paid" name="paid"/>
          <process id="process" isExecutable="true">
            {body}
          </process>
        </definitions>
        """);

    public static BpmnDocument Read(string xml) => BpmnXmlReader.Read(xml).Document;

    public static string Xml(BpmnDocument document) => BpmnXmlWriter.Write(document).Xml;

    public static IRenderedComponent<BpmnEditorScope> RenderScope(this BunitContext context, BpmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Services.Any(descriptor => descriptor.ServiceType == typeof(BpmnSimulationOptions)))
        {
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            context.Services.AddBpmnComponents();
            context.Services.AddBpmnSimulation();
        }

        return context.Render<BpmnEditorScope>(parameters => parameters.Add(scope => scope.Document, document));
    }

    /// <summary>Takes steps until the predicate holds, failing after a bound so a broken engine cannot hang the run.</summary>
    public static async Task StepUntilAsync(this BpmnSimulationController controller, Func<BpmnSimulationViewState, bool> done)
    {
        for (var steps = 0; steps < 50 && !done(controller.State); steps++)
        {
            var before = controller.State.Position;
            await controller.StepAsync(Xunit.TestContext.Current.CancellationToken);
            if (controller.State.Position == before) break;
        }

        Assert.True(done(controller.State), $"Stopped at {controller.State.Status}, step {controller.State.Position}.");
    }
}
