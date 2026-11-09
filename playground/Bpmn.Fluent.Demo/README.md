# Bpmn.Fluent.Demo

The Fluent UI playground host serves `Bpmn.Fluent.Demo.Client` and the interactive-server
FEEL authoring page. The original `Bpmn.Demo` host remains the plain HTML playground.

```shell
dotnet run --project playground\Bpmn.Fluent.Demo --urls http://localhost:63639
```

Pick a port explicitly. A forgotten host from an earlier run will happily answer on the default one
and serve you a stale build.

The host explicitly enables build-output static web assets outside Development too, so launching
without a Development profile still loads the WebAssembly pages rather than only the server-rendered
header and footer. Published deployments continue to serve their published assets.

## What it contributes

- **The sample corpus**, linked from `..\Bpmn.Demo\wwwroot\samples\`. Twelve are real exports from real modelling tools —
  they use optional attributes, element orderings and vendor extensions that hand-written test XML
  never does. Two (`vendor-extensions.bpmn`, `global-catalog.bpmn`) are hand-built to pack in the
  interchange constructs the real ones only show one at a time. There is one copy of each: the unit
  tests, the E2E tests and this app all read the same files.
- **The demo styles**, linked from `..\Bpmn.Demo\wwwroot\css\app.css`. Note `.demo-editor` gets an explicit height — a
  zero-height flex parent is the usual reason a JointJS paper renders but shows nothing.
- **The layout and error UI**, in `Components/`.
- Linked assets declare their canonical `ContentRoot` as well as `Link`, so development
  manifests resolve physical files without copying the sample corpus into this project.
- `wwwroot\css\fluent-demo.css` keeps Fluent UI 5.1's inert navigation fallback out of the
  accessibility tree; each real anchor-button host supplies a localized link name.

## Also the verification surface

This app is what `Bpmn.E2E.Tests` launches, and what the repo's `/verify` skill drives with a
headless browser. The pages themselves live in `Bpmn.Fluent.Demo.Client`; see that project's README for
what each one is for.

Warnings-as-errors is off for the playground projects, to keep FluentUI's analyzer noise out of the
build. Shared DMN hosting and localization come from `Bpmn.Demo.Shared`; neither runnable
demo pair references the other.

## Routes and demo features

The host serves these client pages (source: `Bpmn.Fluent.Demo.Client\Pages`):

| Route | Purpose |
|---|---|
| `/` | Playground home |
| `/editor` | Sample/file editing, properties, template stencil, XML and JSON text export |
| `/dmn` | Fluent DMN editing with the same files/settings chrome as `/editor` |
| `/dmn/integration` | BPMN Business Rule Task linking to a DMN decision catalog |
| `/feel-authoring` | Fluent FEEL editor and workspace in WebAssembly |
| `/feel-authoring-server` | Same Fluent FEEL authoring in an interactive-server scope |
| `/live-updates` | Server-Sent Events, document revisions and reconnect behavior |
| `/compatibility` | Custom property-editor registration in the Fluent kit |
| `/gallery` | Notation review across gallery sheets |
| `/icons` | Shared icon-manifest review |
| `/interchange` | XML canonical/fidelity comparison and loss diagnostics |

Host components additionally provide `/Error` and `/not-found` pages. Application demonstrations
are implemented in the WebAssembly client, not duplicated in those server pages.

Routes match the plain host on a separate origin; query strings cannot select another UI kit.
Launch profiles use HTTPS 63638 and HTTP 63639.

`loan-approval.dmn`, `discount.dmn`, `ticket-routing.dmn` and `eligibility.dmn` are the `/dmn` samples;
`eligibility.dmn` and `eligibility-process.bpmn` form the linked DMN/BPMN sample on `/dmn/integration`. The demo's
in-memory host does not change these files or retain edits when the page is reloaded.

On `/editor`, **Open file** is a `FluentInputFile` picker for XML/JSON and creates an import offer before
replacement. **Export XML** requests fidelity XML; **Export JSON** emits the versioned model
format. Both display generated text. The optional properties panel demonstrates undoable property,
extension and template edits. The Fluent client and server register `AddFluentBpmnFeelSharpEditor()` and embedded
element templates, plus Zeebe/Camunda 7 extension schemas.

See [client setup and workflows](../Bpmn.Fluent.Demo.Client/README.md) for opt-in details and
[JSON interchange](../../docs/json-interchange.md) for compatibility and source-fidelity limits.

On .NET 11, Visual Studio and VS Code launch Blazor WebAssembly debugging directly: the host no
longer maps `UseWebAssemblyDebugging()`, and launch profiles must not carry `inspectUri`.
`Properties/launchSettings.json` is gitignored, so delete any stale `inspectUri` line from your
local profile. Otherwise the debugger targets `/_framework/debug/ws-proxy`, gets a 500 instead of a
WebSocket upgrade, and the page stays at the header and footer.
