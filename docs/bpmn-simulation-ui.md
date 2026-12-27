# Simulation in the editor

`Hasseware.AspNetCore.Components.Bpmn.Simulation` (project `src/Bpmn.Simulation.Blazor`) puts the
headless [`Bpmn.Simulation`](bpmn-simulation.md) engine inside the editor. Hosts get a **Simulation
mode**: you can play a diagram, step through it, step back, replay it and inspect it. Neither
the document nor its geometry changes.

The engine does all the simulating. Blazor projects its state into view models and an overlay.
The TypeScript canvas only draws that overlay, so no BPMN semantics run in JavaScript.

```mermaid
flowchart LR
    Panel["Kit panel (markup only)"] --> Base["BpmnSimulationPanelBase"]
    Base --> Controller["BpmnSimulationController (one per editor)"]
    Controller --> Engine["SimulationSession (Bpmn.Simulation)"]
    Controller --> Session["BpmnEditorSession"]
    Session -->|"SetModeAsync / SetExecutionStateAsync"| Canvas["BpmnCanvas (sole JS owner)"]
    Canvas -->|"setExecutionState (one call per step)"| Overlay["TypeScript ExecutionOverlay"]
```

## Quick start

Both kits ship a simulation panel. Put it in the editor's existing `PanelContent` slot. While
the editor is modeling, the panel shows whatever you pass as `ModelingContent`. In Simulation
mode it replaces that content with the controls, the timeline and the inspector.

```razor
@* Standard HTML kit *@
<BpmnEditor Document="@_document">
    <ToolbarContent><BpmnToolbar /></ToolbarContent>
    <PanelContent>
        <BpmnSimulationPanel>
            <ModelingContent><BpmnPropertyPanel /></ModelingContent>
        </BpmnSimulationPanel>
    </PanelContent>
</BpmnEditor>
```

```razor
@* Fluent UI kit *@
<FluentBpmnEditor Document="@_document">
    <ToolbarContent><FluentBpmnToolbar /></ToolbarContent>
    <PanelContent>
        <FluentBpmnSimulationPanel>
            <ModelingContent><FluentBpmnPropertyPanel /></ModelingContent>
        </FluentBpmnSimulationPanel>
    </PanelContent>
</FluentBpmnEditor>
```

Registration is optional. `AddBpmnEditor()` and `AddFluentBpmnEditor()` already add localization,
and the panel falls back to the default `BpmnSimulationOptions`. To change the defaults, register
them:

```csharp
builder.Services.AddBpmnEditor();          // or AddFluentBpmnEditor()
builder.Services.AddBpmnSimulation(new BpmnSimulationOptions
{
    StepInterval = TimeSpan.FromMilliseconds(500),
    CreateSessionOptions = document => new SimulationOptions { /* handlers, limits, clock */ },
});
```

Both demo hosts have an interactive example at `/simulation`. It defaults to
`samples/simulation-walkthrough.bpmn`, which has a User Task and an exclusive gateway without
conditions.

## Simulation mode

`BpmnEditorSession.Mode` is `Modeling` or `Simulation`, and `BpmnEditorState.Mode` cascades the
same value. Simulation reuses the read-only path rather than adding a second set of guards:

- Every mutation (edits, clipboard, label editing, stencil tools) is refused, exactly as in
  read-only mode. The kits hide the stencil.
- Undo and redo are disabled. Entering or leaving the mode never creates a history entry, never
  raises `OnDocumentChanged` and never changes `EditedDocument`.
- The canvas is rebuilt from a read-only configuration. The rebuild hands back the reader's zoom,
  pan and selection.
- You can still select elements to inspect them. `BpmnSimulationController.InspectAsync`
  selects an element on the canvas.
- Leaving Simulation restores the host's own `IsReadOnly`. A host that was read-only stays
  read-only.

The editor root carries `data-bpmn-mode="simulation"` so a host's own CSS can react to the mode.

## Controls

| Control | What it does |
| --- | --- |
| **Simulate / Back to modeling** | Enters or leaves Simulation mode. Entering compiles the current document into a fresh engine session; leaving disposes it and clears the overlay. |
| **Start** | Starts the instance at its start event. |
| **Play / Pause** | Takes steps on a timer until the instance waits, finishes or is paused. Waiting for a decision, a task or an event stops playback. |
| **Step / Step back** | Takes one transition, or moves back one recorded transition. Stepping back seeks in the journal; nothing is reversed. |
| **Restart** | Resets and starts again. |
| **Replay** | Verifies that the recording reproduces deterministically (`SimulationSession.ReplayAsync`), then rewinds and plays it back to where it was. The verdict is shown. |
| **Stop** | Stops playback and resets the instance to its initial, unstarted state. |
| **Speed** | Playback speed: 0.25× to 4× by default (`BpmnSimulationOptions.Speeds`). This affects timing only; the engine takes the same transitions at every speed. |
| **Timeline** | Every recorded transition. Selecting one seeks to it. Positions ahead of the current one stay available until a new command overwrites them. |

## Canvas overlays

Each position is projected by `BpmnSimulationProjection.ToExecutionState`. This pure function of
the engine snapshot, the journal and the latest transition produces the overlay, so the same
position always draws the same picture. The whole overlay goes to the canvas in **one** interop
call per step, through the existing `BpmnEditorSession.SetExecutionStateAsync` →
`BpmnCanvas.setExecutionState` path.

| State | Drawn as |
| --- | --- |
| Ready (token arrived, not yet running) | `bpmn-exec--ready`: active hue, dotted |
| Active | `bpmn-exec--active` |
| Waiting (user task, catch event, join, decision) | `bpmn-exec--waiting` |
| Completed | `bpmn-exec--completed` |
| Failed (error incident) | `bpmn-exec--failed`, plus an incident badge |
| Cancelled | `bpmn-exec--canceled` |
| Traversed sequence flow | `bpmn-exec-flow--traversed` |
| The step just taken | `bpmn-exec-flow--recent`: heavier, and a moving token when motion is allowed |
| The branch a gateway decision took | `bpmn-exec-flow--decision`: its own dash pattern |

Token counts appear as badges, so several concurrent tokens on one element read as a number.
Every state has its own stroke width and dash pattern, so it stays distinguishable without
colour. Under `forced-colors: active` the overlay uses system colours.

The overlay is visual-only. It uses JointJS highlighters and an SVG group that is not part of the
graph model, so it never changes the semantic document, BPMNDI geometry, XML/JSON interchange, undo
history or the JointJS cell model. Re-rendering the canvas (for example after the read-only
rebuild) re-applies the overlay without replaying motion.

## Inspector

| Section | Shows | Interaction |
| --- | --- | --- |
| Gateway decisions | Gateways waiting for a choice and their outgoing branches; for an Inclusive Gateway, branches whose conditions hold are marked as always taken | Pick a branch (exclusive), or tick branches and apply (inclusive) |
| Waiting tasks | User, manual and receive tasks waiting to be completed | **Complete** |
| Waiting events | Message, signal and timer subscriptions, with the due time for timers | **Trigger**: publishes the message, broadcasts the signal or advances time to the timer |
| Virtual time | The engine clock | **Advance time** by `BpmnSimulationOptions.TimeAdvanceStep` (1 hour by default) |
| Active tokens, current activities | Live tokens and activity instances, with their states | Select one to show its element on the canvas |
| Execution scopes | The process, subprocess and multi-instance scopes and how they nest | Select one to show its container |
| Variables | Process variables as JSON | — |
| Journal | Every entry up to the current position | — |
| Errors and diagnostics | Compilation findings (including unsupported constructs), incidents, and why the last command was refused | Select one that names an element to show it |

The kits do not decide anything. Every enabled state, label and command comes from
`BpmnSimulationPanelBase`, which calls `BpmnSimulationController`, which in turn calls the
engine's own commands (`StartAsync`, `StepAsync`, `DecideAsync`, `CompleteActivityAsync`,
`PublishMessageAsync`, `BroadcastSignalAsync`, `AdvanceTimeAsync`, `SeekAsync`, `ResetAsync`,
`ReplayAsync`).

## Accessibility

- The controls are a `role="toolbar"` of real buttons, so they are reachable and operable by
  keyboard. The Play button exposes `aria-pressed`.
- A visually hidden `role="status" aria-live="polite"` region announces the status and position
  after every change ("Waiting. Step 4 of 9.").
- The timeline is a `role="listbox"` with `aria-activedescendant`. Arrow keys step one transition,
  Page Up/Page Down step ten, and Home/End jump to the start and the end. A range input offers the
  same seek for pointer and touch users.
- Focus rings are visible and use the selection colour, or `Highlight` under forced colours. The
  current timeline row is bold and marked, not only coloured.
- Moving tokens are not drawn when `prefers-reduced-motion: reduce` is set or the editor's
  `ExecutionAnimation` is off. The static "recent step" emphasis always remains, so the simulation
  is fully usable without animation.
- Targets are at least 2.75rem. The inspector reflows to one column on narrow screens.

## Customization

- **Separate placement.** Create one `BpmnSimulationController` and pass it to several panels
  through `Controller`, for example controls in a toolbar slot and the inspector in a side panel.
  A supplied controller is never disposed by a panel.
- **Your own markup.** Derive from `BpmnSimulationPanelBase` in your own kit, as the Standard and
  Fluent panels do, and render `View` (a `BpmnSimulationViewState`). Every command, enabled state
  and localized string is a protected member.
- **Headless control.** Use `BpmnSimulationController` directly. `State` is an immutable
  `BpmnSimulationViewState` that is replaced on every change, and `StateChanged` reports each
  replacement. `Session` exposes the engine session for scenario export, snapshots or replay.
- **Engine services.** `BpmnSimulationOptions.CreateSessionOptions` supplies activity handlers,
  decision providers, expression evaluators, process resolvers, limits and the start clock. The
  defaults never run scripts or call services.
- **Strings.** The UI strings are in `BpmnSimulationStrings` (resx, XLIFF). Override them with a
  host `IStringLocalizer<BpmnSimulationStrings>`.

## Host integration, lifecycle and disposal

- **One engine session per editor.** A panel creates and owns a controller for the editor it is
  rendered in, so two editors on a page never share simulation state. There is no global mutable
  state, and the controller is not a DI singleton.
- **Serialized commands.** Commands go through one gate. Concurrent clicks are applied one after
  another, in order, never interleaved.
- **Stale updates are dropped.** Each engine session has a generation. Leaving the mode, disposing,
  or a new document arriving in the editor (an import, a bound document reloaded, a host swap)
  invalidates the generation and cancels in-flight work. A step computed for an earlier generation
  is never published or drawn.
- **Following the editor.** If something else switches the editor back to Modeling, the
  simulation ends. If the document changes while simulating, a fresh session is created for the
  new document.
- **Disposal.** Disposing the panel (or a controller you own) stops playback, disposes the engine
  session, clears the overlay and returns the editor to Modeling. It tolerates an editor, canvas or
  Blazor Server circuit that is already gone (`ObjectDisposedException`,
  `JSDisconnectedException`). Canvas interop calls already ignore a disconnected circuit.
- **JS ownership is unchanged.** The integration holds no JS object references and declares no
  `[JSInvokable]` methods. `BpmnCanvas` and `BpmnCanvasEventBridge` stay the sole owners, which the
  architecture tests check.

## Public API summary

| Type | Role |
| --- | --- |
| `BpmnEditorMode`, `BpmnEditorSession.Mode`, `BpmnEditorSession.SetModeAsync`, `BpmnEditorState.Mode` | Core: Modeling and Simulation modes |
| `BpmnActivityStatus.Ready`, `BpmnFlowExecution.IsRecent` / `IsDecision`, `BpmnExecutionState.TokenAnimationMilliseconds` | Core: additive overlay contract members |
| `BpmnSimulationController` | Per-editor coordinator: enter/exit, every command, playback, speed, replay and disposal |
| `BpmnSimulationViewState` and the `BpmnSimulation*View` / `BpmnSimulationTimelineEntry` records | Immutable view state for UI |
| `BpmnSimulationPlayback` | Stopped, Playing or Paused |
| `BpmnSimulationProjection` | Pure engine-snapshot-to-overlay projection |
| `BpmnSimulationOptions`, `AddBpmnSimulation` | Defaults and DI registration |
| `BpmnSimulationPanelBase` | Logic-only panel base the kits render |
| `BpmnSimulationPanel` (Standard), `FluentBpmnSimulationPanel` (Fluent) | Kit panels: markup and styling only |

## Known limitations

- The UI strings are in English. Their XLIFF files are generated, but the translations are
  `state="new"`.
- Entering and leaving Simulation mode rebuilds the canvas, the same as toggling read-only. The view
  and selection are restored.
- Replay verification needs the same engine services. A host whose `CreateSessionOptions` returns
  non-deterministic handlers can see divergence, and the panel reports it.
- Engine limitations carry over (see [unsupported constructs](bpmn-simulation.md)). Unsupported
  constructs appear under *Errors and diagnostics* and are never approximated. A document with
  compilation errors cannot be started.
- Message triggering publishes by the event's message reference or name. Correlation keys are
  not offered by the inspector.
- User-task completion writes no variables from the panel. Hosts that need form data call
  `CompleteActivityAsync` with variables themselves.
- Only one process is simulated per editor: the engine's selected process, which is the first
  executable process.
