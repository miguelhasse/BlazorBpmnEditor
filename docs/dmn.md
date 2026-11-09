# DMN 1.6 integration

The DMN packages provide authoring and validation, not decision execution or deployment.
DMN documents remain independent from BPMN documents; the host owns their identities, access,
persistence, and any workflow that saves both.

DMN 1.6 uses model namespace `https://www.omg.org/spec/DMN/20240513/MODEL/`, FEEL namespace
`https://www.omg.org/spec/DMN/20240513/FEEL/`, and DMNDI namespace
`https://www.omg.org/spec/DMN/20230324/DMNDI/`. Do not treat an older namespace as 1.6 or
rewrite it as a migration. DMNDI geometry is separate from semantic model data.

## Packages and composition

The independent [DMN Core](../src/Dmn/README.md) package owns the model, XML reader/writer,
validation contracts, editing state and diagram view. The [standard HTML editor](../src/DmnEditor/README.md)
and [Fluent UI editor](../src/FluentUI.DmnEditor/README.md) are separate native Blazor kits;
neither depends on the other or on BPMN. Host the editor, its cascades, and any supplied
content fragments in one interactive render boundary.

The optional [BPMN decision bridge](../src/Bpmn.Dmn/README.md) links a Business Rule Task to a
host-resolved decision through explicitly selected Camunda 7, Zeebe, or host-defined profiles.
The [standard](../src/BpmnEditor.Dmn/README.md) and
[Fluent](../src/FluentUI.BpmnEditor.Dmn/README.md) BPMN controls provide separate pickers and
non-mutating navigation. They do not require a DMN editor or decide where documents live.
The persisted engine reference is not an authoring document ID or storage revision.

An unmodified imported file is returned byte-for-byte; edited source-backed exports retain
untouched XML and unknown vendor content. Unsupported or unsafe edits are refused with
diagnostics instead of being silently dropped. Import does not invent missing element IDs,
diagram coordinates or connections. Inspect interchange diagnostics before using output.

Editor sessions normalize existing, valid fixed-node bounds in every diagram when opened or
reset: Decision 160×60, Input Data 160×50, Business Knowledge Model 160×60, and Knowledge
Source 160×60 diagram units. New Text Annotations start at 160×50 and Decision Services at
520×300; existing annotation/service sizes remain unchanged. Positions, intermediate edge
waypoints, labels, and vendor content are preserved. Affected endpoints reconnect to their
resolved depiction's outline; ambiguous endpoints are retained and reported, not guessed.
Missing or invalid bounds and unresolved/vendor shapes are never synthesized or normalized.

`DmnEditorSession.LoadDiagnostics` records each size change and unresolved geometry/reference
finding, including in read-only sessions. Both editor kits retain these findings alongside
operation diagnostics. The normalized document is the initial undo baseline and is used by
subsequent exports; normalization is not an edit-history entry and does not rerun on rendering
or undo/redo. Original source bytes remain attached for loss-aware exports. Direct
`DmnXmlReader`/`DmnXmlWriter` round-trips do not normalize geometry and remain byte-preserving.

## Canvas editing options and keyboard access

`DmnJointDiagram`, `DmnEditorCanvas`, both kit layouts, and both editor shells accept
component-local `EditingOptions`. No DI configuration is required:

```csharp
var editing = DmnEditingOptions.Default with
{
    GridSize = 10,
    SnapEnabled = true,
    Keyboard = DmnKeyboardOptions.Default with
    {
        MoveStep = 5,
        Bindings = [new("copy", "k", Primary: true), new("next", "ArrowRight")],
    },
};
```

Defaults match BPMN placement: grid size 10, snapping off, collision prevention on,
clearance 0, drop highlighting on. An explicitly supplied legacy `HighlightDropTarget`
parameter overrides the typed highlight option, including an explicit `true`. Immutable
options can be replaced while mounted. Invalid finite/range settings, unknown commands,
duplicate combinations, and host-reserved shortcuts are rejected before JS interop.

`Keyboard.Bindings` replaces the complete default set; an empty immutable array removes
canvas shortcuts. `Enabled = false` disables canvas shortcuts without disabling focused
resize/splitter controls. `Primary` matches Ctrl or Cmd, modifiers match exactly, and
editable controls/IME input retain native behavior. Browser address-bar, tab, reload,
print, save, find, and history shortcuts cannot be captured. Default editing shortcuts
include Ctrl/Cmd+C/X/V/D/Z, Ctrl/Cmd+Shift+Z or Y, F2, Delete, Enter, Space, C to connect,
and Shift+arrows to move. Remapping uses command identities such as `copy`, `rename`,
`moveRight`, `panLeft`, `zoomIn`, `appendDecision`, or `appendKnowledgeSource`.

The canvas exposes localized graphics names and a polite diagram summary. Left/Right
and Home/End reach every depicted shape and connector. Up/Down follow incoming/outgoing
relationships through their connectors in document order; disconnected items retain
linear navigation. Selection and committed edit feedback use polite live regions,
not pointer-preview announcements. Deleting the focused item retains the nearest
remaining roving position; an empty diagram remains keyboard reachable.

## Contextual append tools

Both editor kits show a BPMN-style vertical toolbar beside one selected DRD shape:
`DmnContextualActions` (standard controls) or `FluentDmnContextualActions` (Fluent UI).
`DmnContextualActionsBase` shares behavior in Core. Decisions offer append decision,
input data and knowledge source; input data, knowledge models, knowledge sources and
decision services offer append decision. These use the existing placement, relationship
validation and single-step undo pipeline. Text annotations have no append toolbar.

The separate "+" connection handle still appears on hover or selection and supports
the same connection gestures. Hover alone does not open the append toolbar. Multiple
selection, read-only access and logic drill-down hide it. Its position follows geometry,
pan and zoom without changing DMNDI or taking focus.

Default layouts include these tools. Custom compositions inside `DmnEditorScope` place
their kit's component in `DmnEditorCanvas.ContextualActions`, not `CanvasOverlays`, so
the toolbar and its anchor share the diagram surface's coordinate system:

```razor
<DmnEditorCanvas>
    <ContextualActions>
        <DmnContextualActions />
    </ContextualActions>
</DmnEditorCanvas>
```

Standalone `DmnJointDiagram` keeps append commands in its keyboard/right-click context
menu. Its optional `OnContextualActionsChanged` callback exposes transient placement
and guarded action state for custom host chrome; `AppendAsync(state, kind)` dispatches
an offered action and reports edit outcomes through `OperationCompleted`.

## Host-owned document persistence

`IDmnDocumentHost` is optional: an editor can also use caller-supplied XML and callbacks.
Its `OpenAsync` returns an explicit `Found`, `NotFound`, `Forbidden`, or `Unavailable` outcome.
A found document includes its original bytes and an opaque authoring revision.
`DmnDocumentHosting.OpenAsync` checks the result and copies the bytes.

`SaveAsync` is a conditional write. The host must compare the supplied expected revision
and write atomically. A null expected revision means **create only**; it must not overwrite
an existing document. `Saved` includes the new revision. `Conflict`, `NotFound`, `Forbidden`,
and `Unavailable` are distinct outcomes. `DmnDocumentHosting.SaveAsync` copies the input and
checks the host's response; it does not implement storage or replace the host's atomicity.

Revisions are storage concurrency tokens, not deployed decision versions. Cancellation or
transport failure while a write is in flight can leave its outcome unknown: re-read before
retrying. A confirmed successful write stays successful even if cancellation arrives after
the host commits. No atomic save across a BPMN document and a DMN document is promised. When
a host changes both, save DMN first, then apply and save its BPMN reference, and surface any
partial outcome.

For an asynchronous reload or import, capture `DmnEditorSession.CaptureGuard()` before awaiting
host work and use `TryReset` to atomically replace the source only if that guard is still current.
The host decides whether replacement is permitted in read-only mode; the session preserves its
access mode when reset. Unsaved-change confirmation remains the host's responsibility.

External imports are resolved only through an optional host-supplied `IDmnImportResolver`.
The import's namespace, location, type, and alias are identifiers passed unchanged to the
resolver; the editor never fetches a document-provided URL itself. Resolution distinguishes
unconfigured, missing, ambiguous, forbidden, unavailable, and unsupported imports. A found
document carries a separate opaque host identity, declared model namespace, original bytes,
and optional authoring revision. Its namespace must match the import, and returned bytes are
copied before use. `DmnImportResolution.ReadAsync` also parses those bytes without external
resolution and verifies the actual definitions namespace before returning a model. Unsupported
versions, invalid XML, namespace mismatches, and unresolved host outcomes remain distinct.
Unresolved imports remain visible as incomplete validation rather than being treated as
missing local definitions or silently discarded.

## Expression validation

Implement `IDmnExpressionValidator` to check expression text without evaluating it. The
request contains the unchanged text, its effective language URI, and either
`DmnExpressionKind.Expression` or `DmnExpressionKind.UnaryTests`. Do not add a BPMN `=`
prefix to DMN text.

`DmnExpressionValidation.ValidateAsync` returns `NotChecked` when no validator is supplied.
An adapter can return `Unsupported` with an explanation, or `Valid`/`Invalid` with a profile
identifying its language and dialect. Invalid results include diagnostics; offsets and lengths,
when present, are zero-based UTF-16 code-unit ranges in the original text. Validation errors,
cancellation, and unsupported languages must not be presented as a successful syntax check.

## Offline XML Schema validation

`Dmn16SchemaSet.Create` accepts caller-supplied bytes for `DMN16.xsd`, `DMNDI15.xsd`,
`DC.xsd`, and `DI.xsd`, verifies their pinned formal SHA-256 hashes, and compiles them
without network access. The OMG files are not bundled because redistribution permission
is unclear; obtain them under their applicable terms. The [schema provenance](../schemas/dmn/1.6/README.md)
records their exact versions and hashes.

`DmnXmlSchemaValidation.Validate` accepts the original XML bytes and that precompiled
`XmlSchemaSet`, or another trusted precompiled set containing the DMN 1.6 `definitions`
element and its imports. It does not resolve imports or document-provided schema locations
over the network. The validator prohibits DTDs and external entity resolution, checks the root
namespace, enforces the reader's input-size limit, and returns error and warning locations
without modifying the input. An unrelated or uncompiled schema set is rejected.

`IsSchemaValid` means only that this XML Schema check found no errors. It does not imply
complete semantic/reference validation, validated FEEL syntax, deployability, or runtime
conformance.

`DmnValidationReport` can combine the expected checks and their invariant findings. A known
error makes its `IsValid` false; when no errors are known but any expected check is unchecked,
unsupported, or failed, or no checks were supplied, `IsValid` is null rather than true.
Completed error-free checks may produce true for that configured set of checks, not a claim
of deployability.

## DRD relationship rules

The semantic rules follow DMN 1.6 sections 6.2.2 and 6.3.6 rather than BPMN
connection rules. Requirement arrows point from the required element to the element
that owns the requirement:

| Requirement | Source | Owner / target |
|---|---|---|
| Information | Decision or input data | Decision |
| Knowledge | Business knowledge model or decision service | Decision or business knowledge model |
| Authority | Knowledge source | Decision, business knowledge model, or knowledge source |
| Authority | Decision or input data | Knowledge source |

Associations are separate artifacts owned by definitions; DMN also permits associations
involving other graphical elements. `DmnRelationshipRules` checks endpoint types
and identifies the reference child; callers must separately check identities and geometry.
DMN groups are not supported: an imported `group` is preserved unchanged for export,
reported with warning `DMN_IMPORT_GROUP_UNSUPPORTED`, and its shape is shown as unknown content.
`DmnRequirementGraph` detects cycles in a supplied dependency graph, including
decision-service output and encapsulated decision dependencies. Unresolved imports mean that
the graph may be incomplete and must not be reported as fully checked.

## Playground

Run `playground\Bpmn.Demo` for standard controls or `playground\Bpmn.Fluent.Demo` for Fluent UI.
Both hosts expose `/dmn` and `/dmn/integration`; query parameters do not select a kit.
The linked sample selects a BPMN Business Rule Task and its decision. Open the linked
decision from the BPMN property panel, then edit its table or use the DRD authoring controls.
Both compositions operate in one interactive component.

The sample host stores the decision model only for the lifetime of the page. Save performs a
conditional revision check; Reload explicitly replaces unsaved changes. Opening a `.dmn` file
offers the parsed document for confirmation, and export provides a `.dmn` download after the
loss-aware writer succeeds. The BPMN draft and changes to the demo host do not persist across a
page reload. Read-only mode still allows navigation and export.
