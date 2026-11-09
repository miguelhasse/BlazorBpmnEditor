# Fluent BPMN decision integration

Optional Fluent UI 5.0.1 decision picker and non-mutating navigation for BPMN Business
Rule Tasks. The host owns DMN documents, authorization, revisions, persistence, and the view
opened by navigation. This package neither executes nor deploys decisions and does not depend
on a particular DMN editor.

## Registration

Register Fluent UI, the Fluent BPMN kit, the bridge profile, and this optional integration
before rendering an editor:

```csharp
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;
using Microsoft.FluentUI.AspNetCore.Components;

var adapter = new ZeebeDecisionBindingAdapter();
builder.Services.AddFluentUIComponents();
builder.Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(adapter));
builder.Services.AddFluentBpmnDecisionIntegration();
```

Choose **one explicit profile** per BPMN options set: `Camunda7DecisionBindingAdapter`,
`ZeebeDecisionBindingAdapter`, or a host adapter implementing `IBpmnDecisionBindingAdapter`.
For an adapter without an extension schema, register an extension schema before
`UseDecisionProfile`. The application provides its normal Fluent providers and kit stylesheet.
Link this package's stylesheet after the kit stylesheet for Fluent-token field styling:

```html
<link rel="stylesheet" href="_content/Hasseware.FluentUI.AspNetCore.Components.BpmnEditor.Dmn/css/FluentBpmnEditor.Dmn.css" />
```

`AddFluentBpmnDecisionIntegration` registers a keyed **Fluent kit** default only in that
service provider. It does not replace a host's explicitly keyed editor or change the standard
kit. Another provider using a decision profile without this integration resolves the read-only
fallback, not the picker. Standard and Fluent integrations can coexist in one provider.
Register at startup before building the provider and creating editor sessions.

## Per-editor host context

Optionally cascade one `FluentBpmnDecisionContext` around the editor in the same interactive
component and render-mode boundary to supply per-editor services or revisions:

```razor
@using Hasseware.FluentUI.AspNetCore.Components.Bpmn
@using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn

<CascadingValue Value="@DecisionContext">
    <FluentBpmnEditor Document="@Document" OnDocumentChanged="@DocumentChanged" />
</CascadingValue>
```

The containing component's `.razor.cs` supplies the context using the host's implementations:

```csharp
// Use the host's catalog, resolver, and navigator instances.
private FluentBpmnDecisionContext CreateDecisionContext() => new()
{
    Catalog = Catalog,
    Resolver = Resolver,
    Navigator = Navigator,
    BpmnRevision = BpmnRevision,
    CatalogRevision = CatalogRevision,
};
```

The adapter selected by `UseDecisionProfile` comes from each editor session's effective BPMN
options. No second profile registry or global lookup is used. To use different profiles in the
same application, supply a stable, separately configured `BpmnOptions` instance to each editor:

```csharp
private readonly BpmnOptions zeebeOptions =
    new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter());
```

```razor
<FluentBpmnEditor Options="@zeebeOptions" Document="@Document" OnDocumentChanged="@DocumentChanged" />
```

Add `using Hasseware.AspNetCore.Components.Bpmn.Configuration` for `BpmnOptions`. Per-editor
options replace the globally registered BPMN options rather than merging their customizations;
configure those customizations again on the per-editor instance. Configure it before rendering,
keep the same instance unchanged for the editor lifetime, and recreate the editor to change
options. An open request for a different profile is unavailable.

`Catalog`, `Resolver`, and `Navigator` fall back to their respective DI registrations when
not supplied by the context. Catalog and resolver are required for searching and resolving
static references; navigator is needed only for opening. Without them, the picker reports
unavailable but can still author validated dynamic references. No service, profile, or
revision is invented. Register a service that denies access when a host needs to override a
DI fallback with a restricted per-editor policy.

Replace the cascaded context when `BpmnRevision` changes. It is the opaque **BPMN source**
revision, not a DMN authoring or engine-deployment version. Change `CatalogRevision` when
catalog contents, authorization, or host draft-editor behavior changes. Null revisions are
allowed but cannot detect host-side changes not represented by the BPMN document, selection,
or read-only state. Pending requests are cancelled, and their guarded results are rejected,
when context changes or the component is disposed. Host implementations should honor the
cancellation token even though stale results are discarded if they do not.

## Selection, drafts, and navigation

The standard kit offers separate **Choose decision** and **Edit decision binding** actions.
Fluent combines both into **Choose or edit decision**, showing the search and draft fields
together. In either kit, choosing a catalog result stages it without editing BPMN; **Apply
decision binding** performs the validated edit. Editing the Fluent reference manually clears
the staged choice.

The picker searches authorized catalog entries and displays their document ID, model namespace,
decision ID, and authoring revision independently. Before applying a selection, it resolves the
adapter's **unqualified persisted engine reference**, with the complete typed binding. The host
resolver must return exactly the selected source; missing, ambiguous, forbidden, unavailable,
changed identity, or a missing/changed resolved revision when the selection has an authoring
revision blocks the edit. Manual static
references also require a unique authorized resolution. Explicit dynamic JUEL/FEEL references
can be authored without resolving a source and are labeled as unresolved.

Built-in fields retain all existing profile values; absent engine defaults stay absent.
Camunda 7 supports binding, version, version tag, result mapping and variable, tenant, and
expression fields. Zeebe supports decision ID, binding, version tag, and its **required** result
variable. Unknown imported binding and mapper values remain visible and are not overwritten
until the user explicitly selects a valid value. Conflicting implementations are reported,
not overwritten. Successful changes use the bridge's guarded compound command and create one
BPMN undo step.

For a host profile, or to override built-in fields, set `CustomDraftEditor` to a
`RenderFragment<FluentBpmnDecisionDraftContext>`. The fragment receives the adapter's typed
draft, currently staged `Decision` (null for a manual binding), and a revocable request.
Return a replacement of the same profile via `OnChanged`; after
asynchronous work check `Request.IsCurrent` first. The adapter owns reading, validation and
writing its fields. Without a custom fragment no host values are supplied or defaulted:
validation errors remain visible.

The picker includes an independent `FluentBpmnDecisionOpen` component. It also works alone
inside a `BpmnEditorScope` with DI-registered or cascaded services, `Lookup`, and optional
`TargetElementId`. It resolves a unique authorized source and invokes the host's
`IBpmnDecisionNavigator` without a BPMN edit, including when BPMN is read-only. The navigator
must honor cancellation and check `BpmnDecisionNavigationRequest.IsCurrent` after its own
asynchronous work before displaying anything.

UI messages use `IStringLocalizer<FluentBpmnDecisionStrings>` with neutral resources;
hosts can provide translations, including `Diagnostic.{code}` for profile diagnostics.
Unknown diagnostic keys fall back to the adapter's message.

Fluent UI 5.0.1 does not expose validation attributes from a custom-element host on its focused
shadow input. Therefore, built-in binding fields and the read-only current value use native
inputs and selects styled with Fluent design tokens; buttons and the search field remain Fluent
components. Required state, invalid state, and associated diagnostics are exposed on the
focusable controls, and the validation summary is a live alert. Host-provided draft editors
remain responsible for their own accessibility.

The isolated Chromium suite checks the real accessibility tree, keyboard selection, and
read-only navigation. Chromium is required; failures are not skipped:

```powershell
dotnet build tests\FluentUI.BpmnEditor.Dmn.Tests\Browser -c Release
pwsh tests\FluentUI.BpmnEditor.Dmn.Tests\Browser\bin\Release\net11.0\playwright.ps1 install chromium
dotnet run --project tests\FluentUI.BpmnEditor.Dmn.Tests\Browser -c Release --no-build
```

For browser tests, the picker and navigation roots use `[data-bpmn-decision-picker]` and
`[data-bpmn-decision-open]`; actions, fields, results, selection, and status use the shared
`data-decision-*` attributes. Built-in binding selectors identify the focusable native inputs
and selects directly. Search remains a Fluent custom element, so use a shadow-piercing selector
such as `[data-decision-field="search"] input` for its editable control.

No cross-document transaction is
promised: when changing both documents, save DMN first, then apply/save BPMN and report partial
failures.
