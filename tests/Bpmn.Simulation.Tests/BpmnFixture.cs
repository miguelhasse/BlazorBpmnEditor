using System.Text.Json;

using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;
using Hasseware.Bpmn.Simulation;

namespace Hasseware.Bpmn.Simulation.Tests;

/// <summary>Builds BPMN documents for tests from compact process bodies.</summary>
internal static class BpmnFixture
{
    public static BpmnDocument Process(string body, string extra = "", string id = "process") => Read($"""
        <?xml version="1.0" encoding="UTF-8"?>
        <definitions xmlns="http://www.omg.org/spec/BPMN/20100524/MODEL"
                     xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                     id="defs" targetNamespace="urn:test">
          {extra}
          <process id="{id}" isExecutable="true">
            {body}
          </process>
        </definitions>
        """);

    public static BpmnDocument Definitions(string content) => Read($"""
        <?xml version="1.0" encoding="UTF-8"?>
        <definitions xmlns="http://www.omg.org/spec/BPMN/20100524/MODEL"
                     xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                     id="defs" targetNamespace="urn:test">
          {content}
        </definitions>
        """);

    public static BpmnDocument Read(string xml) => BpmnXmlReader.Read(xml).Document;

    public static BpmnDocument Sample(string name) =>
        Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", name)));

    public static string Flow(string id, string source, string target, string? condition = null) => condition is null
        ? $"""<sequenceFlow id="{id}" sourceRef="{source}" targetRef="{target}"/>"""
        : $"""<sequenceFlow id="{id}" sourceRef="{source}" targetRef="{target}"><conditionExpression xsi:type="tFormalExpression">{System.Security.SecurityElement.Escape(condition)}</conditionExpression></sequenceFlow>""";

    public static Dictionary<string, JsonElement> Vars(params (string Name, object? Value)[] values) =>
        values.ToDictionary(pair => pair.Name, pair => pair.Value switch
        {
            null => SimulationValue.Null,
            bool flag => SimulationValue.From(flag),
            int number => SimulationValue.From((long)number),
            long number => SimulationValue.From(number),
            double number => SimulationValue.From(number),
            string text => SimulationValue.From(text),
            JsonElement element => element,
            _ => throw new ArgumentException($"Unsupported value {pair.Value}."),
        }, StringComparer.Ordinal);

    public static async Task<SimulationSession> StartedAsync(BpmnDocument document, SimulationOptions? options = null, string? start = null, IReadOnlyDictionary<string, JsonElement>? variables = null)
    {
        var session = SimulationSession.Create(document, options);
        var result = await session.StartAsync(start, variables, TestContext.Current.CancellationToken);
        Assert.True(result.Accepted, string.Join("; ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        await session.RunAsync(cancellationToken: TestContext.Current.CancellationToken);
        return session;
    }

    public static int Visits(this SimulationSnapshot snapshot, string nodeId) => snapshot.NodeActivations.GetValueOrDefault(nodeId);

    public static int Traversals(this SimulationSnapshot snapshot, string flowId) => snapshot.FlowTraversals.GetValueOrDefault(flowId);

    public static SimulationActivityInstance Waiting(this SimulationSnapshot snapshot, string nodeId) =>
        snapshot.Activities.Values.Single(activity => activity.NodeId == nodeId && activity.State == SimulationActivityState.Waiting);
}
