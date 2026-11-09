# Hasseware.AspNetCore.Components.DmnEditor

The standalone standard-HTML Blazor DMN 1.6 editor uses the shared DMN Core
package. It does not depend on the Fluent UI kit, a storage implementation, or
a decision engine. The host owns the session, source identity, authorization,
imports, and persistence.

## Install

```shell
dotnet add package Hasseware.AspNetCore.Components.DmnEditor
```

```csharp
using Hasseware.AspNetCore.Components.Dmn;

builder.Services.AddDmnEditor();
```

Include both stylesheets in the host HTML:

```html
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnTheme.css" />
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnCanvas.css" />
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnShapes.css" />
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnAccessibility.css" />
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.Dmn/css/DmnLabelEditor.css" />
<link rel="stylesheet" href="_content/Hasseware.AspNetCore.Components.DmnEditor/css/DmnEditor.css" />
```

Place the editor and its event callbacks inside the same interactive Blazor
render boundary. The Core static-web-assets initializer provides diagram
keyboard behavior; no kit-specific JavaScript registration is required.

`DmnEditor` follows the BPMN editor's composition model. It renders a CSS-grid
shell with landmarked regions: a toolbar row, a stencil (`region`), the canvas
(`region`), a property panel (`region`), and a validation footer. Each region
uses a replaceable built-in part. The canvas hosts `DmnJointDiagram` for full
DRD editing (create, connect, move, resize, delete, labels, clipboard; see the
Core diagram README). Decision logic opens **inside the canvas region** with a
breadcrumb (`DRD › Decision name`) leading back to the diagram.

```razor
@using Hasseware.AspNetCore.Components.Dmn

<DmnEditor Session="@session" ReadOnly="@isReadOnly"
           XmlImportRequested="OpenAsync" XmlExported="ExportAsync"
           NavigationRequested="NavigateAsync" />
```

### Parts and slots

| Part | Default slot | Behavior base (Core) |
|---|---|---|
| `DmnToolbar` | `ToolbarContent` | `DmnToolbarBase`: zoom out/in/reset/fit through `DmnCanvasSurface`, undo/redo, import, export, validate, and the diagram navigator. `ShowZoom`, `ShowUndoRedo`, `ShowDocumentActions`, `ShowDiagrams`, `AriaLabel`, `ChildContent` (extra buttons). |
| `DmnContextualActions` | `DmnEditorCanvas.ContextualActions` | `DmnContextualActionsBase`: selected-shape append buttons, localized notation icons, guarded canvas commands and BPMN-style positioning. Included by the default editor. |
| `DmnDiagramNavigator` | inside `DmnToolbar` | `DmnDiagramNavigatorBase`: switch, create, rename (name/missing ID), and delete (guarded confirmation) DMNDI diagrams. Switching stays available while read-only. `AriaLabel`. |
| `DmnStencilPanel` | `StencilContent` | `DmnStencilPanelBase`: BPMN stencil contract — `role="listbox"` groups with `role="option"` items, registry glyph and label, `title` tooltip, roving tabindex (one tab stop), Arrow Up/Down/Left/Right and Home/End move focus, Enter/Space arms, Escape disarms, native drag, click-to-arm. `AriaLabel`, `EmptyMessage`, `ShowLabels`. |
| `DmnPropertyPanel` | `PanelContent` | `DmnPropertyPanelBase`: current properties (element ID first, then name and semantic fields), preserved XML, logic actions (open/add/replace). `AriaLabel`, `ChildContent`. |
| `DmnValidationPanel` | `Footer` | `DmnValidationPanelBase`: summary counts, incomplete/stale state, diagnostics that navigate. `AriaLabel`, `ShowChecks`. |
| `DmnLogicView` | (canvas drill-down) | `DmnLogicViewBase`: breadcrumb, decision table or literal expression editor, opaque logic preserved read-only. |

Edit label, Delete, and More actions use the same decorative glyphs and
typography as standard BPMN. Right-click context-menu commands are text-only,
also matching standard BPMN; append buttons retain DMN notation icons.

`ShowStencil`, `ShowPanel`, and `ShowValidation` hide regions; `StencilLabel`
and `PanelLabel` rename their landmarks; `Dialogs` renders after the shell and
`CanvasOverlays` inside the canvas. `Theme` and `Contrast` flow to the canvas as
`data-dmn-theme`/`data-dmn-contrast`.

Custom parts placed in a slot receive these cascades from the editor scope:
`DmnEditorSession`, `DmnEditorState` (read-only snapshot), `DmnEditorContext`
(guarded editor operations: export, validate, history, selection, logic), and
`DmnCanvasSurface` (zoom level, `ZoomInAsync`, `ZoomOutAsync`, `ResetZoomAsync`,
`FitToContentAsync`). Derive from a Core base, or from `DmnEditorComponentBase`,
to get them as typed properties.

### Reusable semantic property form

`DmnPropertyForm` renders the current `DmnEditorContext.SelectedElement` (or
definitions when no element is selected) inside a `DmnEditorScope`, without
the panel's outline. No parameters are required. The panel and contextual
inspectors reuse the same fields, guarded commands, and logic-editor actions.

Optional `EditStarted` (`EventCallback`) and `EditCompleted`
(`EventCallback<DmnEditResult>`) bracket each form edit, including service
membership and relationship endpoint changes. Hosts can use these callbacks to
refresh an inspector's guard after its own edits. `ChildContent`, `Class`,
`AriaLabel`, and unmatched attributes support host presentation.

Enum/reference selectors retain unknown or unresolved imported values.
Endpoint editing uses existing depictions and guarded reconnect commands;
source-backed requirement ownership and unresolved references remain visibly
read-only. Service membership covers output decisions, encapsulated decisions,
input decisions, and input data without changing geometry.

### Decision-logic drill-down

Navigation state lives in the session: `DmnEditorSession.OpenLogic(handle)`
(returns `false` for anything that is not a decision in the document),
`CloseLogic()`, `DrilledElement`, and `DrilledDecision`. The canvas raises a
drill-down for decisions with logic; the property panel's *Open* action and
`DmnEditorContext.OpenLogicAsync` do the same. Opening logic clears the armed
stencil tool. The drill-down closes automatically when the decision is deleted
(including by undo/redo) or the document is reset. Read-only access keeps the
view navigable but disables edits.

## Component contract

`DmnEditor` and the independent `FluentDmnEditor` expose the same parameters
(in addition to the slots and layout switches above):

| Parameter | Type | Meaning |
|---|---|---|
| `Session` | `DmnEditorSession` | Required host-owned document, selection, history, identity, and revision. |
| `ReadOnly` | `bool` | Disables editing in this component without changing the session. |
| `XmlImportRequested` | `EventCallback` | Requests host-controlled opening; the editor does not fetch files or reset the session itself. |
| `XmlExported` | `EventCallback<DmnExportResult>` | Receives every export result, including refusals and diagnostics. |
| `NavigationRequested` | `EventCallback<DmnEditorSelection>` | Receives explicit Open/inspect navigation requests. Selection alone does not invoke it. |
| `ValidationReport` | `DmnValidationReport?` | Host-supplied report, preferred over an internally generated report. |
| `ValidationRequested` | `EventCallback` | When supplied, delegates validation to the host. Otherwise Validate runs Core validation. |
| `ImportResolver` | `IDmnImportResolver?` | Optional host-controlled import resolver for built-in validation. |
| `ExpressionValidator` | `IDmnExpressionValidator?` | Optional FEEL syntax validator for built-in validation; it does not execute expressions. |
| `Schemas` | `XmlSchemaSet?` | Optional compiled, host-provided DMN 1.6 schemas. |
| `EditRejected` | `EventCallback<DmnEditResult>` | Receives refused edits and history operations. |
| `DocumentChanged` | `EventCallback<DmnDocument>` | Receives edits, undo, redo, and reset, including changes made outside this component. |
| `Class`, `Style`, `AriaLabel` | `string?` | Root styling and accessible-name overrides. |

Effective read-only is `ReadOnly || Session.IsReadOnly`. Navigation, validation,
and export remain available; import, editing, and history mutation are blocked.
The host still enforces its own authorization. Dispose the session when its
owner is finished; disposing the component only removes its subscription and
cancels its own in-flight validation. A disposed session displays an
unavailable-state message rather than editable controls.

Text and multi-field drafts capture the rendered session state. Revision,
selection, source, session, or access changes make them stale; stale submissions
are rejected rather than overwriting newer work. A keyboard Delete on the
diagram opens a guarded confirmation; Cancel does not edit anything.

## Host-owned XML and persistence

The following example uses the **optional** Core `IDmnDocumentHost` contract.
Register your own implementation; `"example"` is a placeholder for the
identity chosen by your application. A simple file picker/download callback is
also possible without `IDmnDocumentHost`.

`DecisionEditor.razor`:

```razor
@using Hasseware.AspNetCore.Components.Dmn
<DmnEditor Session="@_session" ReadOnly="@_readOnly"
           XmlImportRequested="OpenAsync" XmlExported="SaveAsync"
           DocumentChanged="OnDocumentChanged" />
<p role="status">@_status</p>
```

`DecisionEditor.razor.cs`:

```csharp
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Microsoft.AspNetCore.Components;

public partial class DecisionEditor : IDisposable
{
    [Inject]
    private IDmnDocumentHost Documents { get; set; } = default!;

    private readonly DmnEditorSession _session = new(
        new DmnDocument
        {
            Definitions = new DmnDefinitions
            {
                Id = "draft", Name = "Untitled", Namespace = "urn:example:draft"
            }
        },
        "draft");
    private bool _readOnly;
    private bool _hasUnsavedChanges;
    private long _accessVersion;
    private string? _status;

    private async Task OpenAsync()
    {
        if (_readOnly || _session.IsReadOnly || _hasUnsavedChanges)
        {
            _status = "Check access and save or explicitly discard changes before opening.";
            return;
        }

        try
        {
            var guard = _session.CaptureGuard();
            var accessVersion = _accessVersion;
            var source = await DmnDocumentHosting.OpenAsync(Documents, "example");
            if (source.Status != DmnDocumentReadStatus.Found || source.Content is null)
            {
                _status = $"Open failed: {source.Status} {source.Detail}";
                return;
            }

            var imported = DmnXmlReader.Read(source.Content.Value);
            if (_readOnly || _session.IsReadOnly || _hasUnsavedChanges
                || accessVersion != _accessVersion
                || !_session.TryReset(guard, imported.Document, "example", source.Revision))
            {
                _status = "Document or access changed while opening; open it again.";
                return;
            }

            _hasUnsavedChanges = false;
            _status = string.Join("; ", imported.Diagnostics.Select(d => $"{d.Code}: {d.Message}"));
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException
            or DmnXmlException or InvalidOperationException or OperationCanceledException)
        {
            _status = $"Open failed: {exception.Message}";
        }
    }

    private async Task SaveAsync(DmnExportResult export)
    {
        _status = string.Join("; ", export.Diagnostics.Select(d => $"{d.Code}: {d.Message}"));
        var bytes = export.Bytes;
        if (!export.Success || bytes is null)
        {
            return; // Export was refused; the diagnostics explain why.
        }
        if (_readOnly || _session.IsReadOnly)
        {
            _status = "Saving is not permitted.";
            return;
        }

        try
        {
            var guard = _session.CaptureGuard();
            var accessVersion = _accessVersion;
            var saved = await DmnDocumentHosting.SaveAsync(Documents, guard.SourceIdentity, bytes, guard.SourceRevision);
            if (saved.Status != DmnDocumentSaveStatus.Saved)
            {
                _status = $"Save failed: {saved.Status} {saved.Detail}";
            }
            else if (_readOnly || _session.IsReadOnly || accessVersion != _accessVersion
                || !_session.TrySetSourceRevision(guard, saved.Revision))
            {
                _status = "An older snapshot was saved. Reconcile with the host before saving again.";
            }
            else
            {
                _hasUnsavedChanges = false;
                _status = $"Saved. {_status}";
            }
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException
            or InvalidOperationException or OperationCanceledException)
        {
            _status = $"Save outcome unknown; re-read before retrying. {exception.Message}";
        }
    }

    private void OnDocumentChanged(DmnDocument _) => _hasUnsavedChanges = true;

    // Call whenever the host changes component-level access.
    private void SetReadOnly(bool value)
    {
        if (_readOnly != value)
        {
            _readOnly = value;
            _accessVersion++;
        }
    }

    public void Dispose()
    {
        _session.Dispose();
        GC.SuppressFinalize(this);
    }
}
```

Capture a session guard before every asynchronous open, validation, or save;
verify it after the await. `TryReset` and `TrySetSourceRevision` make the final
session update conditional on the captured guard. `DmnDocumentHosting`
validates host responses and copies byte buffers. The host must enforce
authorization and compare and write storage revisions atomically. A transport
failure can leave a save's outcome unknown; re-read before retrying.

Without `ValidationRequested`, the Validate button calls
`DmnStructuralValidation.ValidateAsync` with the optional resolver, expression
validator, and schema set. It discards results when the captured session guard
is stale. Alternatively the host can supply `ValidationRequested` and
`ValidationReport`, using the same guard pattern. Reports show check status,
diagnostics, and staleness explicitly: unchecked/unsupported is **not** a
pass. The package does not bundle formal OMG schemas; a host may provide
authorized, precompiled offline schemas. Imports are never fetched
automatically, and transitive/unresolved imports remain unchecked.

## Authoring and preservation

* Create decision, input-data, business-knowledge, knowledge-source,
  decision-service, and text-annotation elements from the stencil;
  connect, move, resize, and delete them on the canvas. Rename and edit
  properties in the property panel. The diagram is a view; geometry and
  identifiers are not invented.
* The toolbar's diagram navigator lists, creates, renames, and deletes diagrams;
  the selected diagram is shown on the canvas. Removing a depiction without
  deleting its element uses the canvas context menu (*Remove from diagram*).
* Author literal expressions and decision tables, including policy,
  orientation, columns, rules, annotation cells, and input/output-cell text,
  type references, and expression languages. Shared history provides undo and
  redo. The table explains the active hit policy and collect aggregation.
  Keyboard-operable rule action disclosures insert before/after, duplicate, or
  remove a rule. No decision execution is performed.
* Unsupported expressions, encapsulated business-knowledge functions, root
  content, and imported values are preserved read-only. The namespace and
  import declarations are also read-only; changing them safely requires
  coordinated reference rewrites. Unchanged imported XML exports its original
  bytes; unsafe edits or removals are refused and diagnosed.
* Existing XML identifiers are not renamed. Missing identifiers can be assigned
  explicitly. New/assigned IDs must be unique XML NCNames; a choice that would
  bind a pre-existing unresolved XML or vendor reference is refused rather than
  silently changing its meaning.

## Common automation and accessibility contract

Both kits expose the following selectors within `[data-dmn-editor]`. Controls
retain native/Fluent accessible names and keyboard behavior; selectors are not a
replacement for labels.

* Regions: `.dmn-editor__toolbar`, `.dmn-editor__stencil`, `.dmn-editor__canvas`
  (`data-dmn-view="drd|logic"`), `.dmn-editor__panel`, `.dmn-editor__footer`,
  and `.dmn-editor__notices` (operation errors as `role="alert"`). The shell
  collapses to a single column at 600px and below, like the BPMN editor.
* Toolbar (`[role="toolbar"]`): `[data-dmn-action="zoom-out"]`, `zoom-in`,
  `zoom-reset`, `zoom-fit`, `undo`, `redo`, `import`, `export`, `validate`.
* Stencil: `.dmn-stencil[role="listbox"]` with
  `[role="option"][data-dmn-stencil="{index}"]`; the armed option has
  `aria-selected="true"`.
* Property panel `[data-dmn-properties]` with the `[data-dmn-logic]` fieldset and its
  `open-logic`, `create-table`, `create-literal`, `replace-table`, and
  `replace-literal` actions.
* Diagram navigator `[data-dmn-diagrams]`: `[data-dmn-diagram-choice]` with
  `[data-dmn-diagram="{handle}"]` options, `create-diagram`, `delete-diagram`,
  and the `.dmn-diagrams__confirm[role="alertdialog"]` with
  `confirm-delete-diagram` and `cancel-delete-diagram`.
* Logic view `[data-dmn-logic-view="{decisionHandle}"]`: breadcrumb
  `nav.dmn-logic__breadcrumb` with the `close-logic` action.
* Validation `[data-dmn-validation]`: items
  `.dmn-validation__item--error|warning|info` with `open-diagnostic` actions.
* Decision table: `[data-dmn-cell-kind="input|output|annotation"]` together
  with `[data-dmn-rule="{ruleHandle}"]` and
  `[data-dmn-column="{zeroBasedIndex}"]`; add actions use `add-input`,
  `add-output`, `add-annotation`, and `add-rule`. Rule action disclosures use
  `[data-dmn-rule-actions="{ruleHandle}"]` with `insert-rule-before`,
  `insert-rule-after`, `duplicate-rule`, and `remove-rule` actions.
* Keyboard deletion uses `[data-dmn-delete-confirmation]` with
  `confirm-keyboard-delete` and `cancel-keyboard-delete` actions.

Handles are transient session identities, not persisted XML IDs. Table cell
labels identify the one-based rule and column; type and language labels include
the cell label. The shared diagram uses keyboard-operable elements and roving
focus. On focused non-editable DMN surfaces, Ctrl/Meta+Z undoes and
Ctrl/Meta+Shift+Z or Ctrl+Y redoes within this editor. The scoped handler does
not capture native text-input/content-editable undo or unrelated shortcuts,
and does not let handled history keys reach an enclosing BPMN editor.

## Localization and tests

Chrome strings use `IStringLocalizer<DmnEditorStrings>` when supplied and fall
back to the package resources. German translations cover common actions,
navigation, table cells, and destructive warnings; untranslated entries and
other generated catalogs currently fall back to English. Document values are
not translated. Refresh XLF files after changing neutral resources:

```shell
dotnet msbuild src\DmnEditor\Hasseware.AspNetCore.Components.DmnEditor.csproj /t:UpdateXlf
dotnet run --project tests\Dmn.Editor.Tests\Hasseware.AspNetCore.Components.DmnEditor.Tests.csproj
```
