# Shared DMN diagram view

`DmnDiagram` in `Hasseware.AspNetCore.Components.Dmn` is a view-only Blazor SVG
component. Standard HTML and Fluent hosts can use the same component without a
dependency between either kit. Include its static stylesheet in the host:

```html
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnTheme.css">
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnCanvas.css">
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnShapes.css">
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnAccessibility.css">
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnLabelEditor.css">
```

The standalone `DmnEditor` and `FluentDmnEditor` render their managed
projections through `DmnJointDiagram`. JointJS Core draws positioned DRD
elements and relationships using supplied geometry; gestures commit only
through the current session guard and managed commands. A new diagram starts
with an empty, editable canvas. Elements not depicted in the active diagram
are not geometry errors. After JointJS mounts, the SVG fallback still lists
depictions with unusable geometry and listed inputs. JointJS Core is distributed
under MPL-2.0; its license is included in the NuGet package at `licenses/LICENSE`.

## JointJS editing

`DmnJointDiagram` owns its JS module and transient editor-local clipboard.
`DmnJointDiagramEventBridge` alone exposes JS-invokable methods. Both kits
share this canvas, `DmnStencilPanelBase`, typed stencil groups/entries, and
`DmnEditorSession.CanvasSelection`/`ArmedTool`; each kit renders its own panel.
No stencil owns JS. With a custom composition, supply the same session and
current projection to stencil and canvas, subscribe to session changes, and
display `OperationCompleted` refusals. Keep all components inside one
interactive render boundary.

The canvas has no internal toolbar; editor chrome drives it through:

| Member | Purpose |
|---|---|
| `Task ZoomInAsync()`, `ZoomOutAsync()`, `ResetZoomAsync()`, `FitToContentAsync()` | Viewport commands; never enter document history. |
| `EventCallback<double> OnViewportChanged` | Reports the zoom factor after every viewport change, including mount. |
| `EventCallback<DmnElementHandle> OnDrillDownRequested` | Requests the decision-logic editor for a decision whose `LogicKind` is not `None`. When set, the canvas shows a drill-down glyph; the glyph, double-click on the decision, Enter on a focused decision, or Ctrl+Enter raise it. |
| `string? Theme`, `string? Contrast` | Rendered as `data-dmn-theme` (`light`/`dark`) and `data-dmn-contrast` (`high`) on the host. |

### Styles and tokens

The canvas mirrors the BPMN canvas files and token vocabulary:

| File | Contents |
|---|---|
| `DmnTheme.css` | `--dmn-font-family`, `--dmn-font-size`, `--dmn-stroke`, `--dmn-fill`, `--dmn-header-fill`, `--dmn-label-color`, `--dmn-canvas-background`, `--dmn-grid-color`, `--dmn-chrome-border`, `--dmn-guide-color`, `--dmn-selection-color`, `--dmn-surface-background`, `--dmn-surface-foreground`, `--dmn-surface-border`, `--dmn-surface-hover`, `--dmn-overlay-scrim`, `--dmn-error-color`, `--dmn-warning-color`, optional `--dmn-canvas-height`; light, dark and high-contrast palettes selected by `data-dmn-theme`/`data-dmn-contrast` or the system preference. Defaults equal BPMN's. |
| `DmnCanvas.css` | `.dmn-joint-diagram`, `.dmn-joint-paper`, panning/drop-target states, `.dmn-canvas-status`, snaplines, `.dmn-handle*`, `.dmn-connect-handle`, `.dmn-connect-preview`, `.dmn-rubber-band`, `.dmn-canvas-context-menu`, `.dmn-canvas-confirmation`, and low-specificity stencil defaults (`.dmn-stencil`, `[data-dmn-stencil]`). |
| `DmnShapes.css` | Shape, edge, logic glyph and `.dmn-drill-down` styles; `.dmn-is-selected`; the SVG fallback `.dmn-diagram*` styles. |
| `DmnAccessibility.css` | `.dmn-visually-hidden`, reduced motion and forced colors. |
| `DmnLabelEditor.css` | In-place label editor. |

Create/select a DMNDI diagram using the managed DRD controls first. Arm a
stencil tool then click blank canvas, drag its entry onto canvas, or focus
canvas and press Enter. Escape cancels placement or an active gesture.
New shapes receive explicit default bounds; importing or viewing never
generates missing geometry.

Stencil drops are centered on the pointer, just like BPMN. Creation, append,
and paste use the configured grid and bounded collision search. A collision
search inside a Decision Service stays inside its intended compartment; a
placement with no room is refused instead of silently changing membership.

Click/Space selects; Ctrl/Meta-click toggles; Shift-click extends;
Shift-drag blank canvas selects a rectangle. Drag a selected shape to move
the selection with snapping and alignment guides; Shift+arrows nudges selected
shapes. Resize and label handles accept dragging or arrow keys. Double-click
or Enter inspects (or drills down into decision logic when enabled); F2 or
Alt-double-click edits visible text. Existing DI text
overrides remain depiction-specific; otherwise text editing renames semantics.

Hovering a shape shows a connect affordance, as on the BPMN canvas; drag it to
a target. Alternatively press C, followed by clicking a target. Enter on a connection handle followed by
Enter on a focused target also works. Endpoint handles reconnect an edge;
interior handles and segment handles edit its route. Shift-double-click an
edge inserts a waypoint; Delete on an interior waypoint removes it.
Arrow keys move interior/segment handles. Relationships use shared JSON rules
for live checks and managed checks for cycles, duplicates, and identity.
Requirements follow DMN 1.5 source/target kinds; associations must have a text
annotation at one end. Clicking anywhere inside a text annotation selects it.
Requirements are drawn straight between explicit waypoints. Labels wrap only
between words; a word longer than the box stays whole on its own line.

The context menu (right-click or Shift+F10) matches the BPMN canvas: edit
label, copy, cut, duplicate and delete for the target. Read-only keeps only
copy, and blank canvas shows an empty state. Other commands (inspect, connect,
append, paste, history) remain available through the toolbar and keyboard.

Ctrl/Meta+C/X/V/D provide copy/cut/paste/duplicate.
Clipboard is local to this canvas, not the OS; copied graph selections must
be closed over required references. Unsupported opaque/vendor XML, imports,
custom types, and shared styles are refused rather than lost. Pasted identities
are regenerated and internal references remapped. Source-backed requirements
cannot currently reconnect to a different owner or change their source-reference
XML kind; such operations report `DMN_DRD_UNSAFE_REPARENT`. Supported reconnections
preserve relationship identity and explicitly update the edited endpoint geometry.

Delete opens a modal confirmation and rechecks its captured guard. Deleting an
element also removes its requirements, associations, decision-service membership
references and their depictions in the same step; references from preserved or
vendor content still block semantic deletion. Remove depiction only removes the chosen DI
representation, not semantics. Cut is immediate and undoable, with the same
reference-safety checks. Ctrl/Meta+Z, Ctrl/Meta+Shift+Z and Ctrl+Y control history.
A compound gesture/paste/delete is one atomic history step.

Drag blank canvas to pan; Ctrl/Meta+wheel or pinch zooms around the pointer;
the host's zoom commands call the methods above. Fit/reset
restores the supplied/automatic viewport. Viewport changes never enter document
history. Source, diagram, revision or access changes cancel stale previews;
rejected edits restore the authoritative projection and surface diagnostics.
Read-only retains selection, inspection, copying, and viewport navigation.
Text inputs keep native shortcuts.

### Decision Service containers

Expanded services contain output decisions in the upper region and internal
encapsulated decisions below the solid divider. The service name remains in
the output region. Creating or moving a decision fully into a region changes
that service's semantic membership atomically with the geometry. Moving a
decision out removes its membership without deleting the decision. Input Data
stays outside; straddling a border/divider or dropping into ambiguous overlapping
services is refused. Collapsed services do not accept compartment drops.

A member decision that is created, appended or moved across the service's outer
border, while staying wholly within its compartment, grows the service (never
shrinks it) in the same edit; the divider stretches with it and connected edges
re-anchor. Crossing the divider is still refused.

Moving a service carries its explicitly depicted members, labels, and internal
connectors; unrelated overlapping shapes are not captured. Selecting a service
and one of its members never moves the member twice. Resizing keeps member
dimensions intact and cannot clip their bounds.

Select an expanded service to reveal its splitter. Drag it vertically or focus
it and use Up/Down. It stays between the existing decisions, keeps its endpoints
on the border, and never changes membership by crossing a decision. Escape
cancels a preview. Each move, resize, or splitter edit is one undoable operation.
Service bounds, divider waypoints, and membership references are saved in DMN XML.

### Append and paste

The contextual append tools create a
decision, Input Data, or Knowledge Source with a valid requirement as one edit.
A new decision depends on the selected node; new inputs and knowledge sources
feed the selected decision. Only valid combinations are offered. A decision
appended to a decision inside a service joins the same compartment, growing the
service when needed. Inputs and knowledge sources feeding a decision inside a
service are placed outside that service.

Paste centers the copied selection at the pointer while it is inside this
canvas, otherwise at the visible viewport center, with snapping/collision
placement and relative geometry preserved. Duplicate remains a relative-offset
operation. The clipboard remains canvas-local.

Decision tables and boxed expressions remain separate editors reached through
inspection/navigation.

## SVG fallback

Provide a `DmnDiagramView` through the `Diagram` parameter. Its immutable
`Shapes` and `Edges` contain a stable caller-owned `Key`, optional original
shape/edge and semantic IDs, names, selection flags, and exact bounds or ordered
waypoints. Keys must be unique within shapes and within edges, including when
source IDs are absent. Selection is controlled by the owner: a callback never
changes the supplied DTOs. `Viewport` is an optional SVG display viewport; when
omitted, the view frames existing geometry without changing it.

Shapes without usable bounds and edges without at least two finite waypoints
remain selectable in an accessible list. Invalid label or decision-service
divider geometry is reported in the view. Shape labels use supplied label
bounds when available; otherwise their position is a visual decoration inside
the supplied shape. Edge labels are drawn only when label bounds are supplied.
All text is encoded.

For a decision service, supply `DecisionServiceDividerWaypoints` in source
order. The component never invents or persists a missing service divider.
An `IsCollapsed` service instead shows the collapsed notation and does not
display its retained divider; the flag does not hide separately supplied nodes.
Set `RequiresDecisionServiceDivider` only when the owner knows whether the
expanded service's contained decisions require one. A required, missing
divider is reported; unknown requirements do not imply completeness.
`UseAlternativeInputDataShape` chooses the paper-sheet input notation.
`IsListedInputData` on an input replaces its separate symbol with a name inside
each requiring decision, when the information-requirement DTO identifies the
input and decision through `SourceShapeKey` and `TargetShapeKey`. The separator
inside that decision is only a notation decoration, not DMNDI geometry. Listed
inputs and their requirements remain selectable in a list; their original
bounds and waypoints are untouched. Missing endpoint mappings are reported
instead of guessed.

`SelectionRequested` emits a `DmnDiagramSelectionRequest` with an element
reference and replace, toggle, or extend mode; a null reference requests
clearing selection. `GestureRequested` emits inspect, rename, or delete
requests. Read-only mode is the default and suppresses rename and delete while
retaining selection and inspection. The host must authorize, validate, and
apply any edit and then supply a new view. Click selects, double-click or Enter
requests inspection, Space selects, arrows/Home/End navigate, and F2/Delete
request edits when enabled. `FocusAsync` focuses the current item using Blazor's
framework focus support. `Labels` and `AriaLabel` let either kit provide
localized accessible text. If `Labels` is null, the view uses a registered
`IStringLocalizer<DmnStrings>` or the built-in resources; setting it back to
null restores that automatic localization. By default the view uses a registered
`IStringLocalizer<DmnStrings>` when available and otherwise reads the built-in
resources for the current UI culture. Missing host translations fall back to
the built-in resource; an explicitly supplied `Labels` value takes precedence.

This component does not map a DMN document into view DTOs, create diagrams,
route edges, drag, resize, connect, execute commands, or persist content. Those
operations belong to a managed session and its host.
