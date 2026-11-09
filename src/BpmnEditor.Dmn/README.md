# Standard HTML BPMN decision integration

This optional package adds a native HTML decision picker and an independent, non-mutating
open action to a BPMN Business Rule Task. DMN documents, authorization, navigation and
persistence remain owned by the host; this package does not execute or deploy decisions.

Register the host's `IBpmnDecisionCatalog`, `IBpmnDecisionResolver` and
`IBpmnDecisionNavigator` implementations, then explicitly select one binding profile:

```csharp
using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;

services.AddBpmnEditorDmn();
services.AddBpmnEditor(options =>
    options.UseDecisionProfile(new ZeebeDecisionBindingAdapter()));
```

Register services before building the service provider and rendering an editor. The keyed
default belongs only to that provider and the standard kit; an explicit host editor override
still wins. Another provider using a decision profile without this integration resolves the
read-only fallback, not the picker. Standard and Fluent integrations can coexist in one provider.

For different profiles in the same service provider, pass a configured `BpmnOptions`
instance to each `BpmnEditor.Options` or `BpmnEditorScope.Options`. This replaces, rather
than merges, the global options; configure any other needed host overrides on that instance.
The standard kit defaults still apply. Configure options before rendering, keep the same
instance unchanged for the editor's lifetime, and recreate the editor to change options.

```csharp
using Hasseware.AspNetCore.Components.Bpmn.Configuration;

var zeebeOptions = new BpmnOptions();
zeebeOptions.UseDecisionProfile(new ZeebeDecisionBindingAdapter());
```

```razor
<BpmnEditor Document="@Document" Options="@ZeebeOptions" />
```

`BpmnDecisionIntegrationScope` may wrap the editor in the same interactive render boundary.
Set `SourceRevision` to the host's opaque **BPMN** revision and update it whenever that
revision changes. The picker cancels and rejects results from stale editor contexts. If
the host has no revision, selection, document and read-only changes are still guarded.
`CatalogRevision` similarly invalidates work when the host's catalog changes. Per-editor
`Catalog`, `Resolver`, and `Navigator` parameters can override the DI services.

```razor
@using Hasseware.AspNetCore.Components.Bpmn
@using Hasseware.AspNetCore.Components.Bpmn.Dmn

<BpmnDecisionIntegrationScope SourceRevision="@BpmnRevision" CatalogRevision="@CatalogRevision">
    <BpmnEditor Document="@Document" />
</BpmnDecisionIntegrationScope>
```

`BindingEditor` accepts a render fragment for a host profile's typed binding draft; its
`BindingChanged` callback must return a binding for the selected profile. Without a custom
editor, Camunda 7 and Zeebe expose their own fields. Existing absent values remain absent;
Zeebe requires a result variable.
The draft editor receives a null `Decision` for manual bindings. When a host adapter does
not supply an extension schema, register at least one descriptor in
`options.Extensions` before calling `UseDecisionProfile`; the existing property-group
seam requires a schema registry even when the adapter owns no schema.
Draft callbacks are valid only for the context supplied to that render; late callbacks
from an older draft, selection, revision, or replaced editor are ignored.
Hosts can localize bridge diagnostics with `Diagnostic.<code>` keys in the
`IStringLocalizer<BpmnDecisionEditorStrings>` registration; absent keys retain the
adapter's diagnostic message.

The host resolver must resolve the **unqualified engine reference**, taking its binding
policy into account. For a catalog selection, the resolved document ID, namespace, and
decision ID must match the selection; a known selected authoring revision must also match.
Manual static references must resolve uniquely before applying.
Manual Camunda 7 JUEL or Zeebe FEEL references can be applied explicitly without a catalog
lookup, with a warning that their source cannot be verified at authoring time. Ambiguous
or unauthorized static references are never applied or opened.
The host navigator receives a guarded request and must check `IsCurrent` after its own
asynchronous work before displaying a document. When `IsBpmnReadOnly` is true, the host
must open a read-only decision view and avoid mutating the DMN document; the package cannot
enforce host behavior. Navigation works in read-only mode; the picker never mutates a
read-only editor. Every accepted binding uses one BPMN undo step.

`BpmnDecisionOpen` can also be placed independently inside a `BpmnEditorScope` with its
explicit `ProfileId`. It does not save either BPMN or DMN. When a host workflow changes
both, save DMN first, then apply and save BPMN, and report partial failures.

## Standard and Fluent parity

Both kits stage a catalog selection before **Apply decision binding**, and offer **Open
linked decision** in read-only mode. An unlinked decision shows a disabled open action
with an explanation. The Standard kit offers separate **Choose decision** and **Edit
decision binding** actions; Fluent combines those workflows under **Choose or edit
decision**. The different opener names describe that intentional layout difference.

Neutral labels and result names come from `IStringLocalizer<BpmnDecisionEditorStrings>`;
the Fluent kit uses its own localizer. Both expose these shared selectors:

- `[data-bpmn-decision-picker]` and `[data-bpmn-decision-open]` scope the controls.
- `[data-decision-action="choose"]`, `"search"`, `"select"`, `"apply"`, `"cancel"`,
  and `"open"` identify common actions. `"edit-binding"` is Standard's separate action.
- `[data-decision-field="current"]`, `"search"`, `"reference"`, `"binding"`, `"version"`,
  `"version-tag"`, `"mapper"`, `"result-variable"`, and `"tenant"` identify applicable
  profile fields; not every field appears in every profile or workflow.
- `[data-decision-results]`, `[data-decision-selected]`, `[data-decision-status]`, and
  `[data-decision-open-status]`
  identify results and operation feedback. Result buttons use `aria-pressed` and include
  the source document, namespace, decision ID, and known authoring revision in their
  localized accessible names.
