# ![Blazor BPMN Editor](assets/blazor-bpmn-editor-banner.svg)

BPMN 2.0 and DMN 1.6 authoring components for Blazor. Blazor owns the chrome; a TypeScript module
owns the BPMN SVG canvas rendered by JointJS (`@joint/core`, open source only).

Built against two documents in `assets/`: a 1389-line notation and behaviour
[specification](assets/BPMN-2.0-Editor-Specification.md), and the
[implementation plan](assets/BPMN-2.0-Editor-Implementation-Plan.md) that sequences it into
milestones M0–M7.

## License

Repository-owned code is licensed under the [MIT License](LICENSE.txt).
Shipping NuGet packages include `LICENSE.txt`; third-party code, assets and
dependencies retain their own licenses and notices.

In particular, FeelSharp 1.3.0 uses Apache 2.0 **with Commons Clause**.
The MIT license for these editor extensions does not remove FeelSharp's restrictions,
including its restriction on selling the upstream software as defined by that clause.
Review its license before commercial distribution or hosted use. JointJS retains
MPL-2.0, and vendored BPMN icons retain SIL Open Font License 1.1.
Existing third-party license files and attribution remain applicable.

## Packages

| NuGet package | Purpose | BPMN dependency |
| --- | --- | --- |
| [`Hasseware.Bpmn.Model`](src/Bpmn.Model/README.md) | UI-independent BPMN 2.0 document and BPMNDI contracts for .NET 10+ | None |
| [`Hasseware.Bpmn.Simulation`](src/Bpmn.Simulation/README.md) | Deterministic, headless BPMN 2.0 token simulation with journal, replay and scenarios for .NET 10+ | Model only |
| [`Hasseware.AspNetCore.Components.Bpmn`](src/Bpmn/README.md) | Core interchange, validation, session/state, canvas and intrinsic overlays; no Fluent dependency | Model |
| [`Hasseware.AspNetCore.Components.Bpmn.Simulation`](src/Bpmn.Simulation.Blazor/README.md) | Simulation mode for the editor: per-editor engine session, playback, timeline, inspector logic and canvas overlays | Core and Bpmn.Simulation |
| [`Hasseware.AspNetCore.Components.BpmnEditor`](src/BpmnEditor/README.md) | Standard HTML editor composition and chrome, including the simulation panel | Core and the simulation integration |
| [`Hasseware.FluentUI.AspNetCore.Components.BpmnEditor`](src/FluentUI.BpmnEditor/README.md) | Fluent UI v5 editor composition and chrome, including the simulation panel | Core and the simulation integration; also Fluent UI and Icons |
| [`Hasseware.AspNetCore.Components.Dmn`](src/Dmn/README.md) | DMN 1.6 model, XML interchange, validation and shared diagram foundation | None |
| [`Hasseware.AspNetCore.Components.DmnEditor`](src/DmnEditor/README.md) | Standard HTML DMN editor | DMN Core only |
| [`Hasseware.FluentUI.AspNetCore.Components.DmnEditor`](src/FluentUI.DmnEditor/README.md) | Fluent UI DMN editor | DMN Core and Fluent UI |
| [`Hasseware.AspNetCore.Components.Bpmn.Dmn`](src/Bpmn.Dmn/README.md) | Optional BPMN Business Rule Task decision-binding bridge | Core only |
| [`Hasseware.AspNetCore.Components.BpmnEditor.Dmn`](src/BpmnEditor.Dmn/README.md) | Optional standard BPMN decision picker and navigation | Core, standard kit and decision bridge |
| [`Hasseware.FluentUI.AspNetCore.Components.BpmnEditor.Dmn`](src/FluentUI.BpmnEditor.Dmn/README.md) | Optional Fluent BPMN decision picker and navigation | Core, Fluent kit and decision bridge |
| [`Hasseware.AspNetCore.Components.Bpmn.CamundaFeel`](src/Bpmn.CamundaFeel/README.md) | Optional rich FEEL expression editor | Core only |
| [`Hasseware.AspNetCore.Components.Bpmn.FeelSharp`](src/Bpmn.FeelSharp/README.md) | Managed rich FEEL editor and opt-in server evaluation | Core + FeelSharp |
| [`Hasseware.FluentUI.AspNetCore.Components.Bpmn.FeelSharp`](src/FluentUI.Bpmn.FeelSharp/README.md) | Fluent UI rendering of the managed FEEL editor | FeelSharp extension + Fluent UI |
| [`Hasseware.AspNetCore.Components.Bpmn.Tools`](src/Bpmn.Tools/README.md) | Preview: agent tool handlers shared by the WebMCP and MCP packages | Core only |
| [`Hasseware.AspNetCore.Components.Bpmn.WebMcp`](src/Bpmn.WebMcp/README.md) | Preview: offers an open editor to browser agents through WebMCP; read-only unless the host allows editing | Core and Tools |
| [`Hasseware.AspNetCore.Components.Bpmn.Mcp`](src/Bpmn.Mcp/README.md) | Preview: an MCP server over stored documents, read-only unless writing is enabled; plain library | Core, Tools and `ModelContextProtocol` |
| [`Hasseware.AspNetCore.Components.Bpmn.Mcp.AspNetCore`](src/Bpmn.Mcp.AspNetCore/README.md) | Preview: hosts the MCP server over stateless, authenticated streamable HTTP | Mcp and ASP.NET Core |
| [`Hasseware.AspNetCore.Components.Bpmn.Mcp.Tool`](src/Bpmn.Mcp.Tool/README.md) | Preview: the `bpmn-mcp` dotnet tool, serving a folder over MCP and validating `.bpmn` files in CI | Mcp and Storage.FileSystem |
| [`Hasseware.AspNetCore.Components.Bpmn.Storage.ServerSentEvents`](src/Bpmn.Storage.ServerSentEvents/README.md) | Preview: tells editors that their document changed, over Server-Sent Events (server) | Core and ASP.NET Core |
| [`Hasseware.AspNetCore.Components.Bpmn.Storage.ServerSentEvents.Client`](src/Bpmn.Storage.ServerSentEvents.Client/README.md) | Preview: the Server-Sent Events subscriber, for Blazor WebAssembly and any .NET client | Core only |
| [`Hasseware.AspNetCore.Components.Bpmn.Storage.SignalR`](src/Bpmn.Storage.SignalR/README.md) | Preview: the same over a SignalR hub (server) | Core and ASP.NET Core |
| [`Hasseware.AspNetCore.Components.Bpmn.Storage.SignalR.Client`](src/Bpmn.Storage.SignalR.Client/README.md) | Preview: the SignalR subscriber, for Blazor WebAssembly and any .NET client | Core and the SignalR client |
| [`Hasseware.AspNetCore.Components.Bpmn.Storage.AzureBlob`](src/Bpmn.Storage.AzureBlob/README.md) | Preview: a document store over an Azure Blob Storage container | Core and Azure.Storage.Blobs |
| [`Hasseware.AspNetCore.Components.Bpmn.Storage.EfCore`](src/Bpmn.Storage.EfCore/README.md) | Preview: a document store over any Entity Framework Core database | Core and EF Core |
| [`Hasseware.AspNetCore.Components.Bpmn.Storage.FileSystem`](src/Bpmn.Storage.FileSystem/README.md) | Preview: a document store over a folder of files | Core only |
| [`Hasseware.AspNetCore.Components.Bpmn.Storage.Testing`](tests/Bpmn.Storage.Testing/README.md) | Preview: the contract suite every document store must pass; test-only | Core and xUnit v3 |

Editor package consumers need .NET 11, not Node.js. Model-only and simulation consumers need .NET 10 or later.
Register `AddBpmnEditor()` for the standard kit,
`AddFluentBpmnEditor()` for the Fluent kit, or `AddBpmnComponents()` for Core alone. The Fluent host
must also register `AddFluentUIComponents()` itself. Each kit's README lists its stylesheet setup.

```mermaid
flowchart LR
    Standard["BpmnEditor: standard kit"] --> Core["Bpmn: Core"]
    Fluent["FluentUI.BpmnEditor: Fluent kit"] --> Core
    Core --> Model["Bpmn.Model: BPMN and BPMNDI contracts"]
    Simulation["Bpmn.Simulation: headless simulation"] --> Model
    SimulationUi["Bpmn.Simulation.Blazor: simulation mode"] --> Core
    SimulationUi --> Simulation
    Standard --> SimulationUi
    Fluent --> SimulationUi
    Fluent --> FluentUI["Fluent UI + Icons"]
    DmnStandard["DmnEditor: standard DMN kit"] --> DmnCore["Dmn: independent DMN Core"]
    DmnFluent["FluentUI.DmnEditor: Fluent DMN kit"] --> DmnCore
    DmnFluent --> FluentUI
    DecisionBridge["Bpmn.Dmn: optional decision bridge"] --> Core
    StandardDecision["BpmnEditor.Dmn: standard BPMN decision UI"] --> Standard
    StandardDecision --> DecisionBridge
    FluentDecision["FluentUI.BpmnEditor.Dmn: Fluent BPMN decision UI"] --> Fluent
    FluentDecision --> DecisionBridge
    Feel["Bpmn.CamundaFeel: optional rich editor"] --> Core
    FeelSharp["Bpmn.FeelSharp: managed editor and opt-in evaluation"] --> Core
    FluentFeelSharp["FluentUI.Bpmn.FeelSharp: Fluent FEEL editor"] --> FeelSharp
    FluentFeelSharp --> FluentUI
    Tools["Bpmn.Tools: agent tools (preview)"] --> Core
    WebMcp["Bpmn.WebMcp: browser agent tools (preview)"] --> Core
    WebMcp --> Tools
    Mcp["Bpmn.Mcp: MCP server (preview)"] --> Core
    Mcp --> Tools
    FileStore["Bpmn.Storage.FileSystem: file store (preview)"] --> Core
    BlobStore["Bpmn.Storage.AzureBlob: blob store (preview)"] --> Core
    EfStore["Bpmn.Storage.EfCore: database store (preview)"] --> Core
    Sse["Bpmn.Storage.ServerSentEvents (+ .Client): live updates (preview)"] --> Core
    SignalRFeed["Bpmn.Storage.SignalR (+ .Client): live updates (preview)"] --> Core
    McpHttp["Bpmn.Mcp.AspNetCore: HTTP host (preview)"] --> Mcp
    McpTool["Bpmn.Mcp.Tool: bpmn-mcp command (preview)"] --> Mcp
    McpTool --> FileStore
```

The two kits never reference one another. Both can coexist in a host; each composition supplies
its own defaults, with host overrides taking precedence.

## Projects

| Project | What it is |
| --- | --- |
| [`src/Bpmn.Model`](src/Bpmn.Model/README.md) | .NET 10 semantic document, BPMNDI and vendor extension contracts; no UI dependencies |
| [`src/Bpmn.Simulation`](src/Bpmn.Simulation/README.md) | .NET 10 deterministic, headless simulation engine over Bpmn.Model; no UI, JavaScript or workflow-engine dependencies |
| [`src/Bpmn`](src/Bpmn/README.md) | Core interchange, validation, headless editor, canvas and intrinsic overlays; references Model |
| [`src/Bpmn.Simulation.Blazor`](src/Bpmn.Simulation.Blazor/README.md) | `Hasseware.AspNetCore.Components.Bpmn.Simulation`: the simulation controller, view state, overlay projection and the panel base both kits render ([guide](docs/bpmn-simulation-ui.md)) |
| [`src/BpmnEditor`](src/BpmnEditor/README.md) | `Hasseware.AspNetCore.Components.BpmnEditor`: standard HTML composition and chrome; depends on Core and the simulation integration |
| [`src/FluentUI.BpmnEditor`](src/FluentUI.BpmnEditor/README.md) | Fluent UI v5 composition and chrome; independent of Standard |
| [`src/Dmn`](src/Dmn/README.md) | Independent DMN 1.6 model, XML interchange, validation and shared components |
| [`src/DmnEditor`](src/DmnEditor/README.md), [`src/FluentUI.DmnEditor`](src/FluentUI.DmnEditor/README.md) | Standalone standard HTML and Fluent UI DMN editors |
| [`src/Bpmn.Dmn`](src/Bpmn.Dmn/README.md) | Optional headless Business Rule Task decision-binding bridge |
| [`src/BpmnEditor.Dmn`](src/BpmnEditor.Dmn/README.md), [`src/FluentUI.BpmnEditor.Dmn`](src/FluentUI.BpmnEditor.Dmn/README.md) | Optional BPMN decision pickers and navigation for each kit |
| [`src/Bpmn.Scripts`](src/Bpmn.Scripts/README.md) | The TypeScript canvas, bundled by esbuild into the library's static web assets |
| [`src/Bpmn.CamundaFeel`](src/Bpmn.CamundaFeel/README.md) | Optional rich FEEL editor Razor class library |
| [`src/Bpmn.CamundaFeel.Scripts`](src/Bpmn.CamundaFeel.Scripts/README.md) | esbuild bundle of `@bpmn-io/feel-editor` and CodeMirror for the optional package |
| [`src/Bpmn.FeelSharp`](src/Bpmn.FeelSharp/README.md) | Managed highlighting/completion, FeelSharp syntax diagnostics, optional server interpretation |
| [`src/Bpmn.FeelSharp.Scripts`](src/Bpmn.FeelSharp.Scripts/README.md) | Minimal caret/composition DOM bridge; no runtime npm dependencies |
| [`src/FluentUI.Bpmn.FeelSharp`](src/FluentUI.Bpmn.FeelSharp/README.md) | FluentTextArea and Fluent controls sharing FeelSharp language/editor behavior |
| [`src/Bpmn.RulesGenerator`](src/Bpmn.RulesGenerator/README.md) | A Roslyn generator emitting the C# half of the shared connection-rule table |
| [`src/Bpmn.Tools`](src/Bpmn.Tools/README.md) | Preview: the agent tool handlers, results and catalog the WebMCP and MCP surfaces share |
| [`src/Bpmn.WebMcp`](src/Bpmn.WebMcp/README.md) | Preview: the `BpmnWebMcp` component and bridge that register the read-only tools with the browser |
| [`src/Bpmn.WebMcp.Scripts`](src/Bpmn.WebMcp.Scripts) | The small ES module that talks to `document.modelContext`, bundled by esbuild for the package |
| [`src/Bpmn.Mcp`](src/Bpmn.Mcp/README.md) | Preview: the MCP server tools over any `IBpmnDocumentStore`, read-only |
| [`src/Bpmn.Mcp.AspNetCore`](src/Bpmn.Mcp.AspNetCore/README.md) | Preview: `MapBpmnMcp`, the authenticated, stateless HTTP host for the MCP server |
| [`src/Bpmn.Mcp.Tool`](src/Bpmn.Mcp.Tool/README.md) | Preview: the `bpmn-mcp` dotnet tool (`serve` over stdio, `validate` for CI) |
| [`src/Bpmn.Storage.ServerSentEvents`](src/Bpmn.Storage.ServerSentEvents/README.md), [`.Client`](src/Bpmn.Storage.ServerSentEvents.Client/README.md) | Preview: the Server-Sent Events change feed, endpoint and subscriber |
| [`src/Bpmn.Storage.SignalR`](src/Bpmn.Storage.SignalR/README.md), [`.Client`](src/Bpmn.Storage.SignalR.Client/README.md) | Preview: the SignalR change feed, hub and subscriber |
| [`src/Bpmn.Storage.AzureBlob`](src/Bpmn.Storage.AzureBlob/README.md), [`src/Bpmn.Storage.EfCore`](src/Bpmn.Storage.EfCore/README.md) | Preview: the Azure Blob and EF Core document stores ([guide](docs/storage-backends.md)) |
| [`samples`](samples) | Reference ingresses that forward Azure Event Grid blob events, PostgreSQL `NOTIFY` and SQL Server Service Broker or Change Tracking to the change bus, and the [headless simulation console](samples/SimulationConsole/README.md); not packages |
| [`src/Bpmn.Storage.FileSystem`](src/Bpmn.Storage.FileSystem/README.md) | Preview: the folder-backed document store |
| [`tests/Bpmn.Storage.Testing`](tests/Bpmn.Storage.Testing/README.md) | Preview: the store contract suite, as an xUnit base class |
| [`tests/Bpmn.Tests`](tests/Bpmn.Tests/README.md) | Core unit, architecture, serialization and intrinsic component tests |
| [`tests/Bpmn.Simulation.Tests`](tests/Bpmn.Simulation.Tests) | Simulation semantics, determinism, replay, scenarios, limits, concurrency and dependency-boundary tests |
| [`tests/Bpmn.Simulation.Blazor.Tests`](tests/Bpmn.Simulation.Blazor.Tests) | Simulation controller, overlay projection, session isolation, staleness, playback, disposal and package-boundary tests |
| [`tests/Bpmn.Tools.Tests`](tests/Bpmn.Tools.Tests) | Agent tool handler, catalog, diff and untrusted-text tests |
| [`tests/Bpmn.WebMcp.Tests`](tests/Bpmn.WebMcp.Tests) | Session tool host, bridge, tool set and component tests against a fake browser |
| [`tests/Bpmn.Mcp.Tests`](tests/Bpmn.Mcp.Tests) | The MCP tools, reading and writing, through a real client and server, the `bpmn-mcp` command and a stdio child process |
| [`tests/Bpmn.Mcp.AspNetCore.Tests`](tests/Bpmn.Mcp.AspNetCore.Tests) | The HTTP host in-process: authentication, tenants from claims, and what is refused at the door |
| [`tests/Bpmn.Storage.ServerSentEvents.Tests`](tests/Bpmn.Storage.ServerSentEvents.Tests), [`tests/Bpmn.Storage.SignalR.Tests`](tests/Bpmn.Storage.SignalR.Tests) | Each live-update transport against the subscriber and long-session contracts, and its security rules |
| [`tests/Bpmn.Storage.AzureBlob.Tests`](tests/Bpmn.Storage.AzureBlob.Tests), [`tests/Bpmn.Storage.EfCore.Tests`](tests/Bpmn.Storage.EfCore.Tests) | The blob store against a fake with ETag semantics and the EF Core store on SQLite, each against the store contract; Azurite and SQL Server variants run when their connection variables are set |
| [`tests/Bpmn.Samples.Tests`](tests/Bpmn.Samples.Tests) | The two ingress samples: parsing, the webhook's authentication and handshake |
| [`tests/Bpmn.Storage.FileSystem.Tests`](tests/Bpmn.Storage.FileSystem.Tests) | The file store against the store contract, plus links, case, locking and layout |
| [`tests/Bpmn.Editor.Tests`](tests/Bpmn.Editor.Tests) | Standard chrome, property entry, composition and package-boundary tests |
| [`tests/Bpmn.FluentEditor.Tests`](tests/Bpmn.FluentEditor.Tests) | Fluent chrome, package-boundary and shared kit parity tests |
| [`tests/Dmn.Tests`](tests/Dmn.Tests), [`tests/Dmn.Fixtures`](tests/Dmn.Fixtures) | DMN interchange, validation, editing and original fixture corpus |
| [`tests/Dmn.Editor.Tests`](tests/Dmn.Editor.Tests), [`tests/Dmn.FluentEditor.Tests`](tests/Dmn.FluentEditor.Tests) | Standard and Fluent DMN component and kit tests |
| [`tests/Bpmn.Dmn.Tests`](tests/Bpmn.Dmn.Tests), [`tests/BpmnEditor.Dmn.Tests`](tests/BpmnEditor.Dmn.Tests), [`tests/FluentUI.BpmnEditor.Dmn.Tests`](tests/FluentUI.BpmnEditor.Dmn.Tests) | Decision binding, catalog and BPMN picker tests |
| [`tests/Bpmn.E2E.Tests`](tests/Bpmn.E2E.Tests/README.md) | Playwright tests against the running playground |
| [`tests/Bpmn.Benchmarks`](tests/Bpmn.Benchmarks) | BenchmarkDotNet measurements for XML I/O, edits and the accessible graph |
| [`playground/Bpmn.Demo`](playground/Bpmn.Demo/README.md) | Plain HTML host and the canonical sample corpus |
| [`playground/Bpmn.Demo.Client`](playground/Bpmn.Demo.Client/README.md) | Plain HTML WebAssembly review pages |
| [`playground/Bpmn.Fluent.Demo`](playground/Bpmn.Fluent.Demo/README.md), [`Bpmn.Fluent.Demo.Client`](playground/Bpmn.Fluent.Demo.Client/README.md) | Fluent UI host and matching WebAssembly pages |
| [`playground/Bpmn.Demo.Shared`](playground/Bpmn.Demo.Shared/README.md) | Shared document hosting, gallery, templates, configuration and localization |

Shared inputs live at the root: [`rules/`](rules/README.md) holds the declarative connection-rule
table both runtimes read, and the case table both evaluate it against, and [`icons/`](icons/README.md) holds the generated glyph manifest and the
vendored font it derives from.

## Features

- **BPMN notation:** activities, events, gateways, pools/lanes, data references, annotations,
  groups, and sequence/message flows, associations and data associations. Semantic meaning
  and BPMNDI geometry stay separate; imported geometry is not replaced with inferred layout.
- **Editing:** creation, selection, move/resize, reconnect and waypoint editing, clipboard,
  grouped commands and snapshot-based undo/redo. Both gesture and document layers enforce rules.
- **Validation:** document diagnostics, optional host engine profiles and element-template
  constraints; FEEL/JUEL syntax warnings are advisory, not expression execution.
- **Interchange:** BPMN XML with canonical/fidelity export and versioned JSON model interchange;
  unknown vendor extensions remain preserved rather than silently discarded.
- **DMN 1.6:** independent model, source-preserving `.dmn` interchange and standard or Fluent
  authoring; optional BPMN Business Rule Task links. Hosts own persistence, imports and access.
  Decision execution and deployment are outside these packages. See [DMN integration](docs/dmn.md).
- **Properties and templates:** opt-in Camunda 7 and Zeebe schemas/templates, grouped properties,
  template icons, and templated Blazor groups/entries with a plug-in editor registry.
- **FEEL editing:** JavaScript-free standard control, optional Camunda/CodeMirror editor, or
  FeelSharp editor with managed highlighting/completion and minimal DOM interop (no editor plugins).
  A separate Fluent FeelSharp extension supplies Fluent controls in the Fluent demo.
  FeelSharp server evaluation is separately opt-in; editing never evaluates expressions.
- **Simulation mode:** run a diagram step by step in either kit — play, pause, step, step back,
  restart, stop, replay and a keyboard timeline — with tokens, waiting states, decisions and the
  taken path drawn as a visual-only overlay. Gateway branches, user tasks, events and virtual
  time are resolved from an inspector. The document, its geometry and its undo history are never
  touched. See [simulation in the editor](docs/bpmn-simulation-ui.md).
- **Accessibility:** configurable keyboard navigation, accessible graph/names and live summaries,
  associated property errors, and forced-colors support.

## Architecture

Bpmn.Model defines the immutable document contracts; Blazor Core owns edit history, validation
and property UI. See the [model extraction and migration report](docs/bpmn-model.md) for package
boundaries and binary compatibility. Bpmn.Simulation executes those contracts headlessly with
deterministic tokens, a replayable journal and versioned scenarios; see the
[simulation guide](docs/bpmn-simulation.md); the optional Bpmn.Simulation.Blazor layer puts it
in the editor as a Simulation mode ([guide](docs/bpmn-simulation-ui.md)). The TypeScript
canvas owns live SVG rendering and interaction, then sends edit requests back to Blazor.
Shared rule and icon inputs keep both runtimes aligned. The optional FEEL package has its own
interop lifecycle; it does not add a dependency to core-only hosts.

```mermaid
flowchart LR
    Host["Blazor host"] --> Core["Bpmn: canvas and history"]
    Core --> Model["Bpmn.Model: immutable document contracts"]
    Simulation["Bpmn.Simulation: headless token engine"] --> Model
    SimulationUi["Bpmn.Simulation.Blazor: simulation mode"] --> Simulation
    SimulationUi --> Core
    Host --> Standard["BpmnEditor: standard HTML chrome"]
    Standard --> Core
    Standard --> SimulationUi
    Host --> Fluent["FluentUI.BpmnEditor: Fluent UI chrome"]
    Fluent --> Core
    Fluent --> SimulationUi
    Core --> Boundary["BpmnCanvas and event bridge"]
    Boundary <--> Canvas["TypeScript canvas and JointJS SVG"]
    Core --> IO["XML and JSON interchange"]
    Core --> Validation["Document and profile validation"]
    Shared["Shared rule table and icon manifest"] --> Core
    Shared --> Canvas
    Host --> Feel["Optional Bpmn.CamundaFeel editor"]
    Feel --> Core
    Feel --> Rich["Lazy FEEL and CodeMirror module"]
    Host --> ManagedFeel["Optional Bpmn.FeelSharp editor"]
    ManagedFeel --> Core
    ManagedFeel --> Parser["FeelSharp parse-only diagnostics"]
    ManagedFeel --> Dom["Small native-textarea DOM bridge"]
```

![System overview](assets/diagrams/system-overview.svg)

![Project dependencies](assets/diagrams/project-dependencies.svg)

FeelSharp's [interop view](assets/diagrams/feelsharp-interop.mmd) separates managed editor
services from the small DOM bridge and independently registered server evaluation.

Diagram sources and focused views:

| View | Rendered diagram | Mermaid source | Editable drawing |
| --- | --- | --- | --- |
| System overview | [SVG](assets/diagrams/system-overview.svg) | [Source](assets/diagrams/system-overview.mmd) | [Excalidraw](assets/diagrams/system-overview.excalidraw) |
| Project dependencies | [SVG](assets/diagrams/project-dependencies.svg) | [Source](assets/diagrams/project-dependencies.mmd) | [Excalidraw](assets/diagrams/project-dependencies.excalidraw) |
| Headless agent server | [SVG](assets/diagrams/agent-server.svg) | [Source](assets/diagrams/agent-server.mmd) | [Excalidraw](assets/diagrams/agent-server.excalidraw) |
| Editor composition | [SVG](assets/diagrams/editor-composition.svg) | [Source](assets/diagrams/editor-composition.mmd) | [Excalidraw](assets/diagrams/editor-composition.excalidraw) |
| Managed render state | [SVG](assets/diagrams/render-state.svg) | [Source](assets/diagrams/render-state.mmd) | [Excalidraw](assets/diagrams/render-state.excalidraw) |
| Contextual-action anchors | [SVG](assets/diagrams/contextual-actions-anchor.svg) | [Source](assets/diagrams/contextual-actions-anchor.mmd) | [Excalidraw](assets/diagrams/contextual-actions-anchor.excalidraw) |
| Canvas interop | [SVG](assets/diagrams/interop.svg) | [Source](assets/diagrams/interop.mmd) | [Excalidraw](assets/diagrams/interop.excalidraw) |
| Import/export | [SVG](assets/diagrams/import-export.svg) | [Source](assets/diagrams/import-export.mmd) | [Excalidraw](assets/diagrams/import-export.excalidraw) |
| Properties/extensions | [SVG](assets/diagrams/properties-extensions.svg) | [Source](assets/diagrams/properties-extensions.mmd) | [Excalidraw](assets/diagrams/properties-extensions.excalidraw) |
| Editing commands | [SVG](assets/diagrams/editing-commands.svg) | [Source](assets/diagrams/editing-commands.mmd) | [Excalidraw](assets/diagrams/editing-commands.excalidraw) |
| Validation | [SVG](assets/diagrams/validation.svg) | [Source](assets/diagrams/validation.mmd) | [Excalidraw](assets/diagrams/validation.excalidraw) |
| Build pipeline | [SVG](assets/diagrams/build-pipeline.svg) | [Source](assets/diagrams/build-pipeline.mmd) | [Excalidraw](assets/diagrams/build-pipeline.excalidraw) |

Open editable drawings in Excalidraw using **File > Open**, or drag the `.excalidraw` file into its editor.

SVG layouts are hand-authored: edit coordinates and connector paths directly rather than regenerating
them from Mermaid or Excalidraw. Keep the slate background, pastel rounded cards, soft shadows and
colored arrows consistent across views; keep relationships aligned with the companion sources.

## Build and check

Solution builds require .NET 11 and Node.js/npm. Model targets .NET 10 with C# 14 and builds
independently without Node.js. Other C# projects stay at version 15 even when a newer SDK
is installed, so analyzer fixes cannot introduce syntax unsupported by the .NET 11 SDK.
XML documentation output is enabled for C# projects because build-time unused-import
analysis requires it; tests and playground projects remain exempt from missing-comment warnings.
Root `Directory.Build.props` owns shared .NET defaults; folder props scope packaging, testing and
playground policy. Both Roslyn generators retain explicit `netstandard2.0` targets.
JavaScript SDK projects need npm packages: `Bpmn.Scripts` for the canvas,
`Bpmn.CamundaFeel.Scripts` for the optional Camunda editor, and `Bpmn.FeelSharp.Scripts`
for the managed editor's DOM bridge (build-time dependencies only).
Their `.esproj` builds pass the .NET configuration to npm; Debug includes source maps,
Release minifies. Package consumers do not need Node.js/npm.

```shell
cd src\Bpmn.Scripts && npm ci && npm run check && npm run build
cd ..\Bpmn.CamundaFeel.Scripts && npm ci && npm run build
cd ..\Bpmn.FeelSharp.Scripts && npm ci && npm test
cd ..\.. && dotnet build BlazorBpmnEditor.slnx -c Release
& tests\Bpmn.Tests\bin\Release\net11.0\Hasseware.AspNetCore.Components.Bpmn.Tests.exe
& tests\Bpmn.Editor.Tests\bin\Release\net11.0\Hasseware.AspNetCore.Components.BpmnEditor.Tests.exe
& tests\Bpmn.FluentEditor.Tests\bin\Release\net11.0\Hasseware.FluentUI.AspNetCore.Components.BpmnEditor.Tests.exe
& tests\Bpmn.Simulation.Blazor.Tests\bin\Release\net11.0\Hasseware.AspNetCore.Components.Bpmn.Simulation.Tests.exe
dotnet run --project playground/Bpmn.Demo --urls http://localhost:5400
dotnet run --project playground/Bpmn.Fluent.Demo --urls http://localhost:5401
```

The first host uses plain HTML controls; the second uses Fluent UI. Routes match on separate
origins, and `?plain=` cannot switch kits.

The unit suites use xUnit executable runners; `dotnet test` currently reports zero tests.

Zero warnings is the standard under `src/`, where warnings are errors and XML documentation is
required on every public member.

## Native AOT and trimming

Headless model/tools, file storage, SSE, MCP HTTP, SignalR, and JavaScript/Lua parser
paths have executable Native AOT probes with reflection-based JSON disabled.
This is not blanket certification of every UI or integration package. FeelSharp/F#
and Roslyn dependencies expose publishing blockers; Blazor Server itself does not
support Native AOT on .NET 10.

See the [package/feature matrix and verification commands](docs/native-aot.md) for
qualified paths, remaining boundaries, custom-component obligations, and the opt-in
whole-library analyzers. CI publishes and executes the supported probes on Linux.

## Principles the code is held to

**The SVG is a view.** The semantic model and the BPMNDI layout model are the two persisted layers;
the canvas is generated from them and is never the source of truth. Geometry read from a document is
written back exactly, and unknown vendor content round-trips verbatim — see
[`docs/xml-interchange.md`](docs/xml-interchange.md).

**One canvas interop owner.** Within the core package, `BpmnCanvas` is the only type holding a JS object reference, and
`BpmnCanvasEventBridge` the only one with `[JSInvokable]` methods. Architecture tests enforce it by
scanning source, not by convention. The optional FEEL package owns a separate editor module.

**Nothing is invented.** A document that omits geometry gets a diagnostic, not synthesised bounds. A
shape whose `bpmnElement` does not resolve is dropped rather than guessed at. Everything lost or
normalised on the way in or out is reported.

**One source per shared artifact.** The rule table, the icon manifest and the sample corpus each
exist once and are read by both runtimes and by the tests.

**UI kits render; Core bases own behavior.** Standard HTML chrome lives in `BpmnEditor`, independent of Fluent UI.

## Migrating from the single 1.x package

Version 2.0.0 is a source and binary breaking change; Core cannot type-forward moved components
into packages that depend on it. Rebuild consumers against the chosen kit.

| Previous usage | Version 2.0.0 |
| --- | --- |
| Core package supplied `BpmnEditor`, toolbar, panels and property entries | Add the standard editor package; component namespace remains `Hasseware.AspNetCore.Components.Bpmn`. Or choose the Fluent package and `FluentBpmnEditor` / Fluent-prefixed components in `Hasseware.FluentUI.AspNetCore.Components.Bpmn` |
| `AddBpmnComponents()` enabled complete editor chrome | Call `AddBpmnEditor()` or `AddFluentBpmnEditor()`; both include Core services. Core alone remains valid for standalone canvas/headless composition |
| Core brought Fluent UI transitively | Core and Standard no longer depend on Fluent. Fluent hosts explicitly call `AddFluentUIComponents()` and supply any required providers |
| Toolbar/panels/widgets received host-wired state and command parameters | Removed parameters are replaced by session/state cascades and the matching Core bases; use slots or `BpmnOptions.Components.Use<TComponent>` for markup overrides |
| Widgets could render without their editor/canvas parent | Missing required parents now throw `InvalidOperationException`; wrap editor parts in `BpmnEditorScope`, canvas widgets inside its canvas, and property entries in `BpmnPropertyScopeProvider` |
| Named string cascades and `BpmnCanvasContext` | Removed; use typed `BpmnEditorSession`, `BpmnEditorState`, `BpmnCanvasSurface` and `BpmnPropertyScope` |
| All editor CSS came from Core's bundle | Core still auto-loads canvas CSS; add the selected kit's stylesheet links from its README |

Ready-made editor parameters and imperative commands are mostly preserved. Custom standalone
`BpmnCanvas` remains supported. Keep the entire composition in one interactive component;
cascades and fragment slots cannot cross render-mode boundaries.

## Documentation

- [Composing an editor](docs/composing-an-editor.md) — scope/canvas layout, slots, part precedence and parent contracts
- [Writing a UI kit package](docs/writing-a-ui-kit.md) — base classes, kit defaults, property editors and ownership rules
- [Localization](docs/localization.md) — resx/XLIFF workflow, cultures, diagnostics and host localizer factories

- [Simulation in the editor](docs/bpmn-simulation-ui.md) — Simulation mode, controls, overlays, inspector, replay, accessibility and host integration
- [`docs/editing.md`](docs/editing.md) — commands, undo, what is enforced, and who owns the document
- [`docs/validation.md`](docs/validation.md) — document rules, product lint, and schema-validation limits
- [`docs/canvas-navigation.md`](docs/canvas-navigation.md) — pointer, keyboard, touch, alignment guides and accessibility
- [`docs/xml-interchange.md`](docs/xml-interchange.md) — the two export modes and what each preserves
- [`docs/json-interchange.md`](docs/json-interchange.md) — JSON envelope, versioning, limits and XML differences
- [`docs/interchange-spike.md`](docs/interchange-spike.md) — the measurement behind owning XML I/O
- [`.claude/skills/verify/SKILL.md`](.claude/skills/verify/SKILL.md) — how to build, launch and drive the app to observe a change

## Schema References

- [Camunda Element Templates](https://unpkg.com/@camunda/element-templates-json-schema/resources/schema.json)
- [Zeebe Element Templates](https://unpkg.com/@camunda/zeebe-element-templates-json-schema/resources/schema.json)

## Licence

MIT. Glyph path data is derived from [bpmn-font](https://github.com/bpmn-io/bpmn-font) under
OFL-1.1.

## Localization

Core, Standard and Fluent localize UI strings and validation display through `.resx` / XLIFF
catalogs, with satellites for 13 cultures. New translations still contain English until completed.
`BpmnDiagnosticLocalizer` formats display text without changing invariant diagnostic messages.
See [Localization](docs/localization.md) for the dotnet-eng build feed, `UpdateXlf`, culture setup,
resource ownership and replacing `IStringLocalizerFactory`.
