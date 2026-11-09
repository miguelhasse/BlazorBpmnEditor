# Bpmn.Demo

Plain HTML playground host: serves `Bpmn.Demo.Client` and the canonical sample documents.
The Fluent UI equivalent is [Bpmn.Fluent.Demo](../Bpmn.Fluent.Demo/README.md).

```shell
dotnet run --project playground/Bpmn.Demo --urls http://localhost:5400
```

Pick a port explicitly. A forgotten host from an earlier run will happily answer on the default one
and serve you a stale build.

Both hosts explicitly enable build-output static web assets, including when launched without a
Development profile. Without that registration, non-published Production runs can render the
header and footer while WebAssembly boot scripts and library assets fail to load. Published
deployments continue to serve their published assets.

## What it contributes

- **The sample corpus**, in `wwwroot/samples/`. Twelve are real exports from real modelling tools —
  they use optional attributes, element orderings and vendor extensions that hand-written test XML
  never does. Two (`vendor-extensions.bpmn`, `global-catalog.bpmn`) are hand-built to pack in the
  interchange constructs the real ones only show one at a time. There is one copy of each: the unit
  tests, the E2E tests and this app all read the same files.
- **The demo styles**, in `wwwroot/css/app.css`. Note `.demo-editor` gets an explicit height — a
  zero-height flex parent is the usual reason a JointJS paper renders but shows nothing.
- **The layout and error UI**, in `Components/`.

## Also the verification surface

This app is what `Bpmn.E2E.Tests` launches, and what the repo's `/verify` skill drives with a
headless browser. The pages themselves live in `Bpmn.Demo.Client`; see that project's README for
what each one is for.

Warnings-as-errors is off for playground projects. Shared defaults live in `Directory.Build.props`.
Both pairs consume [Bpmn.Demo.Shared](../Bpmn.Demo.Shared/README.md) for DMN hosting,
gallery data, templates/configuration and localization. Fluent assets link to these canonical sources.

## Routes and demo features

The host serves these client pages (source: `Bpmn.Demo.Client\Pages`):

| Route | Purpose |
|---|---|
| `/` | Playground home |
| `/editor` | Sample/file editing, properties, template stencil, XML and JSON text export |
| `/dmn` | Standard DMN editing with the same files/settings chrome as `/editor` |
| `/dmn/integration` | BPMN Business Rule Task linking to a DMN decision catalog |
| `/gallery` | Notation review across gallery sheets |
| `/icons` | Shared icon-manifest review |
| `/interchange` | XML canonical/fidelity comparison and loss diagnostics |
| `/live-updates` | Server-Sent Events and revision-aware document changes |
| `/compatibility` | Custom property registry and injection |
| `/feel-authoring` | Managed FEEL editing and authorized sample evaluation in WebAssembly |
| `/feel-authoring-server` | Equivalent FEEL workflow with server interactivity |

Host components additionally provide `/Error` and `/not-found` pages. Application demonstrations
are implemented in the WebAssembly client, not duplicated in those server pages.

`loan-approval.dmn`, `discount.dmn`, `ticket-routing.dmn` and `eligibility.dmn` are the `/dmn` samples;
`eligibility.dmn` and `eligibility-process.bpmn` form the linked DMN/BPMN sample on `/dmn/integration`. The demo's
in-memory host does not change these files or retain edits when the page is reloaded.

On `/editor`, **Open file** is an `InputFile` picker for XML/JSON and creates an import offer before
replacement. **Export XML** requests fidelity XML; **Export JSON** emits the versioned model
format. Both display generated text. The optional properties panel demonstrates undoable property,
extension and template edits. This pair registers `AddBpmnEditor().AddBpmnFeelSharpEditor()`;
the Fluent pair registers its Fluent equivalent. Both clients call `AddDemoBpmnConfiguration()`
for embedded templates and Zeebe/Camunda 7 schemas.

Both hosts expose the same routes. `?plain=` no longer switches kits. Default launch profiles use
ports 63636/63637 for this host and 63638/63639 for Fluent.

See [client setup and workflows](../Bpmn.Demo.Client/README.md) for opt-in details and
[JSON interchange](../../docs/json-interchange.md) for compatibility and source-fidelity limits.

On .NET 11, Visual Studio and VS Code launch Blazor WebAssembly debugging directly: the host no
longer maps `UseWebAssemblyDebugging()`, and launch profiles must not carry `inspectUri`.
`Properties/launchSettings.json` is gitignored, so delete any stale `inspectUri` line from your
local profile. Otherwise the debugger targets `/_framework/debug/ws-proxy`, gets a 500 instead of a
WebSocket upgrade, and the page stays at the header and footer.
