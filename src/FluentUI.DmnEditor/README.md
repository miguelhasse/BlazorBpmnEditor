# Hasseware.FluentUI.AspNetCore.Components.DmnEditor

Standalone Fluent UI Blazor authoring kit for DMN 1.6. Targets .NET 11 and
uses the repository's Fluent UI **v5** dependency. The kit depends on DMN
Core and Fluent UI, not on either BPMN editor kit or the standard DMN kit.
It does not execute decisions or provide persistence.

## Host setup

```csharp
using Hasseware.FluentUI.AspNetCore.Components.Dmn;
using Microsoft.FluentUI.AspNetCore.Components;

builder.Services.AddFluentUIComponents();
builder.Services.AddFluentDmnEditor();
```

The host configures Fluent services, theme, and any providers its application
needs. `AddFluentDmnEditor()` registers localization; it does not configure
Fluent services. Load the Core and Fluent DMN stylesheets in this order:

```html
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnTheme.css" />
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnCanvas.css" />
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnShapes.css" />
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnAccessibility.css" />
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnLabelEditor.css" />
<link rel="stylesheet" href="_content/Hasseware.FluentUI.AspNetCore.Components.DmnEditor/css/FluentDmnEditor.css" />
```

Fluent assets and the Core diagram keyboard initializer use Blazor static web
assets. Keep the editor and its session inside one interactive render
boundary; a live session cannot be serialized across render-mode boundaries.

In normal contrast, the host's Fluent UI v5 theme tokens take precedence over
the editor's `Theme` parameter, matching Fluent BPMN. Configure light/dark and
accent through the host's Fluent theme. `FluentDmnEditor.css` maps those tokens
on both the editor root and its JointJS canvas, so chrome and diagram colors
update together. The script-free SVG uses the same palette and still accepts
`--dmn-diagram-*` overrides. `Contrast="high"` uses the DMN Core palette
selected by `Theme` or system preference; forced-colors mode uses system colors.

`FluentDmnStencilPanel` renders Fluent markup over Core's shared stencil
behavior. Both kits share the same JointJS DRD editing, selection sets, guarded
commands, history, keyboard alternatives, and in-canvas decision-logic
drill-down; neither kit depends on the other. See Core's diagram README for
canvas-local clipboard and fidelity-aware reconnection limitations.

`FluentDmnContextualActions` supplies the selected-shape append toolbar, sharing
`DmnContextualActionsBase` with the standard kit. The default layout includes it;
custom compositions place it in `DmnEditorCanvas.ContextualActions` inside the same
`DmnEditorScope`. The separate hover/selection "+" connection handle is unchanged.
See [contextual append tools](../../docs/dmn.md#contextual-append-tools).

Create and dispose the host-owned session; parsing and persistence remain host
responsibilities. For example, after loading source bytes and an optional
storage revision:

```csharp
using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

var imported = DmnXmlReader.Read(xmlBytes.AsMemory());
// Present imported.Diagnostics to the user as appropriate.
var session = new DmnEditorSession(imported.Document, sourceIdentity, sourceRevision);
```

Render from the host's interactive component:

```razor
@using Hasseware.FluentUI.AspNetCore.Components.Dmn

<FluentDmnEditor Session="@session"
                 XmlImportRequested="@OpenXmlAsync"
                 XmlExported="@ReceiveExportAsync"
                 NavigationRequested="@NavigateAsync" />
```

`OpenXmlAsync`, `ReceiveExportAsync`, and `NavigateAsync` are host-defined
callbacks. For example, an import callback can capture a guard before awaiting
the user's unsaved-change decision or the source:

```csharp
private async Task OpenXmlAsync()
{
    if (isReadOnly || session.IsReadOnly)
        return;

    var guard = session.CaptureGuard();
    if (!await ConfirmDiscardUnsavedChangesAsync())
        return;

    var source = await PickXmlAsync(); // null when cancelled
    if (source is null || isReadOnly || session.IsReadOnly)
        return;

    var imported = DmnXmlReader.Read(source.Bytes.AsMemory());
    if (!AcceptImportDiagnostics(imported.Diagnostics))
        return;

    if (!session.TryReset(guard, imported.Document, source.Identity, source.Revision))
        ShowStaleImportMessage();
}
```

The picker, confirmation, diagnostic handling, and stale-import message are
host-defined. `TryReset` fails without changing state if the guard is stale or
the session is disposed; it does not itself enforce the host's read-only
policy. Recheck access after awaiting and dispose the session when finished.

## Public composition contract

`FluentDmnEditor` is in `Hasseware.FluentUI.AspNetCore.Components.Dmn` and
follows `FluentBpmnEditor`'s composition model: a CSS-grid shell
(`section.dmn-editor.fluent-dmn-editor[data-dmn-editor]`) with a toolbar row,
stencil, canvas, and property-panel `region` landmarks and a validation footer.
Each region uses a replaceable Fluent part built on the same Core behavior base
as the standard kit:

| Part | Slot | Core base |
|---|---|---|
| `FluentDmnToolbar` | `ToolbarContent` | `DmnToolbarBase` (zoom out/in/reset/fit, undo/redo, import, export, validate, diagram navigator; `ShowDiagrams`) |
| `FluentDmnDiagramNavigator` | inside `FluentDmnToolbar` | `DmnDiagramNavigatorBase` (switch, create, rename, guarded delete of diagrams) |
| `FluentDmnStencilPanel` | `StencilContent` | `DmnStencilPanelBase` (listbox/option stencil with `DmnIconRegistry` glyphs, roving tabindex with arrow/Home/End keys, Enter/Space arm, Escape disarm, drag and click-to-arm) |
| `FluentDmnPropertyPanel` | `PanelContent` | `DmnPropertyPanelBase` (outline, element ID/name/semantic properties, logic actions) |
| `FluentDmnValidationPanel` | `Footer` | `DmnValidationPanelBase` |
| `FluentDmnLogicView` | canvas drill-down | `DmnLogicViewBase` (breadcrumb, `FluentDmnTable`, literal editor) |

Edit label, Delete, and More actions use the same Regular.Size20 `FluentIcon`
components as Fluent BPMN. Context-menu commands use `FluentButton.IconStart`
with icon-only buttons; append buttons retain DMN notation icons.

Layout parameters are `ShowStencil`, `ShowPanel`, `ShowValidation`,
`StencilLabel`, `PanelLabel`, `Theme`, `Contrast`, `Dialogs`, and
`CanvasOverlays`. Slot content receives the `DmnEditorSession`,
`DmnEditorState`, `DmnEditorContext`, and `DmnCanvasSurface` cascades. Opening
a decision's logic (canvas drill-down, the panel's *Open* action, or
`DmnEditorSession.OpenLogic`) replaces the canvas region with the logic editor
and a `DRD › Decision` breadcrumb; `CloseLogic` returns. See the standard kit
README for the full drill-down contract.

All parameters are optional except `Session`.

| Parameter | Type | Behavior |
|---|---|---|
| `Session` | `DmnEditorSession` | Required host-owned document, selection, access, and history. |
| `ReadOnly` | `bool` | Defaults to `false`; effective read-only is this value **or** `Session.IsReadOnly`. Does not change session access. |
| `XmlImportRequested` | `EventCallback` | Requests host import; disabled without a callback or in read-only mode. |
| `XmlExported` | `EventCallback<DmnExportResult>` | Receives complete bytes or a refused export and diagnostics; disabled without a callback. Export remains available in read-only mode. |
| `NavigationRequested` | `EventCallback<DmnEditorSelection>` | Notifies the host when an element is explicitly opened, including diagram inspect and available diagnostic links. Plain selection updates the session without this callback. |
| `ValidationReport` | `DmnValidationReport?` | Host-supplied validation snapshot, preferred over an internal report. |
| `ValidationRequested` | `EventCallback` | If supplied, Validate requests host validation; otherwise the kit runs Core structural validation. |
| `ImportResolver` | `IDmnImportResolver?` | Host-controlled import resolver for built-in validation. No imports are fetched by the reader or editor automatically. |
| `ExpressionValidator` | `IDmnExpressionValidator?` | Optional host FEEL/unary-test validation provider for built-in validation. |
| `Schemas` | `XmlSchemaSet?` | Optional host-supplied offline DMN 1.6 schemas for built-in validation. |
| `EditRejected` | `EventCallback<DmnEditResult>` | Reports refused edits and history operations, including Core error codes and diagnostics. |
| `DocumentChanged` | `EventCallback<DmnDocument>` | Reports session edit, undo, redo, and reset snapshots; not a save operation. |
| `Class`, `Style`, `AriaLabel` | `string?` | Additional root class, inline style, and accessible name. |

Inspect `DmnExportResult.Success`, `Bytes`, and `Diagnostics` before saving.
Import/export callbacks do not implement a file picker, storage, authorization,
or conflict resolution. `XmlExported` does not carry a session revision:
serialize saving with edits, or export a host-captured `Session.State.Document`
with `DmnXmlWriter.Write` and verify the corresponding state/version before
committing. Use `SourceIdentity` and `SourceRevision` with the host's
optimistic concurrency mechanism; do not mark newer edits saved merely because
an older asynchronous save completed. Similarly, capture a guard before an
asynchronous import, recheck access, and use guarded `TryReset` to atomically
reject source replacement when state changed.

Built-in validation captures a session guard, discards results if state changed
while awaiting providers, and shows failed, unsupported, or unchecked checks
explicitly. Without schema or expression providers, those checks are not
silently treated as successful. A host running its own validation should
capture `Session.CaptureGuard()`, check `Session.IsCurrent(guard)` before
publishing a **new** `ValidationReport`, and handle provider failures. A report
becomes visibly stale after subsequent document revisions. Diagnostics with an
exact known top-level semantic handle can open that element; other diagnostics
remain visible without guessing a target.

## Reusable semantic property form

`FluentDmnPropertyForm` renders the current `DmnEditorContext.SelectedElement`
(or definitions when no element is selected) inside a `DmnEditorScope`, without
the property panel's outline. No parameters are required. It shares
`DmnPropertyFormBase` with the standard form and uses Fluent v5 selectors and
fields; `FluentDmnPropertyPanel` reuses it.

Optional `EditStarted` (`EventCallback`) and `EditCompleted`
(`EventCallback<DmnEditResult>`) bracket every form edit, including service
membership and relationship endpoint changes. These callbacks let a contextual
inspector refresh its own edit guard. `ChildContent`, `Class`, `AriaLabel`,
and unmatched attributes support host presentation.

All four service membership kinds are editable through guarded commands.
Unresolved references and source-backed requirement ownership remain visibly
read-only. Endpoint editing preserves existing DI and uses guarded reconnect;
the form never authors geometry or opaque XML.

## Authoring and preservation

- Create the seven standard DRD node kinds from the stencil, then connect,
  move, resize, and delete them on the canvas. Edit names and supported
  properties in the property panel. The toolbar's diagram navigator switches,
  creates, renames, and deletes diagrams; the chosen one is shown on the canvas. No IDs, positions, or routes are inferred.
- Create or edit decision tables and literal expressions; change supported
  metadata, hit policy and aggregation, add/remove/reorder inputs, outputs,
  annotations and rules, and edit cells. The table is presented horizontally
  without silently rewriting its stored preferred orientation. Active hit
  policies and collect aggregations have inline explanations. Keyboard-
  operable rule action disclosures insert before/after, duplicate, or remove
  rules. Malformed dimensions are reported rather than repaired automatically.
- Inspect imported values, unsupported expressions, business-knowledge
  encapsulated functions, and other preserved root content as read-only source
  where available. Imported values and unsupported logic are not replaced with
  editable approximations. Namespace, imports, existing XML IDs, and other
  unsupported structures are not authored here. Core preserves unknown/vendor
  content or refuses an unsafe edit/export with diagnostics.
- Deletes and dependency edits can be refused when references or opaque
  content make the change unsafe. These refusals are shown and sent to
  `EditRejected`.
- Keyboard Delete on the canvas opens a guarded confirmation; cancelling or a
  stale confirmation does not delete.

Undo and redo use shared session history. Navigation, inspection, and export
remain available in read-only mode. Text inputs retain a guarded draft until
Apply, Enter for single-line fields, or Cancel/Escape. Session, selection,
source revision, or read-only changes invalidate stale drafts instead of
applying them to a newer target.

## Accessibility and localization

Controls have accessible labels, landmarks, semantic table headers, and
visible focus styles. The shared diagram supports keyboard focus navigation
with arrows/Home/End, selection with Space, inspection with Enter, and edit
requests with F2/Delete. F2 selects the target and directs the user to its
properties; it does not automatically focus a field. Delete asks for explicit
confirmation and restores focus after deletion or cancellation. The editor uses Fluent
v5 controls, with semantic HTML for the surrounding document and table.
With focus on a non-editable surface inside this editor, Ctrl/Meta+Z requests
session undo, Ctrl/Meta+Shift+Z requests redo, and Ctrl+Y requests redo. The
DMN scope stops these matching shortcuts from reaching an enclosing BPMN
editor. Read-only and empty history do not mutate anything. Editable text and
selection controls retain native keyboard behavior; other modifier combinations
are not captured.

Kit strings use `IStringLocalizer<FluentDmnEditorStrings>` in
`Hasseware.FluentUI.AspNetCore.Components.Dmn.Resources`. English resources and
partial German resources are included; untranslated entries fall back to
English. Hosts can replace the localizer for additional translations. The
shared diagram uses Core's `IStringLocalizer<DmnStrings>` separately. Document
values and diagnostic messages from providers are not automatically translated.

### Shared accessibility and test selectors

The standard and Fluent compositions expose these stable data attributes in
addition to semantic roles and localized accessible names. Handles are
transient `DmnElementHandle.ToString()` values, not persisted XML IDs:

| Purpose | Selector |
|---|---|
| Editor, regions | `[data-dmn-editor]`, `.dmn-editor__toolbar`, `.dmn-editor__stencil`, `.dmn-editor__canvas[data-dmn-view="drd\|logic"]`, `.dmn-editor__panel`, `.dmn-editor__footer`, `.dmn-editor__notices` |
| Toolbar | `[role="toolbar"]` with `[data-dmn-action="zoom-out"]`, `zoom-in`, `zoom-reset`, `zoom-fit`, `undo`, `redo`, `import`, `export`, `validate` |
| Stencil | `.dmn-stencil[role="listbox"]`, `[role="option"][data-dmn-stencil="{index}"]` |
| Property panel | `[data-dmn-properties]` |
| Diagram navigator | `[data-dmn-diagrams]`, `[data-dmn-diagram-choice]`, `create-diagram`, `delete-diagram`, `confirm-delete-diagram`, `cancel-delete-diagram` |
| Decision logic | `[data-dmn-logic]` with `open-logic`, `create-table`, `create-literal`, `replace-table`, `replace-literal`; drill-down view `[data-dmn-logic-view="{handle}"]` with breadcrumb `close-logic` |
| Validation | `[data-dmn-validation]`, `.dmn-validation__item--error\|warning\|info`, `open-diagnostic` |
| Keyboard deletion | `[data-dmn-delete-confirmation]`, `[data-dmn-action="confirm-keyboard-delete"]`, `[data-dmn-action="cancel-keyboard-delete"]` |
| Table editing | `[data-dmn-action="add-input"]`, `add-output`, `add-annotation`, `add-rule` |
| Rule actions | `[data-dmn-rule-actions="{ruleHandle}"]`, with `insert-rule-before`, `insert-rule-after`, `duplicate-rule`, and `remove-rule` actions |
| Table cell | `[data-dmn-cell-kind="input\|output\|annotation"][data-dmn-rule="{ruleHandle}"][data-dmn-column="{zeroBasedIndex}"]` |

Use one literal cell-kind value in the last selector. Input/output cell text
controls are labelled `Rule {r}, input {c}` and `Rule {r}, output {c}`;
metadata controls prefix `Type reference, ` or `Expression language, `.
German uses `Regel {r}, Eingabe {c}` / `Regel {r}, Ausgabe {c}`, with
`Typreferenz, ` / `Ausdruckssprache, ` prefixes. Row/column labels are
one-based; `data-dmn-column` is zero-based.

## Tests

Run the xUnit v3 executable runner from the repository root:

```powershell
dotnet run --project tests\Dmn.FluentEditor.Tests -- -class "*FluentDmnEditorTests"
```

These are component-level bUnit tests, not a substitute for browser or
assistive-technology testing in the consuming host.
