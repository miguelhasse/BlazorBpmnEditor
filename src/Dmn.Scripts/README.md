# DMN browser assets

`Hasseware.AspNetCore.Components.Dmn.Scripts` owns all authored DMN TypeScript
under `src`. `index.ts` exports the Blazor initializer, the JointJS DRD
lifecycle (`mountDmnJointDiagram`, `updateDmnJointDiagram`,
`focusDmnJointDiagram`, `executeDmnViewportCommand`, `disposeDmnJointDiagram`)
and the shared-rule evaluator. It does not depend on BPMN scripts, BPMN
packages or a UI kit: the module layout deliberately mirrors
`src\Bpmn.Scripts\src` so both canvases look and behave alike, but the code is
copied and adapted, never imported.

## Module layout

| Folder | Responsibility |
|---|---|
| `canvas` | `instance.ts` owns one mounted canvas (paper, controllers, disposal); `handle.ts` maps Blazor hosts to instances so several canvases stay isolated; `context.ts` is the state shared by controllers. |
| `graph` | `paper-host.ts` creates the JointJS paper with BPMN's default grid (`DEFAULT_GRID`: a visible 10-unit dot grid in `--dmn-grid-color`, with grid snapping off, so moves snap only to alignment guides); `projection.ts` turns the Blazor view into keyed cell specs; `document-renderer.ts` reconciles them by key and signature so unchanged cells (and their SVG elements) are never touched. |
| `shapes` | Custom JointJS shapes for Decision, Input Data, BKM, Knowledge Source, Decision Service (with divider) and Text Annotation; requirement/association links; visual constants matching BPMN weights. |
| `icons` | `registry.ts` bundles `icons\dmn-icons.json` (logic glyphs, drill-down glyph). |
| `labels`, `markers` | Font metrics, word-wrap and label layout; requirement arrow/circle markers. |
| `editing` | Interaction and navigation controllers, selection view, handles and hover connect affordances, provisional previews, rubber band, label editor, context menu and stencil drag/drop. |
| `snapping` | Snap controller, alignment calculation and guide layer. |
| `viewport` | Zoom/pan/fit (`viewport.ts`) and wheel, pan and pinch gestures (`gestures.ts`). |
| `routing` | Straight requirement routing that keeps explicit waypoints. |
| `rules` | Shared JSON relationship rules evaluator (`dmn-relationship-rules.ts`). |
| `input`, `a11y`, `interop` | Keyboard shortcuts and history scopes; roving tab stops; Blazor contracts, event bridge and the native confirmation dialog helper. |

The canvas has no internal toolbar. Editor chrome issues viewport commands
through `DmnJointDiagram.ZoomInAsync`/`ZoomOutAsync`/`ResetZoomAsync`/
`FitToContentAsync`, and the canvas reports zoom changes and drill-down
requests back through `DmnJointDiagramEventBridge`. During gestures the canvas
draws provisional geometry; Blazor's authoritative projection then replaces it,
and an equal projection leaves the DOM untouched.

Cell specs carry localized accessible names, so geometry previews do not
relabel the graph and views mounted by culling already have their names.

## Development and CI

Use Node.js 22 (22.22.2 or newer in the 22.x line), npm, and the repository's
.NET 11 SDK. From the repository root:

```powershell
npm ci --prefix src\Dmn.Scripts
npm run check --prefix src\Dmn.Scripts
```

`npm run icons:generate` regenerates `icons\dmn-icons.json` from the pinned
SVG source and original glyphs, using the BPMN manifest schema. See the
[shared icon docs](../../icons/README.md#dmn-icon-manifest) for attribution.
`check` verifies the generated manifest, type-checks, runs type-aware ESLint,
compiles the initializer, and runs the Vitest unit tests under `test`
(Vitest: blazor events, shared-rule parity, word wrap, document-renderer
reconciliation, previews, alignment and the icon registry),
mirroring `src\Bpmn.Scripts`. For Chromium coverage, install the Playwright browser
and Linux dependencies as needed, then run:

```powershell
npx --prefix src\Dmn.Scripts playwright install chromium --with-deps
npm run test:browser --prefix src\Dmn.Scripts
```

The browser suite (`tests\Dmn.Tests\Diagram\DmnDiagramBrowser.test.mjs`) checks
full-canvas gestures, cell identity across authoritative updates, hover connect
affordances, wheel zoom and fit, drill-down requests, scrolling, modifier behavior, dark and
forced-colors rendering, and an interactive Blazor app using a freshly packed
DMN NuGet package. It also checks the source-project gzip and gzip, Brotli,
and identity responses against the generated initializer. The package-consumer
build runs with `node` and `npm` unavailable. The first .NET restore may
require access to configured NuGet feeds; browser installation requires access
to Playwright's browser downloads.

To compare rendering locally, run the opt-in Chromium probe from the root
against the same bundle configuration before and after a change:

```powershell
npm run build --prefix src\Dmn.Scripts
$env:DMN_RENDER_PROFILE = "1"
node --test --test-name-pattern="DRD rendering profile" tests\Dmn.Tests\Diagram\DmnDiagramBrowser.test.mjs
Remove-Item Env:\DMN_RENDER_PROFILE
```

The probe reports ready-to-paint update latency, drag frame intervals, SVG
mutations, and accessible-name reads for 50, 250, and 500 shapes. Frame
intervals include Chromium's refresh cadence. It uses a simulated interop
bridge, not Blazor/WASM or managed commit timings.

## Build and runtime

`Hasseware.AspNetCore.Components.Dmn.Scripts.esproj` runs the pinned
TypeScript compiler and esbuild and emits
`dist\Hasseware.AspNetCore.Components.Dmn.lib.module.js` plus a verified
`bundle-manifest.json`. Debug builds include source maps; Release builds
minify and omit source maps. Build and lint reject commercial JointJS imports.
The DMN project's
`Directory.Build.targets` references that script project and supplies its
output to Razor static-web-assets packaging.

The build is incremental and atomic. The esproj replaces the JavaScript SDK's
unconditional build command with a `BuildDmnScripts` target whose Inputs are
`src\**`, `icons\dmn-icons.json`, `rules\dmn-rules.json`, `package.json`,
`package-lock.json`, the esbuild/TypeScript/ESLint configs and the esproj
itself, and whose Outputs are the bundle and `bundle-manifest.json`. MSBuild
skips npm entirely while `dist` is newer than every input. A manifest from the
other build mode (Debug/Release) is deleted first, so switching configuration
rebuilds. `esbuild.config.mjs` writes into a per-process folder under `obj\`,
then renames each file into `dist`, writing the manifest last and removing
files the new build no longer produces. A concurrent build or a running app
therefore never reads a half-written bundle.

Build from the repository root:

```powershell
dotnet build src\Dmn\Hasseware.AspNetCore.Components.Dmn.csproj -c Release
```

Generated `dist` output is not source and must not be edited or committed.
The packaged static initializer is loaded automatically by Blazor. NuGet
consumers receive the generated JavaScript and do **not** need Node or npm.
The solution should include
`src\Dmn.Scripts\Hasseware.AspNetCore.Components.Dmn.Scripts.esproj` so
solution builds include the script project.

## Keyboard ownership

The diagram prevents browser scrolling for unmodified and Shift-modified
Arrow, Home, End, and Space navigation only on diagram items. Other modifiers
remain available to the browser.

`DmnHistoryShortcutScope` optionally owns Ctrl/Meta+Z, Ctrl/Meta+Shift+Z,
and Ctrl+Y on focused non-editable DMN surfaces. It listens only on its own
wrapper, not globally, and emits `DmnHistoryAction` requests; the host checks
read-only state and performs or rejects the operation. Keep the scope enabled
in a read-only editor when an enclosing editor must not receive its shortcuts.
Setting `Enabled` to false or omitting the callback opts out.

Text inputs, textareas, selects, contenteditable elements, and elements marked
`data-dmn-text-entry` retain native undo: matching history keys are not
prevented, but are stopped before an enclosing BPMN editor can handle them.
Other modifier combinations are not intercepted. The marker is available for
custom text controls whose editable shadow DOM is not exposed.

The JointJS canvas owns its focused editing shortcuts, stopping propagation
before the surrounding history scope to avoid double undo/redo. Text entries
retain native editing. See the Core diagram README for supported interactions
and fidelity-aware clipboard/reconnection refusals.
