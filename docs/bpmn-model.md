# BPMN Model extraction

`Hasseware.Bpmn.Model` is the .NET 10 contract library. Core and both editor
kits retain their existing framework targets.

```mermaid
flowchart TD
    Standard[Standard kit] --> Core[Bpmn Core]
    Fluent[Fluent kit] --> Core
    Core --> Model[Bpmn.Model]
    Simulation[Future Bpmn.Simulation] -.-> Model
```

## Source audit and extraction boundary

| Area | Ownership |
| --- | --- |
| `BpmnDocument`, its ID index, definitions, root catalog, process containers, nodes, loops, events, and connectors | Model. Semantic ownership remains based on IDs, with no layout required. |
| Opaque vendor extension trees, qualified attributes, and documentation | Model. Schema registries, templates, and their interpretation remain in Core. |
| `BpmnDocument.Diagrams` and DI records | Model, in the existing `.Model.Di` namespace. DI is a separate layer of data inside the existing document aggregate. DI color accessors keep their existing behavior; outline math, routing and canvas rendering stay in Core. |
| `BpmnDocument.Source`, retained XML snapshot and its loss diagnostics | Model. Moving this closure prevents a reference back to Core while preserving the public `Source` signature. The property remains excluded from JSON. |
| XML reader, canonical and fidelity writers, versioned JSON readers/writers and generated serializer contexts | Core. Their input/output contracts and wire formats do not change. `BpmnImportResult` and schema-validation status also stay in Core. |
| Connection/document validation, invariant checks, document builder, commands, history and editor sessions | Core. Undo/redo still uses the same document snapshots. |
| Canvas payload projection, interop bridge, SVG/JointJS, execution visualization and DI service registration | Core. The standard and Fluent UI kits still depend on Core, not each other. |

## Migration and compatibility

Existing editor consumers keep their Core reference, namespaces and service
registration. Core references Model transitively and forwards all moved public
types; do not add a second copy of the contracts or redirect the old assembly
name to Model. A headless consumer that needs only the contracts can instead
reference Model directly.

The defining assembly changes for moved types. Reflection code that scans
`Core.GetExportedTypes()` or assumes `typeof(BpmnDocument).Assembly` owns Core
services must use the appropriate assembly or include `GetForwardedTypes()`.
New assembly-qualified names identify `Hasseware.Bpmn.Model`; legacy references
still resolve through Core when it and its dependencies are deployed together.
Raw DLL deployments must include the new dependency. The preserved source and
DI properties do not imply that a headless workflow must read or populate them.

## Verification

CI builds Model independently and packs it alongside Core. Core's tests cover
canonical and fidelity XML, versioned JSON, unknown vendor content, validation
and history. The Fluent test project checks the package boundary and resolves
each moved public type by its legacy assembly-qualified name. Both kit suites
and the browser suite exercise editor behavior on the split assemblies.

Six browser tests fail identically on the unmodified pre-extraction commit
(`8af2a65`), so they are pre-existing and unrelated to this split:

- `PlainStencilTests.DroppingIntoAPoolPutsTheElementInThatPoolsProcess`
- `DmnDemoTests.DrillsIntoDecisionLogicAndBack` (both kits)
- `DiagramNavigationTests.TheHostGetsAPathItCanRender`
- `DiagramNavigationTests.PickingADiagramSynthesizesTheRootToSelectedBreadcrumb`
- `DiagramNavigationTests.PickingADiagramReplacesTheDrillDownBreadcrumb`

Six snap-guide tests skip in Release builds by design.
