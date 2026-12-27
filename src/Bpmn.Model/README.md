# Hasseware.Bpmn.Model

UI-independent BPMN 2.0 document contracts for .NET 10 and later. This package
has no NuGet dependencies and requires no Blazor host or service registration.

```sh
dotnet add package Hasseware.Bpmn.Model
```

Use `Hasseware.AspNetCore.Components.Bpmn.Model` for document and semantic
records. Read node and sequence-flow ownership through `ContainerId` and resolve
IDs with `BpmnDocument.Find` or `FindFlowNode`. BPMNDI records live in `.Model.Di`;
they describe layout, not control flow. Headless consumers can leave `Diagrams`
empty. Collections are exposed as read-only; treat supplied collections and
their contents as immutable after construction.

For the BPMN XML and versioned JSON readers/writers, validation, editing, or
Blazor canvas, use `Hasseware.AspNetCore.Components.Bpmn`. Model does not execute
workflows; `Hasseware.Bpmn.Simulation` simulates them headlessly.
