# BPMN decision bridge

`Hasseware.AspNetCore.Components.Bpmn.Dmn` is an opt-in, headless BPMN bridge.
It depends on BPMN Core, not a DMN editor, storage backend, FEEL runtime, or decision engine.
The host owns `.dmn` documents, authoring revisions, access control, and persistence.

## Profiles and atomic editing

Register only profiles the host supports, then select one explicitly:

```csharp
using Hasseware.AspNetCore.Components.Bpmn.Dmn;

var camunda7 = new Camunda7DecisionBindingAdapter();
var zeebe = new ZeebeDecisionBindingAdapter();
var profiles = new BpmnDecisionBindingRegistry()
    .Register(camunda7)
    .Register(zeebe)
    .Register(hostAdapter);
var bindings = new BpmnDecisionBindingService(profiles);
```

Adapters read a `BpmnFlowNode`, create a profile-specific `BpmnDecisionBinding`,
validate it, and emit only extension-value or foreign-attribute setters for that task.
The service checks the adapter's diagnostics and command targets, then wraps those
setters in one `CompoundCommand`. Conflicting job workers, delegates, connectors,
other engine profiles, and duplicate Zeebe called-decision elements are reported,
not removed. Untouched attributes, extension children, and implementation settings
remain intact. A no-op creates no undo entry.

For a headless document, call `Prepare` or `PrepareSelection`, verify that the
history still holds `plan.SourceDocument` by reference, and apply `plan.Command`
only when `plan.Status` is `Ready`. In an editor, use a guard and the session
pipeline instead:

```csharp
using var guard = new BpmnDecisionRequestGuard(session, hostBpmnRevision);
var request = guard.Capture(); // null unless exactly one BPMN element is selected
if (request is not null)
{
    var decision = new BpmnDecisionReference(
        documentId: "opaque-document-id",
        modelNamespace: "https://example.test/decisions",
        decisionId: "shipping",
        displayName: "Shipping",
        authoringRevision: "opaque-dmn-revision");
    var draft = new ZeebeDecisionBinding(ResultVariable: "shippingResult");
    var result = await bindings.ApplySelectionAsync(request, ZeebeDecisionBinding.Id, decision, draft);
    // Handle Invalid, Stale, ReadOnly, Rejected, and NoChange as well as Applied.
}
```

Without a draft, selection retains all current profile fields. A Zeebe task must
have a static result variable, so supply a draft when linking a new blank task.
No authoring document ID, namespace, display name, or storage revision is written
into an engine attribute. A host-specific adapter may define its own encoding.

When a selected binding needs asynchronous catalog authorization, create it once
with the adapter, call `Prepare` once, authorize that exact binding and source,
then call `ApplyPreparedAsync(request, plan)`. It applies the exact prepared
command without re-running a stateful adapter, but still rejects a changed
document, selection or read-only context. The caller must enforce the selected
profile, a static reference, unique authorized resolution and source identity.
Use the original authorization request for the final call; recapturing after a
host revision changes would discard the original request's stale-state guard.

Camunda 7 writes `camunda:decisionRef`, `decisionRefBinding`,
`decisionRefVersion`, `decisionRefVersionTag`, `mapDecisionResult`,
`resultVariable`, and `decisionRefTenantId`. Absent binding and result mapper mean
`latest` and `resultList`; result-variable output is optional. Version binding
requires a positive numeric version or JUEL expression; version-tag binding
requires a tag. Decision reference, version, tag, and tenant permit JUEL. The
reserved result variable `decisionResult` is rejected.

Zeebe writes `zeebe:calledDecision` attributes `decisionId`, `resultVariable`,
`bindingType`, and `versionTag`. Absent binding means `latest`; supported
policies are `latest`, `deployment`, and `versionTag`. The decision ID and
version tag accept FEEL expressions prefixed with `=`; the required result
variable is static. Numeric Camunda 7 version binding is not a Zeebe version
tag. Inactive version qualifiers are preserved and reported as warnings.
Both adapters optionally accept an `IBpmnExpressionValidator`; without one,
expression text is preserved but its full syntax is not checked or executed.

## Catalog and read-only navigation

Implement `IBpmnDecisionCatalog` and `IBpmnDecisionResolver` for the host's
authorized catalog. Resolutions explicitly distinguish `Found`, `Missing`,
`Ambiguous`, `Forbidden`, and `Unavailable`; ambiguous matches are never reduced
to the first item. `BpmnDecisionCatalogIndex` is a convenience index over an
already-authorized snapshot, not an authorization service or a document store.
It refuses to guess the value of dynamic engine expressions.

Use `BpmnDecisionCatalogAccess` with a captured request for asynchronous searches
and resolution. Its result becomes inaccessible as soon as the captured document,
selection, read-only state, or host revision changes. Call `guard.SetSourceRevision`
for host BPMN revision changes and `guard.Invalidate()` for other catalog or DMN
source changes. Dispose the guard when the editor is disposed. A change away and
back still invalidates outstanding work.

`BpmnDecisionNavigationService.OpenAsync` resolves a unique source and invokes the
host's `IBpmnDecisionNavigator` without a BPMN edit. It works in read-only mode,
independently of `BpmnPropertyAction`. The navigator must check
`BpmnDecisionNavigationRequest.IsCurrent` after its own asynchronous work before
showing a result. Honor cancellation and host authorization.

Host-managed DMN saving is separate from this bridge. Conditional saves belong to
the host's DMN document API. For workflows changing both artifacts, save the DMN
document first, then apply and save the BPMN reference; report partial failures.
No cross-document transaction, deployment, or decision execution is implied.

## Property group seam

`options.UseDecisionProfile(adapter)` opts one selected profile into the Core
schema builder and property providers. Use this registration rather than adding
the decision builder alone: Core runs builders independently, so a root claim
does not suppress groups another builder produced. The bridge wraps registered
generic schema builders and reconciles remaining groups after the raw provider.
If a panel replaces its provider list, include `BpmnDecisionPropertiesProvider`
after the schema and raw providers.

The group exposes a keyed
`BpmnDecisionPropertyGroupBuilder.PickerEditorKey` entry, profile ID in its
binding parameters, and a read-only summary of engine-specific fields. Generic
schema duplicates are reconciled without removing unrelated fields. Unknown
attributes and children on a claimed Zeebe called-decision root remain visible
as editable raw values; conflicting duplicate roots remain available for repair.
Template-owned fields stay with the template. The fallback picker is read-only.
Native kits may register a keyed component and invoke the guarded service above;
its ordinary property callback is not the binding pipeline. Configure distinct
option sets when hosts need different explicit profile choices. The host's label
provider receives `dmn:`-prefixed label keys.

Core currently invokes extension group builders only when at least one schema is
registered. A custom adapter without `ExtensionSchema` therefore needs a
separately registered descriptor to use this optional property seam; its
headless binding and catalog APIs have no such requirement.
