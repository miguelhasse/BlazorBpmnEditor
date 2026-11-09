# DMN document projection

`DmnDiagramProjector.Project(document, diagramHandle, selection)` returns an
immutable `DmnDiagramProjection`. `View` can be supplied directly to
`DmnDiagram`; `DiagramHandle` identifies the selected DMNDI diagram. Omit the
diagram handle to use the first diagram. An unknown or ambiguous requested
handle is diagnosed and does not select another diagram.

`Targets` maps every view key to a `DmnDiagramProjectionTarget`. Its
`SemanticHandle` and `DiagramElementHandle` are distinct and nullable: an
unplaced semantic element has no DI handle, while an unresolved DI depiction
has no semantic handle. `OriginalDiagramElement` retains the immutable source
shape or edge, including all nullable bounds, labels, and ordered waypoints.
Keys are derived from transient handles, not XML IDs, and remain stable across
reprojections and ordinary immutable document revisions.

`DmnEditorSelection` selects all depictions of a semantic handle when no DI
handle is supplied. A DI handle takes precedence and selects only that
depiction in its diagram. A host handling a view callback can look up
`request.Element.Key` in `Targets` and build
`new DmnEditorSelection(target.SemanticHandle, projection.DiagramHandle,
target.DiagramElementHandle)`. The host remains responsible for authorization,
commands, and selection state.

References resolve only when a local fragment or QName has one unambiguous
owner in the document's model namespace. Cross-document hrefs, foreign or
unbound QNames, duplicate identifiers, and uninspectable preserved XML produce
diagnostics instead of guessed links. Missing depictions remain unplaced, and
unknown DI elements remain inspectable. Listed inputs use requirement
endpoints only when those endpoints are known.

Complete coordinates are copied exactly. For incomplete numeric data, the view
uses `double.NaN` as a non-renderable missing-coordinate sentinel and retains
the original nullable data in `OriginalDiagramElement`. Waypoint count and
order are never changed; an incomplete edge is not partially drawn or rerouted.
`Diagnostics` identify missing or invalid geometry, reference failures, and
ambiguous identities. Decision-service divider requirements are established
only when service membership is sufficiently resolved.

Each decision shape carries `LogicKind` (`DmnDiagramDecisionLogicKind`: `None`,
`DecisionTable`, `LiteralExpression`, `Other`). The JointJS canvas uses it to
draw the logic glyph and, when the host handles
`DmnJointDiagram.OnDrillDownRequested`, the drill-down affordance.

## Keyboard event bridge

`DmnDiagram` uses a DMN-owned Blazor custom keyboard event. Its JavaScript
initializer is loaded automatically by Blazor and prevents browser defaults
only for unmodified or Shift-modified Arrow, Home, End, and Space keys on
diagram items. Ctrl, Meta, Alt, browser shortcuts, and unrelated controls are
not intercepted by diagram navigation. `DmnHistoryShortcutScope` can
optionally own Ctrl/Meta+Z, Ctrl/Meta+Shift+Z and Ctrl+Y inside an editor;
its typed callback leaves history and read-only policy with the host. Native
text undo stays native and cannot reach an enclosing editor.

The authored initializer is `src\Dmn.Scripts\src\index.ts`; all DMN TypeScript,
including JointJS interaction, lives in that Scripts project, not Core.
`src\Dmn.Scripts` type-checks, lints, tests and bundles it independently. The DMN build consumes
its generated static asset; see `src\Dmn.Scripts\README.md` for commands and
browser-test prerequisites. NuGet consumers do not need Node.

Diagram foreground and fill of the SVG fallback can be overridden with
`--dmn-diagram-stroke` and `--dmn-diagram-fill`. The JointJS canvas uses the
`--dmn-*` tokens in `DmnTheme.css` (see the Diagram README). Existing Standard and Fluent background/foreground
tokens are respected. A manually themed host should also set `color-scheme`
or provide a fill token when its background differs from the system canvas.
