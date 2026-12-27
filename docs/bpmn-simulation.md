# BPMN simulation

`Hasseware.Bpmn.Simulation` (`src/Bpmn.Simulation`) is a deterministic, headless BPMN 2.0 token
simulator built on [`Hasseware.Bpmn.Model`](bpmn-model.md). It targets .NET 10, references only
Bpmn.Model and the base class library, and contains no UI, canvas, JavaScript, dependency-injection
or workflow-engine code. It does not execute processes for real: it moves tokens through the
semantic model and asks host-supplied services for anything outside the model.

## Package boundaries

```mermaid
flowchart LR
    Simulation["Bpmn.Simulation"] --> Model["Bpmn.Model"]
    Core["Bpmn (Blazor Core)"] --> Model
    Tests["Bpmn.Simulation.Tests, SimulationConsole"] --> Simulation
    Ui["Bpmn.Simulation.Blazor (editor Simulation mode)"] --> Simulation
    Ui --> Core
    Tests -->|"BPMN XML reading only"| Core
```

- Simulation never references Core. Hosts read BPMN XML or JSON with Core's `BpmnXmlReader` or
  `BpmnJsonReader` (or build a `BpmnDocument` directly) and pass the document in.
- Simulation never reads BPMNDI. `BpmnDocument.Diagrams` may be empty. Architecture tests check
  the compiled assembly's references and that it never touches DI types.
- The document is never mutated. All engine state lives in immutable `SimulationSnapshot`s.
- Core's `BpmnExecutionState` remains a UI overlay contract. The optional
  `Bpmn.Simulation.Blazor` package projects snapshots onto it and adds an editor Simulation mode;
  see [Simulation in the editor](bpmn-simulation-ui.md).

## Public API

| Type | Purpose |
| --- | --- |
| `SimulationCompiler` / `SimulationCompilation` | Compiles a process into an execution graph and reports structural errors, unsupported constructs and informational findings as `SimulationDiagnostic`s. |
| `SimulationSession` | One simulated instance: `StartAsync`, `StepAsync`, `RunAsync`, `Pause`, `ResumeAsync`, `ResetAsync`, `ReplayAsync`, `SeekAsync`, `GetSnapshotAtAsync`, `RestoreAsync`, the commands below, and `DisposeAsync`. |
| Commands | `DecideAsync`, `CompleteActivityAsync`, `FailActivityAsync`, `PublishMessageAsync`, `BroadcastSignalAsync`, `AdvanceTimeAsync`, `SetVariablesAsync`, `CancelAsync`. Each returns a `SimulationCommandResult`; invalid commands are rejected with diagnostics instead of throwing, and record nothing. |
| `SimulationSnapshot` | Immutable state: status, virtual clock, tokens, scopes, activity instances, subscriptions, agenda, flow and node counters, incidents and variables. |
| `SimulationOptions` / `SimulationLimits` | Process selection, start time, automatic time advance, rejection of unsupported constructs, checkpoint interval, limits and host services. |
| `Journal.*` | `SimulationTransition`, `SimulationInput`, `SimulationHostResponse`, `SimulationJournalEntry` and `SimulationJournalSerializer`. |
| `Hosting.*` | Host abstractions and deterministic built-in implementations. |
| `Scenarios.*` | `SimulationScenario`, its serializer and `SimulationScenarioRunner`. |

### Lifecycle

`NotStarted` → `Running` (work is ready) ⇄ `Waiting` (needs input) → `Completed`, `Terminated`,
`Cancelled` or `Faulted`. `Stalled` means tokens remain but nothing can ever move them, for
example a parallel join that will never receive its other branch. A fault records the diagnostic in
`Incidents`, keeps the tokens for inspection and ends the instance; `ResetAsync` starts over.

## Execution model

- **Transitions.** Every command and every step is one transition with a monotonic `Number`. A
  step performs exactly one unit of work from a FIFO agenda: a token *arriving* at a node or a
  token *leaving* it. When the agenda is empty, a step fires the earliest ready inclusive join, or
  the next timer when `AdvanceTimeAutomatically` is set.
- **Tokens, scopes and activities.** Tokens belong to a scope: the process, an embedded
  Sub-Process, a called process or one loop iteration. Activity instances hold the token while the
  activity runs; Sub-Processes and Call Activities own a child scope.
- **Identifiers.** Token, scope, activity and subscription ids come from one counter in the
  snapshot, so they are deterministic and ordered by creation.
- **Variables.** JSON values (`System.Text.Json.JsonElement`) in ordinal-sorted immutable
  dictionaries. A write updates the nearest scope that already declares the name, otherwise the
  process (or called process) scope. Loop iterations declare `loopCounter`, the input data item and
  the output data item locally.
- **Faults.** A failing transition is discarded and replaced by a fault transition applied to the
  previous state, so a snapshot is never half-updated.

## Supported semantics

| Construct | Status | Behaviour |
| --- | --- | --- |
| None start event | Supported | Default start; a process must have exactly one unless a start event id is given. |
| Message, timer, signal start events | Supported | Chosen explicitly with `StartAsync(startEventId)`. |
| None end event | Supported | Consumes the token; the scope completes when its last token is gone. |
| Terminate end event | Supported | Cancels everything in its scope. In the process it ends the instance as `Terminated`; in a Sub-Process it completes only that Sub-Process. |
| Error end event | Supported | Propagates through enclosing scopes to the first matching error boundary event; uncaught errors fault the instance (`SIM201`). |
| Escalation end and throw events | Supported | Caught by the first matching escalation boundary (interrupting or not); uncaught escalations are journaled and execution continues. |
| Signal end and throw events | Supported | Broadcast inside the instance. |
| Message end and throw events | Supported | Journaled as `MessageThrown`; message flows are not routed. |
| Link events | Supported | Jump to the matching catch link in the same scope. |
| Tasks, Service, Script, Business Rule, Send, Manual tasks | Supported | Outcome from the activity handler; the default completes immediately. Scripts are never executed (`ScriptSkipped`). |
| User Task, Manual Task, Receive Task | Supported | Wait by default. User and Manual tasks complete with `CompleteActivityAsync`; Receive Tasks also complete on their message. |
| Activity failure | Supported | `FailActivityAsync` or a handler `Fail` outcome throws a BPMN error with the given code. |
| Simulated duration | Supported | A handler `CompleteAfter` outcome completes the activity on the virtual clock. |
| Sequence and conditional flows | Supported | Conditional flows out of activities and events are taken when true; unconditional ones always; the default flow when nothing else is. |
| Exclusive gateway | Supported | First true condition in document order, else the default flow. An unknown condition defers to a host decision. No match and no default faults (`SIM200`). |
| Parallel gateway | Supported | Splits on every outgoing flow; joins wait for one token per incoming flow in the same scope instance. |
| Inclusive gateway | Supported | Splits on every true condition (else default). Joins fire once no token in the same scope instance can still reach them, which handles loops and repeated arrivals. |
| Event-based gateway | Supported | Subscribes to every target (message, signal and timer catch events, Receive Tasks); the first event wins and closes the others. |
| Intermediate catch events | Supported | Message, signal, timer and link. |
| Boundary events | Supported | Message, signal, timer, error and escalation; interrupting and non-interrupting. Non-interrupting message and signal boundaries stay open; timers fire once. |
| Embedded Sub-Process | Supported | Nested scopes, any depth up to `MaxScopeDepth`. |
| Call Activity | Supported | Resolved by `ISimulationProcessResolver`; runs in its own scope with a copy of the caller's visible variables, which are copied back on completion. |
| Multi-instance (parallel, sequential) | Supported | `loopCardinality` or `loopDataInputRef` collection, input and output data items, `loopDataOutputRef` collection, and `completionCondition` with `nrOfInstances`, `nrOfCompletedInstances` and `nrOfActiveInstances`. |
| Standard loop | Supported | `testBefore`, `loopCondition` (with `loopCounter`) and `loopMaximum`. |
| Complex gateway | Unsupported | `SIM100`. |
| Event Sub-Process | Unsupported | `SIM100`; its enclosing scope cannot start. |
| Transaction, Ad-Hoc Sub-Process | Unsupported | `SIM100`. |
| Compensation (events, handlers, boundaries) | Unsupported | `SIM107`. |
| Conditional, cancel, multiple and parallel-multiple events | Unsupported | `SIM101`. |
| Timer cycles | Unsupported | `SIM102`. |
| Instantiating event-based gateway | Unsupported | `SIM100`. |
| Complex multi-instance behaviour, loops without expressions | Unsupported | `SIM108`. |
| Data associations, data stores | Ignored | Informational `SIM103`; variables flow through scopes instead. |
| Message flows between pools | Not routed | Informational `SIM105`; deliver messages with `PublishMessageAsync`. |

Unsupported constructs are never approximated. The compiler reports them as warnings, and a token
that reaches one faults the instance with that diagnostic. Set
`RejectUnsupportedConstructs` to refuse to start any process that contains them.

### Diagnostic codes

| Range | Meaning |
| --- | --- |
| `SIM001`–`SIM008` | Structural errors: process not found or ambiguous, missing or ambiguous start events, invalid references, flows crossing containers, missing boundary hosts or link targets. |
| `SIM100`–`SIM108` | Unsupported or ignored constructs. |
| `SIM200`–`SIM204` | Runtime faults: no outgoing flow, uncaught error, invalid decision, unresolved expression, host failure. |
| `SIM300`–`SIM303` | Limits: transitions, live tokens, scope depth, loop iterations. |
| `SIM400`–`SIM402` | Rejected commands: invalid state, unmatched message, unknown target. |

## Determinism and replay guarantees

1. **Logical scheduling.** Work runs one transition at a time from a FIFO agenda; ties are broken
   by creation order. No threads, timers or wall-clock time are involved, and all collections are
   ordinal-sorted.
2. **Serialized commands.** A session serializes every command, step, seek and reset with an async
   lock. Concurrent callers observe a total order; rejected commands change nothing.
3. **Virtual time.** The clock starts at `SimulationOptions.StartTime` and moves only through
   `AdvanceTimeAsync` (or automatic advance). An advance fires due timers in `(due time, id)` order,
   setting the clock to each due time, then moves the clock to the target.
4. **Recorded host answers.** Each transition stores every answer obtained from a host service
   (activity outcomes, decisions, expression results, timer due times, and host failures). Replay
   uses only these recordings, so replaying needs no handler, provider or evaluator.
5. **Verified replay.** `ReplayAsync` re-runs the timeline from the initial state and reports
   whether every journal entry and the final snapshot match. `RestoreAsync` rebuilds a session from
   a serialized timeline and throws `SimulationReplayException` on the first transition that does
   not reproduce. Replay requires the same document and the same `StartTime` and limits.
6. **Seek without reversal.** `SeekAsync` and `GetSnapshotAtAsync` reconstruct a recorded state from
   the nearest checkpoint (every `CheckpointInterval` transitions) by replaying forward. After a
   seek, `StepAsync`/`RunAsync` re-apply recorded transitions; a new command discards the recorded
   future.
7. **Cancellation.** A cancelled `CancellationToken` aborts the transition in progress without
   recording it.

## Extensibility

| Abstraction | Built-in implementations | Default |
| --- | --- | --- |
| `ISimulationActivityHandler` | `DefaultSimulationActivityHandler`, `MockSimulationActivityHandler` | User, Manual and Receive tasks wait; everything else completes. |
| `ISimulationDecisionProvider` | `ScriptedSimulationDecisionProvider` | No scripted choices: conditions decide, otherwise the token waits for `DecideAsync`. |
| `ISimulationExpressionEvaluator` | `BasicSimulationExpressionEvaluator`, `NullSimulationExpressionEvaluator` | Literals, variable paths, comparisons and boolean logic; anything else is reported unknown. |
| `ISimulationProcessResolver` | `DocumentSimulationProcessResolver` | Processes of the calling document. |
| `ISimulationTimerResolver` | `Iso8601SimulationTimerResolver` | ISO 8601 `timeDuration` and `timeDate`; cycles unsupported. |
| `IResettableSimulationService` | Mock handler, scripted provider | `ResetAsync` rewinds scripted services. |

None of the defaults run scripts, call services, read files or use the network. External events are
injected with `PublishMessageAsync` and `BroadcastSignalAsync`, and virtual time with
`AdvanceTimeAsync`.

```csharp
// Mock service-task responses and a scripted gateway decision.
var options = new SimulationOptions
{
    ActivityHandler = new MockSimulationActivityHandler()
        .Enqueue("chargeCard", SimulationActivityOutcome.CompleteAfter(
            TimeSpan.FromMinutes(5),
            new Dictionary<string, JsonElement> { ["receipt"] = SimulationValue.From("R-1") }))
        .Enqueue("chargeCard", SimulationActivityOutcome.Fail("CARD_DECLINED")),
    DecisionProvider = new ScriptedSimulationDecisionProvider().Enqueue("approved?", "toShip"),
    AdvanceTimeAutomatically = true,
};

// A host evaluator that plugs in a real expression language.
public sealed class FeelEvaluator : ISimulationExpressionEvaluator
{
    public SimulationExpressionResult Evaluate(SimulationExpressionContext context) =>
        TryEvaluateFeel(context.Expression, context.Variables, out var value)
            ? SimulationExpressionResult.Known(value)
            : SimulationExpressionResult.Unknown("Not FEEL.");
}

// Called processes from other documents.
var resolver = new DocumentSimulationProcessResolver(libraryDocument);
```

## Scenarios

A scenario is versioned JSON (`"version": 1`) containing initial variables, gateway decisions,
activity outcomes (User Task results and mock service responses), and external events: messages,
signals, virtual-time advances, variable changes, activity completions and cancellation. The runner
starts the instance, runs it until it waits, applies the next event, and repeats.

```json
{
  "version": 1,
  "name": "Valid order is shipped",
  "startTime": "2025-01-01T09:00:00+00:00",
  "variables": { "orderId": "ORD-1001" },
  "decisions": [ { "elementId": "Gateway_IsValid", "flowIds": [ "Flow_3" ] } ],
  "activityOutcomes": [
    { "elementId": "Task_ShipOrder", "kind": "Delay", "delay": "02:00:00" }
  ],
  "events": [ { "kind": "AdvanceTime", "duration": "02:00:00" } ],
  "expectedStatus": "Completed"
}
```

```csharp
var scenario = SimulationScenarioSerializer.Deserialize(json);
var result = await SimulationScenarioRunner.RunAsync(document, scenario);
Assert.True(result.Succeeded);
```

`result.Transitions` is the replayable timeline. The
[console sample](../samples/SimulationConsole/README.md) runs a scenario, prints the journal and
verifies replay:

```pwsh
dotnet run --project samples\SimulationConsole
```

## Verification

`tests/Bpmn.Simulation.Tests` (xUnit v3) covers sequential flow, every gateway kind, parallel
tokens, inclusive joins in loops, nested Sub-Processes, Call Activities, multi-instance and standard
loops, event subscriptions, event-based gateways, boundary interruption, error and escalation
propagation, cancellation, deterministic scheduling, replay and restore equivalence, seeking,
snapshot immutability, limits, host failures, disposal, cancellation tokens, concurrent commands,
scenarios, unsupported constructs, and the package boundary (references, no BPMNDI access, no
document mutation, side-effect-free defaults).

```pwsh
dotnet run --project tests\Bpmn.Simulation.Tests -c Release
```

## Known limitations and remaining work

- Unsupported constructs listed above: compensation, transactions and cancel events, Event
  Sub-Processes, complex gateways, conditional and multiple events, timer cycles, Ad-Hoc
  Sub-Processes, instantiating event-based gateways and complex multi-instance behaviour.
- Data associations and data stores are ignored; message flows between pools are not routed, and
  each session simulates one process instance.
- The built-in evaluator has no arithmetic or functions; plug in a FEEL or JUEL evaluator for richer
  conditions. Unknown results pause for a decision instead of guessing.
- Inclusive join reachability is computed within one scope instance. Tokens inside nested scopes
  hold the join through their enclosing activity token.
- An advance fires only timers that are already open; timers opened by the work it triggers fire on
  the next advance, or automatically when `AdvanceTimeAutomatically` is set.
- Replay needs the original document and options; the journal does not embed them.
- No projection onto the editor's `BpmnExecutionState` overlay, and no editor or canvas integration.
