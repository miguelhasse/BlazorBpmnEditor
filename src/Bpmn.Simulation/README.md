# Hasseware.Bpmn.Simulation

Deterministic, headless BPMN 2.0 token simulation for .NET 10 and later. The engine runs
`Hasseware.Bpmn.Model` documents without Blazor, JavaScript, JointJS, Fluent UI or an external
workflow engine, never modifies the document, and never executes scripts or calls services unless
the host plugs in its own handler.

```sh
dotnet add package Hasseware.Bpmn.Simulation
```

```csharp
using Hasseware.Bpmn.Simulation;

await using var session = SimulationSession.Create(document);   // BpmnDocument from Bpmn.Model
await session.StartAsync(variables: new Dictionary<string, JsonElement>
{
    ["amount"] = SimulationValue.From(250),
});
await session.RunAsync();                                        // runs until it waits or finishes

var review = session.Snapshot.Activities.Values.Single(a => a.NodeId == "review");
await session.CompleteActivityAsync(review.Id);                  // a User Task outcome
await session.RunAsync();

Console.WriteLine(session.Snapshot.Status);                      // Completed
```

- **Interactive:** `StepAsync`, `RunAsync`, `Pause`, `ResumeAsync`, and commands for decisions,
  activity completion or failure, messages, signals, virtual time and variables.
- **Automatic:** host services decide gateways, complete activities and resolve timers; enable
  `AdvanceTimeAutomatically` to let timers fire without input.
- **Scenario-driven:** `SimulationScenarioRunner` executes versioned JSON scenarios headlessly.
- **Journal and replay:** every transition records its input, its host answers and its journal
  entries. `ReplayAsync`, `SeekAsync` and `RestoreAsync` rebuild state without any host service.

Read the [simulation guide](https://github.com/miguelhasse/BlazorBpmnEditor/blob/main/docs/bpmn-simulation.md)
for the supported BPMN semantics matrix, determinism guarantees, extensibility points and known
limitations.
