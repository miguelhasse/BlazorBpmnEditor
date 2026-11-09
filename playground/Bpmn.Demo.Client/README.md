# Bpmn.Demo.Client

Plain HTML WebAssembly playground client. References only standard editor chrome; no Fluent UI
packages enter its dependency graph. Its static web assets flow to `Bpmn.Demo` transitively.
Matching Fluent pages live in [Bpmn.Fluent.Demo.Client](../Bpmn.Fluent.Demo.Client/README.md).

Run it through the host:

```shell
dotnet run --project playground/Bpmn.Demo --urls http://localhost:5400
```

## The pages are review surfaces, not a showcase

Each one exists to make a specific claim checkable by looking at it. They are as much a part of how
this library is verified as the test projects are.

| Page | What you can check on it |
|---|---|
| `/` | Home page and entry point to the playground |
| `/editor` | XML/JSON file preview, semantic model → interop → JointJS paper → command edits; sample chooser, zoom/pan/fit, properties, templates and export text |
| `/dmn` | Standard DMN 1.6 editing with sample chooser, file open, save/export, read-only and contrast settings |
| `/dmn/integration` | BPMN Business Rule Task linking to the shared DMN decision catalog |
| `/feel-authoring` | Standard managed FEEL property editor, toolbar manager and standalone workspace |
| `/gallery` | The §4 notation matrix across five sheets — spec-valid event trigger/context cells, every gateway, every activity marker combination, connectors, swimlanes. Unsupported event cells are blank; non-interrupting starts belong to Event Sub-Processes, Boundary Events sit on real hosts, and white-box Pools own distinct Processes |
| `/icons` | Every glyph in the shared manifest, rendered through the **C#** registry. The review surface for a font bump or a regenerated manifest, and proof both languages read the same file |
| `/interchange` | Import → export → import in both modes, with per-measure comparison, export diagnostics and the XML each mode produced |

Try them in dark mode too: canvas notation must invert through `var(--bpmn-stroke)` rather than
baking a colour.

## Conventions

**Every component is `.razor` + `.razor.cs`.** No inline `@code` blocks, in the playground as much
as in the library.

Both hosts expose identical routes; `?plain=` never changes the kit.
Non-UI hosting, gallery factories, configuration and localization live in `Bpmn.Demo.Shared`.
The sample list is declared per page rather than discovered, so adding a fixture to
`playground/Bpmn.Demo/wwwroot/samples/` means adding its name to the pages that should offer it.

## Editor workflow

- **Open file** uses Blazor `InputFile`, `BpmnFileFormats.Accept` and a 64 MiB stream limit.
  XML or JSON content goes through `BpmnEditor.PreviewImport`: opening a picker does not
  immediately replace the current document. Canvas drops use the same offer/accept workflow.
- **Export XML** uses `BpmnWriteOptions.Fidelity`; documents opened as JSON have no XML source
  and fall back to canonical XML. **Export JSON** uses `BpmnJsonWriter.Write`. Both show generated
  text in the page's expandable export section; these buttons are not file-download endpoints.
- **Properties** toggles the panel. Its property and template callbacks feed the editor's command
  path, so edits participate in undo/redo instead of mutating a second document.
- The demo opts into the optional FEEL code-editor package with
  `AddBpmnEditor().AddBpmnFeelSharpEditor()` in `Program.cs`. FEEL-capable property entries use that
  editor; this is demo configuration, not a dependency required by the core RCL.
  Highlighting/completion are managed, with a small native-textarea DOM bridge and no JavaScript
  editor plugins. Expanded editing uses standard editor overlays.
  Evaluation remains separately authorized: property editors do not receive an evaluator;
  `/feel-authoring` enables Run only after explicit sample-interpreter authorization.
  Both authoring hosts defer initial/reset syntax diagnostics until after DOM attachment
  and a 200 ms idle interval. This keeps first parser initialization off the initial
  field render; commits still flush diagnostics. Compare cold and cached startup
  separately, and use a trimmed Release publish rather than development asset sizes
  when investigating WebAssembly download costs.
- `AddDemoBpmnConfiguration()` registers Zeebe and Camunda 7 extension schemas, disables always-offered schemas,
  sets the Camunda engine context to `8.6.0`, and loads shared embedded `.templates.*.json` resources.
  Template choices, defaults, conditional fields, apply/unlink actions and template stencil items
  can therefore be exercised against real configuration.

The `/interchange` page remains the **XML** comparison surface: it compares fidelity and canonical
exports and offers explicit lossy-canonical consent. JSON file opening and text export live on
`/editor`. See [JSON interchange](../../docs/json-interchange.md) and
[Editing](../../docs/editing.md) for the underlying contracts.

On `/dmn`, samples and opened files use a page-lifetime in-memory host. Save checks an opaque
revision; opening another sample or file asks before discarding unsaved changes. On
`/dmn/integration`, the linked BPMN and DMN samples use the same kind of host. Save checks an
opaque revision; Reload and file import ask before replacing the draft. Export offers the
loss-aware XML bytes as a `.dmn` download. BPMN and DMN changes do not persist across a browser
page reload. See [DMN integration](../../docs/dmn.md) for host and validation contracts.
