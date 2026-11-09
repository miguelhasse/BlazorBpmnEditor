import { CanvasAccessibility } from '../a11y/canvas-accessibility.js';
import { HandleLayer, handlesFor } from '../editing/handles.js';
import { InteractionController } from '../editing/interaction-controller.js';
import { NavigationController } from '../editing/navigation-controller.js';
import { RubberBand } from '../editing/rubber-band.js';
import { SelectionView } from '../editing/selection-view.js';
import { DocumentRenderer } from '../graph/document-renderer.js';
import { PaperHost } from '../graph/paper-host.js';
import { isBounds, ViewProjector, visibleEdges, visibleShapes } from '../graph/projection.js';
import type { CanvasOptions, ContextualActionsState, DiagramView, DotNetReference, Guard, Point, ViewportCommand } from '../interop/contracts.js';
import { EventBridge } from '../interop/event-bridge.js';
import { CanvasFontMetrics } from '../labels/font-metrics.js';
import { SnapController } from '../snapping/snap-controller.js';
import { ViewportController } from '../viewport/viewport.js';
import type { CanvasContext, CanvasController } from './context.js';
import { resolveCanvasShortcut } from '../input/editing-shortcuts.js';
import { appendKinds } from '../editing/append-actions.js';

/** How long an accepted preview is kept when Blazor answers without an update. */
const HOLD_PREVIEW_MS = 1000;

/**
 * One mounted DRD canvas.
 *
 * The instance owns the paper, the keyed renderer and the overlays, and draws two kinds of view:
 * the authoritative view Blazor last sent, and provisional previews controllers build during
 * gestures. Both go through the same projection and renderer, so when Blazor's answer equals the
 * preview no SVG node changes. A controller — navigation without options, editing with them —
 * interprets input.
 */
export class DmnCanvasInstance implements CanvasContext {
  public readonly host: HTMLElement;
  public readonly bridge: EventBridge;
  public readonly handles: HandleLayer;
  public readonly snap: SnapController;
  public readonly rubberBand: RubberBand;
  public readonly a11y: CanvasAccessibility;
  public readonly viewport: ViewportController;
  public guard: Guard;
  public selected: ReadonlySet<string> = new Set();
  public hovered: string | null = null;

  readonly #abort = new AbortController();
  readonly #paperHost: PaperHost;
  readonly #renderer: DocumentRenderer;
  readonly #selectionView: SelectionView;
  readonly #metrics: CanvasFontMetrics;
  #projector: ViewProjector | null = null;
  #projectionStrings: string | undefined;
  readonly #status: HTMLDivElement;
  #controllerAbort = new AbortController();
  #controller: CanvasController;
  #view: DiagramView;
  /** Whether `#view` came from a patch, whose unchanged items keep their previous identity. */
  #viewTrusted = false;
  #displayed: DiagramView;
  #readOnly: boolean;
  #options: CanvasOptions | undefined;
  #generation = 0;
  /** The revision of the view Blazor last sent, which a patch must be based on. */
  public viewRevision = 0;
  #editing = false;
  #updatedDuringEdit = false;
  #holdTimer = 0;
  #disposed = false;
  #announcedSelection = '';
  #editKeys: ReadonlySet<string> = new Set();
  #editOwnedFocus = false;
  #actionsFrame = 0;
  #lastActions: string | undefined;
  readonly #actionsObserver: ResizeObserver | null;

  public constructor(host: HTMLElement, view: DiagramView, guard: Guard, readOnly: boolean,
    reference: DotNetReference, options: CanvasOptions | undefined) {
    this.host = host;
    this.#view = view;
    this.#displayed = view;
    this.guard = guard;
    this.#readOnly = readOnly;
    this.#options = options;
    this.#projectionStrings = JSON.stringify(options?.strings);
    this.bridge = new EventBridge(reference);
    this.#metrics = new CanvasFontMetrics(host);

    this.#paperHost = new PaperHost(host, (key) => key === this.hovered || key === this.a11y.current || this.selected.has(key));
    this.#renderer = new DocumentRenderer(this.#paperHost.graph);
    this.#selectionView = new SelectionView(this.#paperHost.paper);
    const layer = this.#paperHost.toolLayer;
    this.snap = new SnapController(layer);
    this.rubberBand = new RubberBand(layer);
    this.handles = new HandleLayer(layer);
    this.a11y = new CanvasAccessibility(this.#paperHost.paper, host, this.text('Canvas.Canvas', 'DMN diagram canvas'));
    this.viewport = new ViewportController(this.#paperHost.paper, () => this.#readOnly, (state) => {
      this.decorate();
      if (this.#options !== undefined) void this.bridge.viewportChanged(state.zoom);
    });

    this.#status = document.createElement('div');
    this.#status.className = 'dmn-canvas-status';
    this.#status.setAttribute('role', 'status');
    this.#status.setAttribute('aria-live', 'polite');
    this.#status.setAttribute('aria-atomic', 'true');
    host.append(this.#status);

    if (!host.hasAttribute('tabindex')) host.tabIndex = 0;
    host.addEventListener('focusin', (event) => {
      const key = event.target instanceof Element ? event.target.closest('[data-dmn-key]')?.getAttribute('data-dmn-key') : null;
      if (key != null) this.a11y.sync(this.a11y.order, key);
    }, { signal: this.#abort.signal });
    host.addEventListener('keydown', (event) => {
      const shortcut = resolveCanvasShortcut(event, host, this.#options?.editing?.keyboard, this.#readOnly);
      if (shortcut === null || shortcut.blocked) return;
      if (shortcut.command.startsWith('pan') && shortcut.delta !== undefined) {
        this.viewport.panBy(shortcut.delta.x, shortcut.delta.y);
      } else if (['zoomIn', 'zoomOut', 'fit', 'reset'].includes(shortcut.command)) {
        this.viewport.execute(shortcut.command === 'fit' ? 'fitToContent' : shortcut.command as ViewportCommand);
      } else {
        return;
      }
      event.preventDefault();
      event.stopPropagation();
    }, { signal: this.#abort.signal });

    host.dataset.dmnMounted = 'true';
    host.parentElement?.setAttribute('data-dmn-joint-mounted', 'true');
    this.#controller = this.#createController();
    this.#controller.synchronize();
    window.addEventListener('scroll', this.#scheduleActions, { capture: true, signal: this.#abort.signal });
    window.addEventListener('resize', this.#scheduleActions, { signal: this.#abort.signal });
    this.#actionsObserver = typeof ResizeObserver === 'undefined' ? null : new ResizeObserver(this.#scheduleActions);
    this.#actionsObserver?.observe(host);
    this.#render(view);
    this.a11y.describe(view, (key, fallback) => this.text(key, fallback));
    this.#initialViewport();
  }

  public get paper(): CanvasContext['paper'] {
    return this.#paperHost.paper;
  }

  public get signal(): AbortSignal {
    return this.#controllerAbort.signal;
  }

  public get view(): DiagramView {
    return this.#view;
  }

  public get displayed(): DiagramView {
    return this.#displayed;
  }

  public get readOnly(): boolean {
    return this.#readOnly;
  }

  public get options(): CanvasOptions | undefined {
    return this.#options;
  }

  public get generation(): number {
    return this.#generation;
  }

  /** Applies an authoritative update from Blazor. */
  public update(view: DiagramView, guard: Guard, readOnly: boolean, options: CanvasOptions | undefined,
    trustReferences = false): void {
    const previous = this.guard;
    const invalidated = guard.revision !== previous.revision || guard.generation !== previous.generation
      || guard.sourceRevision !== previous.sourceRevision || guard.sourceIdentity !== previous.sourceIdentity
      || readOnly !== this.#readOnly;
    const diagramChanged = options !== undefined && this.#options !== undefined && options.diagramKey !== this.#options.diagramKey;
    const modeChanged = (options === undefined) !== (this.#options === undefined);
    this.#view = view;
    this.#viewTrusted = trustReferences;
    this.guard = guard;
    this.#readOnly = readOnly;
    const strings = JSON.stringify(options?.strings);
    if (strings !== this.#projectionStrings) {
      this.#projectionStrings = strings;
      this.#projector = null;
    }
    this.#options = options;
    if (invalidated || modeChanged) this.#invalidate();
    if (modeChanged) {
      this.#controller.dispose();
      this.#controllerAbort.abort();
      this.#controllerAbort = new AbortController();
      this.#controller = this.#createController();
    }
    if (this.#editing) this.#updatedDuringEdit = true;
    this.#controller.synchronize();
    this.a11y.describe(view, (key, fallback) => this.text(key, fallback));
    if (this.#controller.busy) return;
    this.restore();
    const selection = [...this.selected].join('\u0000');
    if (selection !== this.#announcedSelection) {
      this.#announcedSelection = selection;
      this.status(this.text('Canvas.Selection', '{0} selected.').replace('{0}', String(this.selected.size)));
    }
    if (diagramChanged) this.#initialViewport();
  }

  public preview(view: DiagramView): void {
    window.clearTimeout(this.#holdTimer);
    this.#render(view, true);
  }

  public restore(): void {
    window.clearTimeout(this.#holdTimer);
    if (this.#disposed) return;
    this.#render(this.#view, this.#viewTrusted);
  }

  public cancel(): void {
    const ownedFocus = this.host.contains(this.host.ownerDocument.activeElement);
    this.#invalidate();
    this.restore();
    if (ownedFocus && !this.host.contains(this.host.ownerDocument.activeElement)) this.focus();
  }

  public decorate(): void {
    if (this.#disposed) return;
    this.#selectionView.sync(this.selected);
    const shapes = visibleShapes(this.#displayed);
    const edges = visibleEdges(this.#displayed);
    const preferred = this.#options === undefined
      ? [...shapes, ...edges].find((item) => item.isSelected === true)?.key ?? null
      : null;
    this.a11y.sync([...shapes.map((shape) => shape.key), ...edges.map((edge) => edge.key)], preferred);
    const editable = !this.#readOnly && this.#options !== undefined;
    this.handles.render(editable ? handlesFor(shapes, edges, this.selected, this.hovered, (key, fallback) => this.text(key, fallback)) : [],
      this.#paperHost.paper.scale().sx);
    this.#scheduleActions();
  }

  readonly #scheduleActions = (): void => {
    if (this.#disposed || this.#options?.contextualActions !== true || this.#actionsFrame !== 0) return;
    this.#actionsFrame = window.requestAnimationFrame(() => {
      this.#actionsFrame = 0;
      const shape = !this.#readOnly && this.selected.size === 1
        ? visibleShapes(this.#displayed).find((candidate) => this.selected.has(candidate.key)) : undefined;
      const kinds = appendKinds(shape?.kind ?? 0);
      let state: ContextualActionsState | null = null;
      if (shape?.bounds != null) {
        const bounds = this.paper.localToClientRect(shape.bounds);
        const surface = this.host.parentElement?.getBoundingClientRect() ?? this.host.getBoundingClientRect();
        state = { key: shape.key, x: bounds.x - surface.left, y: bounds.y - surface.top,
          width: bounds.width, height: bounds.height, appendKinds: kinds, guard: this.guard };
      }
      const serialized = JSON.stringify(state);
      if (serialized === this.#lastActions) return;
      this.#lastActions = serialized;
      void this.bridge.contextualActionsChanged(state, this.guard);
    });
  };

  public append(key: string, kind: number, guard: Guard): boolean {
    if (this.#disposed || guard.sourceIdentity !== this.guard.sourceIdentity || guard.generation !== this.guard.generation
      || guard.revision !== this.guard.revision || guard.sourceRevision !== this.guard.sourceRevision
      || guard.stateVersion !== this.guard.stateVersion) return false;
    const accepted = this.#controller.append?.(key, kind) ?? false;
    if (accepted) this.focus();
    return accepted;
  }

  public beginEdit(): void {
    this.#editing = true;
    this.#updatedDuringEdit = false;
    this.#editKeys = new Set([...this.#view.shapes ?? [], ...this.#view.edges ?? []].map((item) => item.key));
    this.#editOwnedFocus = this.host.contains(this.host.ownerDocument.activeElement);
  }

  public action(key: string | null, command: string, guard: Guard): boolean {
    if (this.#disposed || guard.sourceIdentity !== this.guard.sourceIdentity || guard.generation !== this.guard.generation
      || guard.revision !== this.guard.revision || guard.sourceRevision !== this.guard.sourceRevision
      || guard.stateVersion !== this.guard.stateVersion) return false;
    return this.#controller.action?.(key, command) ?? false;
  }

  public settle(accepted: boolean): void {
    this.#editing = false;
    if (accepted) this.status(this.text('Canvas.Completed', 'Operation completed.'));
    if (accepted && !this.#updatedDuringEdit && this.#displayed !== this.#view) {
      // Blazor accepted but has not re-rendered yet; keep the preview so nothing jumps back.
      window.clearTimeout(this.#holdTimer);
      this.#holdTimer = window.setTimeout(() => { this.restore(); }, HOLD_PREVIEW_MS);
      this.decorate();
      return;
    }
    this.restore();
    if (accepted && this.#editOwnedFocus) {
      const created = [...this.selected].find((key) => !this.#editKeys.has(key));
      if (created !== undefined) this.a11y.focus(created);
    }
  }

  public status(text: string): void {
    this.#status.textContent = text;
  }

  public text(key: string, fallback: string): string {
    return this.#options?.strings?.[key] ?? fallback;
  }

  public toLocal(clientX: number, clientY: number): Point {
    const point = this.#paperHost.paper.clientToLocalPoint(clientX, clientY);
    return { x: point.x, y: point.y };
  }

  public focus(): boolean {
    return this.a11y.focus() || (this.host.focus({ preventScroll: true }), document.activeElement === this.host);
  }

  public execute(command: ViewportCommand): void {
    this.viewport.execute(command);
  }

  public dispose(): void {
    if (this.#disposed) return;
    this.#disposed = true;
    window.cancelAnimationFrame(this.#actionsFrame);
    this.#actionsObserver?.disconnect();
    window.clearTimeout(this.#holdTimer);
    this.#controller.dispose();
    this.#controllerAbort.abort();
    this.#abort.abort();
    this.viewport.destroy();
    this.handles.destroy();
    this.snap.destroy();
    this.rubberBand.destroy();
    this.a11y.destroy();
    this.#paperHost.destroy();
    this.#status.remove();
    this.host.querySelectorAll('.dmn-canvas-context-menu').forEach((element) => { element.remove(); });
    this.host.classList.remove('dmn-canvas--drop-target');
    this.host.removeAttribute('aria-roledescription');
    delete this.host.dataset.dmnMounted;
    this.host.parentElement?.removeAttribute('data-dmn-joint-mounted');
  }

  #createController(): CanvasController {
    return this.#options === undefined ? new NavigationController(this) : new InteractionController(this);
  }

  #invalidate(): void {
    this.#generation++;
    this.#controller.cancel();
    this.hovered = null;
  }

  #render(view: DiagramView, trustReferences = false): void {
    const active = this.host.ownerDocument.activeElement;
    const focusedKey = active instanceof Element && this.host.contains(active)
      ? active.closest('[data-dmn-key]')?.getAttribute('data-dmn-key') : null;
    this.#displayed = view;
    const drillDown = this.#options?.drillDown === true;
    if (this.#projector?.options.drillDown !== drillDown) {
      this.#projector = new ViewProjector({ metrics: this.#metrics, drillDown, text: (key, fallback) => this.text(key, fallback) });
    }
    this.#renderer.render(this.#projector.project(view, trustReferences));
    this.#paperHost.flush(visibleShapes(view).length);
    this.a11y.setView(view);
    this.decorate();
    if (focusedKey != null && !this.a11y.order.includes(focusedKey)) this.focus();
  }

  #initialViewport(): void {
    const area = this.#view.viewport;
    if (isBounds(area) && area.width > 0 && area.height > 0) this.viewport.show(area);
    else this.viewport.fit(1);
  }
}
