# DMN 1.6 foundation for Blazor

`Hasseware.AspNetCore.Components.Dmn` provides a managed DMN 1.6 model,
source-preserving XML interchange, validation contracts, and a shared
decision-requirements diagram view. It does not execute or deploy decisions.
The host owns document identity, access, persistence, and imports.

## Import and export

```csharp
using Hasseware.AspNetCore.Components.Dmn.Serialization;

var imported = DmnXmlReader.Read(xmlBytes.AsMemory());
var document = imported.Document;
// Inspect imported.Diagnostics and apply supported immutable edits.
var exported = DmnXmlWriter.Write(document);
if (!exported.Success)
{
    // Surface exported.Diagnostics; no output bytes were produced.
}
```

DMN 1.6 model and FEEL namespaces use the `20240513` version; DMNDI uses
`20230324`. Older versions are rejected rather than silently migrated. The
reader does not fetch document imports or external entities. An unchanged
source-backed document exports its original bytes. Supported edits preserve
untouched source XML, including unknown vendor content; unsafe edits are
refused with diagnostics. Geometry stays separate from semantic elements and
missing IDs or layout are not invented during import.

## Validation and hosting

`IDmnDocumentHost` and `IDmnImportResolver` are optional host contracts.
Document saves use opaque expected revisions; the host must perform the
conditional write atomically. Imports are resolved only by the host, never
from document URLs automatically.

`IDmnExpressionValidator` optionally checks FEEL expression and unary-test
syntax without evaluating it. Without a compatible validator, syntax remains
explicitly unchecked. `Dmn16SchemaSet` compiles caller-supplied, hash-pinned
formal schemas offline; the OMG schema files are not included because their
redistribution permission is unclear. Schema validity alone does not establish
semantic validity or deployability.

## Shared diagram view

`DmnDiagram` renders supplied semantic and DMNDI presentation data. The host
owns selection and edits; the view does not persist geometry. Include its
stylesheet:

```html
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnTheme.css">
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnCanvas.css">
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnShapes.css">
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnAccessibility.css">
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnLabelEditor.css">
```

The standalone Standard and Fluent editors use `DmnJointDiagram` to render
editable DRDs with JointJS Core. Editor sessions normalize existing fixed-size
nodes to the same defaults used by stencil creation, reporting each change.
Positions, resized annotations/services, and raw XML reader/writer round trips
are preserved; missing bounds are not invented. Other explicit geometry is retained;
stencil placement, selection sets, geometry/label editing, connections,
clipboard and history go through guarded managed session commands.
`DmnStencilPanelBase` supplies shared behavior and typed tool entries;
Standard and Fluent own their panel markup. The SVG `DmnDiagram`
remains the no-JavaScript fallback and accessible list for elements without
geometry. JointJS Core is bundled under MPL-2.0; the NuGet package includes its
license at `licenses/LICENSE`. Stencil and logic glyphs derived from
`dmn-font` are bundled as SVG paths, not as a webfont. Their SIL Open Font
License 1.1 notice is at `licenses/dmn-font-OFL.txt`.

All authored DMN TypeScript belongs to `Hasseware.AspNetCore.Components.Dmn.Scripts`.
See `Components\Diagram\README.md` for canvas interactions, keyboard alternatives,
composition, and fidelity-aware clipboard/reconnection limitations. Service
membership changes only through explicit managed edits, including creating or
moving decisions fully into service compartments. Service movement carries
explicit members; resizing and splitter movement never reclassify them.

## Editor composition

Core owns editor behavior; the Standard and Fluent kits own markup only, as in
the BPMN packages. `DmnEditorScope` cascades:

* `DmnEditorSession` — host-owned document, selection, armed tool, history,
  and drill-down navigation.
* `DmnEditorState` — immutable snapshot (document, selection, revision,
  read-only, disposed).
* `DmnEditorContext` — guarded editor operations (export, validation,
  history, selection, logic creation/replacement, keyboard deletion) and the
  latest operation error.
* `DmnCanvasSurface` — zoom level and `ZoomInAsync`, `ZoomOutAsync`,
  `ResetZoomAsync`, `FitToContentAsync`; `DmnEditorCanvas` attaches the
  `DmnJointDiagram` so toolbars need no JavaScript.

Both editors compose their landmarked shell directly inside `DmnEditorScope`.
Their slots remain `ToolbarContent`, `StencilContent`, `PanelContent`, `Footer`,
`Dialogs`, and `CanvasOverlays`, with `ShowStencil`, `ShowPanel`, and
`ShowValidation` controlling default regions. `DmnEditorChrome` supplies shared
scope-bound shell behavior without introducing a separate layout component.
Operation failures and import/export diagnostics always appear in the footer,
including during logic drill-down, with validation hidden, or alongside custom
`Footer` content. Custom `Footer` replaces only the validation summary.

Behavior bases for kit parts are `DmnToolbarBase`,
`DmnDiagramNavigatorBase` (switch/create/rename/guarded delete of
diagrams), `DmnStencilPanelBase` (BPMN listbox/option stencil contract with
`DmnIconRegistry` glyphs and roving keyboard focus), `DmnPropertyPanelBase`,
`DmnValidationPanelBase`, and `DmnLogicViewBase`. Custom parts can derive from
`DmnEditorComponentBase` to receive the cascades as typed properties.

`DmnPart` resolves `DmnEditorPart` values from
`Hasseware.AspNetCore.Components.Dmn.Configuration`: `Toolbar`, `Stencil`,
`PropertyPanel`, `ValidationPanel`, `ContextualActions`, and `ContextMenu`.
Resolution order is instance `ChildContent`, explicit host registration, the
enclosing scope's `KitDefaults`, global defaults, then the part's `Fallback`.
`Remove` suppresses registered defaults but not explicit instance content.
Registrations must derive from the corresponding part's behavior base.

```csharp
services.AddDmnEditor(options => options.Components
    .Use<MyToolbar>(DmnEditorPart.Toolbar)
    .Remove(DmnEditorPart.ValidationPanel));
// Or services.AddFluentDmnEditor(options => ...).
// services.Configure<DmnOptions>(options => ...) also works.
```

In custom compositions, render `<DmnPart Part="DmnEditorPart.Toolbar" />` inside
`DmnEditorScope`. Set `KitDefaults` to `DmnStandardDefaults.Kit` or
`FluentDmnDefaults.Kit` to choose composition-local defaults. Standard and Fluent
shells do this automatically, so both kits can coexist in one service provider,
even with the same host-owned session and regardless of registration order.
Keep the complete composition within one interactive render boundary.

Decision logic opens inside the canvas region: `DmnEditorSession.OpenLogic`,
`CloseLogic`, `DrilledElement`, and `DrilledDecision` hold the navigation
state, and `DmnEditorCanvas` renders `data-dmn-view="drd|logic"`. Deleting the
decision (including by undo/redo) or resetting the document closes the
drill-down.

An optional `IStringLocalizer<DmnStrings>` supplies localized diagram text.
Explicit `DmnDiagramLabels` override it; missing translations fall back to
the built-in resources.
