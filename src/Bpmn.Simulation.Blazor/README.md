# Hasseware.AspNetCore.Components.Bpmn.Simulation

Simulation mode for the Blazor BPMN editor. Runs the headless
[`Hasseware.Bpmn.Simulation`](../Bpmn.Simulation/README.md) engine on the document being edited and
draws its progress on the canvas through Core's execution overlay. Playback, step back, replay,
a timeline and an inspector are included. The document, its BPMNDI geometry and the undo history
are never modified.

The package holds the logic. The Standard (`BpmnSimulationPanel`) and Fluent
(`FluentBpmnSimulationPanel`) kits only render it.

```shell
dotnet add package Hasseware.AspNetCore.Components.Bpmn.Simulation
```

```csharp
builder.Services.AddBpmnSimulation();   // optional: registers default BpmnSimulationOptions
```

```razor
<BpmnEditor Document="@_document">
    <PanelContent>
        <BpmnSimulationPanel>
            <ModelingContent><BpmnPropertyPanel /></ModelingContent>
        </BpmnSimulationPanel>
    </PanelContent>
</BpmnEditor>
```

| Type | Role |
| --- | --- |
| `BpmnSimulationController` | One per editor: enters and leaves Simulation mode, serializes commands, plays back, and drops updates for a superseded document or session |
| `BpmnSimulationViewState` | Immutable view state, replaced on every change |
| `BpmnSimulationProjection` | Pure engine-snapshot-to-`BpmnExecutionState` projection |
| `BpmnSimulationPanelBase` | Logic-only panel base for UI kits |
| `BpmnSimulationOptions` | Step interval, speeds, time-advance step and engine session options |

No simulation semantics run in JavaScript, and the package owns no JS object references or
`[JSInvokable]` methods. See [Simulation in the editor](../../docs/bpmn-simulation-ui.md) for the
controls, overlays, accessibility, lifecycle and known limitations.
