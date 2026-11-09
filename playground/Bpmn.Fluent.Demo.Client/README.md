# Bpmn.Fluent.Demo.Client

The Fluent UI WebAssembly client for the playground. This is the project that references the component
library, so its static web assets flow to the host transitively.

Run it through the host:

```shell
dotnet run --project playground\Bpmn.Fluent.Demo --urls http://localhost:63639
```

## The pages are review surfaces, not a showcase

Each one exists to make a specific claim checkable by looking at it. They are as much a part of how
this library is verified as the test projects are.

| Page | What you can check on it |
|---|---|
| `/` | Home page and entry point to the playground |
| `/editor` | XML/JSON file preview, semantic model → interop → JointJS paper → command edits; sample chooser, zoom/pan/fit, properties, templates and export text |
| `/dmn` | Fluent DMN 1.6 editing with sample chooser, file open, save/export, read-only and contrast settings |
| `/dmn/integration` | Fluent BPMN Business Rule Task linking to the DMN decision catalog |
| `/feel-authoring` | Fluent managed FEEL property editor, toolbar manager and standalone workspace |
| `/gallery` | The §4 notation matrix across five sheets — spec-valid event trigger/context cells, every gateway, every activity marker combination, connectors, swimlanes. Unsupported event cells are blank; non-interrupting starts belong to Event Sub-Processes, Boundary Events sit on real hosts, and white-box Pools own distinct Processes |
| `/icons` | Every glyph in the shared manifest, rendered through the **C#** registry. The review surface for a font bump or a regenerated manifest, and proof both languages read the same file |
| `/interchange` | Import → export → import in both modes, with per-measure comparison, export diagnostics and the XML each mode produced |

Try them in dark mode too: canvas notation must invert through `var(--bpmn-stroke)` rather than
baking a colour.

## Conventions

**Every component is `.razor` + `.razor.cs`.** No inline `@code` blocks, in the playground as much
as in the library.

The sample list is declared per page rather than discovered, so adding a fixture to
`playground\Bpmn.Demo\wwwroot\samples\` means adding its name to the pages that should offer it.
Samples, shared CSS and favicon are linked by the Fluent host; templates are linked as public content
from `..\Bpmn.Demo.Client\wwwroot\templates\` and embedded once in `Bpmn.Demo.Shared`. DMN hosting/catalog helpers
and resource markers come from `Bpmn.Demo.Shared`, not the original runnable demo projects.
Gallery document factories also come from `Bpmn.Demo.Shared.DemoGallery`; this client owns only the selection UI.
All pages are Fluent-only; kit-selection query parameters are retired.

## Editor workflow

- **Open file** uses `FluentInputFile`, `BpmnFileFormats.Accept` and a 64 MiB stream limit.
  XML or JSON content goes through `FluentBpmnEditor.PreviewImport`: opening a picker does not
  immediately replace the current document. Canvas drops use the same offer/accept workflow.
- **Export XML** uses `BpmnWriteOptions.Fidelity`; documents opened as JSON have no XML source
  and fall back to canonical XML. **Export JSON** uses `BpmnJsonWriter.Write`. Both show generated
  text in the page's expandable export section; these buttons are not file-download endpoints.
- **Properties** toggles the panel. Its property and template callbacks feed the editor's command
  path, so edits participate in undo/redo instead of mutating a second document.
- The demo opts into the optional FEEL code-editor package with
  `AddFluentBpmnEditor().AddFluentBpmnFeelSharpEditor()` in `Program.cs`. FEEL-capable property entries use that
  editor; this is demo configuration, not a dependency required by the core RCL.
  Highlighting/completion are managed, with a small native-textarea DOM bridge and no JavaScript
  editor plugins. The Fluent extension supplies FluentTextArea and Fluent chrome.
  Expanded editing requires `FluentDialogProvider`, rendered in each editor page's
  interactive WebAssembly scope rather than the host's static layout.
  Evaluation remains separately authorized: property editors do not receive an evaluator;
  `/feel-authoring` enables Run only after explicit sample-interpreter authorization.
  Both authoring hosts defer initial/reset syntax diagnostics until after DOM attachment
  and a 200 ms idle interval. This keeps first parser initialization off the initial
  field render; commits still flush diagnostics. Compare cold and cached startup
  separately, and use a trimmed Release publish rather than development asset sizes
  when investigating WebAssembly download costs.
- `Program.cs` calls `AddDemoBpmnConfiguration()` to register Zeebe and Camunda 7 extension schemas,
  disable always-offered schemas, set the Camunda engine context to `8.6.0`, and load shared embedded templates.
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
