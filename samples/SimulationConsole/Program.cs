using System.Globalization;

using Hasseware.AspNetCore.Components.Bpmn.Serialization;
using Hasseware.Bpmn.Simulation;
using Hasseware.Bpmn.Simulation.Journal;
using Hasseware.Bpmn.Simulation.Scenarios;

// Usage: SimulationConsole [process.bpmn] [scenario.json]
var bpmnPath = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "order-process.bpmn");
var scenarioPath = args.Length > 1 ? args[1] : Path.Combine(AppContext.BaseDirectory, "order-scenario.json");

var document = BpmnXmlReader.Read(await File.ReadAllTextAsync(bpmnPath)).Document;
var scenario = SimulationScenarioSerializer.Deserialize(await File.ReadAllTextAsync(scenarioPath));

var compilation = SimulationCompiler.Compile(document, scenario.ProcessId);
foreach (var diagnostic in compilation.Diagnostics)
{
    Console.WriteLine($"{diagnostic.Severity,-7} {diagnostic.Code} {diagnostic.ElementId}: {diagnostic.Message}");
}

var result = await SimulationScenarioRunner.RunAsync(document, scenario);

Console.WriteLine();
Console.WriteLine($"Scenario '{scenario.Name}' on process '{result.Snapshot.ProcessId}'");
foreach (var transition in result.Transitions)
{
    Console.WriteLine($"#{transition.Number.ToString(CultureInfo.InvariantCulture),-3} {transition.Input.Kind}");
    foreach (var entry in transition.Entries.Where(entry => entry.Kind is not SimulationJournalEntryKind.TokenCreated and not SimulationJournalEntryKind.TokenConsumed))
    {
        Console.WriteLine($"     {entry.Time:HH:mm} {entry.Kind,-20} {entry.ElementId} {entry.Detail}");
    }
}

Console.WriteLine();
Console.WriteLine($"Status:    {result.Snapshot.Status} (expected {scenario.ExpectedStatus ?? SimulationStatus.Completed})");
Console.WriteLine($"Clock:     {result.Snapshot.Clock:O}");
foreach (var (name, value) in result.Snapshot.Variables)
{
    Console.WriteLine($"Variable:  {name} = {value.GetRawText()}");
}

// The timeline replays without any host service and must reproduce the same state.
await using var replayed = await SimulationSession.RestoreAsync(
    document,
    result.Transitions,
    new SimulationOptions { StartTime = scenario.StartTime ?? DateTimeOffset.UnixEpoch });
Console.WriteLine($"Replay:    {(SimulationJournalSerializer.Serialize(replayed.Snapshot) == SimulationJournalSerializer.Serialize(result.Snapshot) ? "equivalent" : "DIVERGED")}");

return result.Succeeded ? 0 : 1;
