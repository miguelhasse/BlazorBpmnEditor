# Bpmn.E2E.Tests

Browser tests that drive the real playground application with Playwright.

From the repository root, build first so the Playwright install script exists, then install
Chromium and run the executable test project:

```powershell
dotnet build tests\Bpmn.E2E.Tests
pwsh tests\Bpmn.E2E.Tests\bin\Debug\net11.0\playwright.ps1 install chromium
dotnet run --project tests\Bpmn.E2E.Tests
```

Browser installation is needed once per Playwright version. On hosts needing browser system
packages, use Playwright's `install --with-deps` option. Unit-only runs need neither the demo nor
Playwright; see [Bpmn.Tests](../Bpmn.Tests/README.md).

The repository selects Microsoft.Testing.Platform through `global.json`. Select this project
explicitly when using `dotnet test`, rather than relying on a positional project argument:

```powershell
dotnet test --project tests\Bpmn.E2E.Tests\Hasseware.AspNetCore.Components.Bpmn.E2E.Tests.csproj -c Release --no-build
```

Visual Studio Test Explorer uses the project's xUnit adapter and the same demo fixture. To
reproduce that adapter path outside the IDE after a matching build and Chromium installation:

```powershell
dotnet vstest tests\Bpmn.E2E.Tests\bin\Debug\net11.0\Hasseware.AspNetCore.Components.Bpmn.E2E.Tests.dll /TestCaseFilter:"FullyQualifiedName~FirstPoolAndLaneWrapContentWithoutMovingIt"
```

Run the same focused regression through Microsoft.Testing.Platform with
`--filter-method '*FirstPoolAndLaneWrapContentWithoutMovingIt'`. The cases cover both kits,
keyboard and drag creation, prototype-like Process IDs, and virtualized offscreen labels.
Pool creation must measure those labels without moving existing shapes or permanently
disabling virtualization. Failed enclosure assertions report complete label and Pool rectangles.

To exercise fully linked WebAssembly output instead of development build output, publish the
playground hosts with `-c Release -p:TrimMode=full`, then set `BPMN_E2E_PUBLISHED_DIRECTORY`
to the plain publish directory and `BPMN_E2E_FLUENT_PUBLISHED_DIRECTORY` to the Fluent publish
directory before running the Release test executable. The fixture launches `Bpmn.Demo.dll`
and `Bpmn.Fluent.Demo.dll` from their corresponding directories
in Production, serves its published assets, and owns the process lifetime as usual. An invalid
directory fails explicitly; it never falls back to development output.

To check non-published startup without a Development profile, run the focused startup cases:

```powershell
$env:BPMN_E2E_ENVIRONMENT = "Production"
dotnet run --project tests\Bpmn.E2E.Tests -- -class "*DemoStartupTests"
Remove-Item Env:\BPMN_E2E_ENVIRONMENT
```

`BPMN_E2E_ENVIRONMENT` overrides the build-output hosts' default Development environment; published
hosts always use Production. Startup cases require visible home content and rendered BPMN/DMN
elements in both kits, not merely a successful response containing the server-rendered shell.

## Why these are separate from the unit tests

The canvas only exists once the WebAssembly client has booted and imported the real static web
assets. `DemoAppFixture` therefore launches both playground hosts as **separate processes on
free ports** and polls until each answers, rather than hosting them in-process — starting them any other
way would skip the part these tests are here to check.

It also means assertions about a real `dia.Paper` belong here. JointJS's ESM circular imports break
paper construction under Vite's SSR transform, so the Vitest suite in `src/Bpmn.Scripts/test` keeps
to pure logic and everything paper-dependent lands in this project.

## What is covered

| File | What it drives |
|---|---|
| `DemoStartupTests.cs` | Both hosts' WebAssembly home, BPMN and DMN content, essential boot assets, and absence of startup exceptions |
| `CanvasSmokeTests.cs` | Navigate to `/editor`, pick a sample, assert the paper exists with the expected cell count, exercise zoom and fit, and require zero `console.error` |
| `RenderDiagnosticsTests.cs` | The import-diagnostic surface for documents that do not read cleanly |
| `GalleryTests.cs` | Spec-valid event cells, real Boundary hosts and Event Sub-Process starts, both Pool orientations, unique accessible items and repeated sheet switching without rendering errors |
| `FeelAuthoringTests.cs` | Both hosts' page controls and editor kits on WebAssembly and Server routes, evaluation authorization, reset/read-only, transactional workspace actions and small-viewport scrolling |
| `DmnDemoTests.cs` | Standard and Fluent DMN import/export, stale import offers, table and DRD editing, scoped keyboard history, host save, and read-only BPMN decision navigation |
| `CompatibilityTests.cs` | Custom editor registration, registry merging, reflected parameters, dependency injection, callbacks and read-only state through both UI kits |
| `Fixtures/DemoAppFixture.cs` | Process lifecycle: free port, launch, poll until ready, kill on dispose |

## Gotchas

JointJS redraws asynchronously. After cancelling a gesture, wait for each affected cell's
original SVG transform before reading its bounding box; a restored connector path does not
guarantee that its attached Annotation has redrawn in the same frame.

Group selection uses one stroke outline and no mask highlight. Its transparent interior stays
click-through; the border tolerance band remains selectable and exposes resize handles.

A demo host left running from an earlier session holds `bin/` locks and the next build fails with
MSB3027. Stop only the specific host process you started before rebuilding; do not terminate unrelated
`dotnet` processes on a shared machine. The repo's `/verify` skill documents the
same recipe for manual runs.

`DemoAppFixture` launches with `--no-build` and explicitly matches the test assembly
configuration (Debug or Release). The test project has build-only references to both demos, so
normal `dotnet run` builds both pairs in that configuration. When invoking a built runner directly,
rebuild first or you can still test stale output. The TypeScript bundle is worse: there is
one copy of it, and its build mode is whichever configuration was built **last**, not which host is
running. A few tests need the Debug-only `__moveElement` hook and skip with a stated reason when the
loaded bundle is a Release build, rather than passing without asserting anything.

## Editing and host integration coverage

Beyond smoke rendering, the suite includes:

| Tests | Behavior |
|---|---|
| `ImportTests` | Offer without replacement, cancel, accept, parse failures and document counts |
| `PropertyPanelTests` | Selection metadata, label/documentation edits, atomic bulk undo and preserved extension edits |
| `TemplatePanelTests` | Template stencil creation, applying, editing, undo, unlink/remove and export |
| `EditingTests`, `ClipboardAndResizeTests`, `ConnectorEditTests` | Command-backed canvas interactions |
| `RoutingTests`, `CanvasNavigationTests`, `KeyboardNavigationTests` | Real-paper geometry and navigation |
| `DiagramNavigationTests`, `ReferenceBrowserTests` | Cross-diagram and reference navigation |
| `ValidationTests`, `ExecutionOverlayTests` | Findings and non-editing runtime overlays |

Diagram navigation coverage includes picker changes synthesizing a root-to-selected host breadcrumb,
retaining clickable ancestor steps, and hiding the breadcrumb when only the root remains.

`DemoAppFixture` shares one process per demo host across test classes, protected by a gate and reference count;
individual tests own their browser pages. The last fixture user disposes both processes. This avoids
starting a host per parallel class while preserving document isolation in the browser.

## Both kits

Both hosts expose `/editor`; the origin determines the kit. Query parameters cannot switch kits.
Shared test classes are
non-sealed and navigate with `app.Url(this)` (`KitRoute`); `PlainKitTests.cs` holds `PlainXxxTests`
subclasses that inherit every test and run it against the plain host. Locators that cross kits use
roles and accessible names (`KitRoute.Textbox`, `PickAsync`, `ShortcutDialog`) rather than kit
markup. `GalleryTests`, `TemplatePanelTests` and the geometry suites run on one kit (Fluent, or
Plain for the template chooser). Viewport-sensitive tests set their own size: the canvas only
renders what is on screen, so a default 1280x720 page can leave a target off-canvas.

To focus a runner invocation, for example:

```powershell
dotnet run --project tests\Bpmn.E2E.Tests -- -class "*TemplatePanelTests"
```

JSON serializer unit coverage is in `Bpmn.Tests\Serialization\BpmnJsonTests.cs`; the import
browser tests should not be read as a claim that every JSON failure case has browser coverage.

On CPU/memory-constrained machines, bound browser concurrency without filtering tests. For example,
after a full Release build, run the built xUnit executable directly:

```powershell
.\tests\Bpmn.E2E.Tests\bin\Release\net11.0\Hasseware.AspNetCore.Components.Bpmn.E2E.Tests.exe -maxThreads 4 -noColor
```

This still runs the complete suite against both kits. Excessive parallel Chromium instances can
starve initial WebAssembly/sample loading and trigger startup timeouts unrelated to editor state.
The six Release-only move-hook skips remain expected; no additional skips are introduced by this limit.

The fixture continuously drains redirected host output and retains a bounded stderr startup tail.
An undrained redirected console can block host logging once its pipe fills, stalling requests
and causing misleading initial-page timeouts during long browser runs.
