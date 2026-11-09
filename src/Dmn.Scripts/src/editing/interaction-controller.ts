import type { CanvasContext, CanvasController } from '../canvas/context.js';
import { canDrillDown, visibleEdges, visibleShapes } from '../graph/projection.js';
import { edgeLabelText } from '../graph/edge-label.js';
import {
  ShapeKind, type Bounds, type CanvasEdit, type CanvasEditPoint, type DiagramEdge, type DiagramShape, type Point,
} from '../interop/contracts.js';
import { boundaryPoint, center } from '../routing/boundary.js';
import { nearestSegment } from '../routing/straight.js';
import {
  validateDmnRelationship, type DmnRelationshipEndpointKind, type DmnRelationshipKind,
} from '../rules/dmn-relationship-rules.js';
import { ContextMenu, type ContextCommand } from './context-menu.js';
import { isResizable, labelBox, RESIZE_ANCHORS, resizeBounds, type HandleKind } from './handles.js';
import { LabelEditPlacement } from './label-edit.js';
import { changedEdges, dividerView, labelView, moveView, resizeView, waypointsView } from './preview.js';
import { dragSegment } from './segment-drag.js';
import { boxFrom, contains } from './rubber-band.js';
import { registerStencilDrag } from './stencil-drag.js';
import { defaultShapeSize } from '../shapes/constants.js';
import { place } from './placement.js';
import { clampedDivider, compartmentAt, constrainedServiceBounds, dividerY, movingKeys } from './service-container.js';
import { resolveCanvasShortcut } from '../input/editing-shortcuts.js';
import { appendKinds } from './append-actions.js';

type GestureKind = 'move' | 'select' | 'box' | 'blank' | 'segment' | HandleKind;

interface Gesture {
  readonly kind: GestureKind;
  readonly key: string | null;
  readonly index: number;
  readonly pointerId: number;
  readonly start: Point;
  readonly generation: number;
  readonly keys: readonly string[];
  readonly originals: readonly Bounds[];
  readonly peers: readonly Bounds[];
  readonly points: readonly CanvasEditPoint[];
  readonly bounds: Bounds | null;
  /** A plain click on one item of a multi-selection selects just that item when nothing moved. */
  readonly collapse: boolean;
  delta: Point;
  moved: boolean;
}

interface Item {
  readonly key: string;
  readonly element: Element;
}

const endpointNames: readonly DmnRelationshipEndpointKind[] = ['unknown', 'decision', 'inputData',
  'businessKnowledgeModel', 'knowledgeSource', 'decisionService', 'textAnnotation'];
const relationshipNames: readonly DmnRelationshipKind[] = ['unknown', 'informationRequirement',
  'knowledgeRequirement', 'authorityRequirement', 'association'];
const arrows: Readonly<Record<string, Point>> = {
  ArrowLeft: { x: -10, y: 0 }, ArrowRight: { x: 10, y: 0 }, ArrowUp: { x: 0, y: -10 }, ArrowDown: { x: 0, y: 10 },
};
const roving = new Set(['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End']);
const readOnlyEdits = new Set(['copy', 'cancel']);
const HOVER_GRACE = 300;
const DRAG_THRESHOLD = 3;

/** The relationship kind a new connection between two shapes gets, or the rule violations. */
export function relationshipFor(source: DiagramShape, target: DiagramShape): { kind: number } | { violations: string[] } {
  const violations: string[] = [];
  for (let kind = 1; kind < relationshipNames.length; kind++) {
    const result = validateDmnRelationship(relationshipNames[kind] ?? 'unknown',
      endpointNames[source.kind] ?? 'unknown', endpointNames[target.kind] ?? 'unknown');
    if (result.isValid) return { kind };
    if (kind === 1) violations.push(...result.violations.map((violation) => violation.message));
  }
  return { violations };
}

function indexed(points: readonly Point[]): CanvasEditPoint[] {
  return points.map((point, index) => ({ x: point.x, y: point.y, originalIndex: index }));
}

function plain(points: readonly CanvasEditPoint[]): CanvasEditPoint[] {
  return points.map((point) => point.originalIndex === undefined
    ? { x: point.x, y: point.y }
    : { x: point.x, y: point.y, originalIndex: point.originalIndex });
}

/**
 * The editing canvas: BPMN-style gestures with provisional previews and guarded, atomic commits.
 *
 * Selection is serialized: every selection request chains on `#selection`, and every edit awaits
 * it, so an edit's guard always reflects the selection it acts on. A compound gesture produces at
 * most one edit. Escape or any invalidation drops in-flight gestures before they commit.
 */
export class InteractionController implements CanvasController {
  readonly #context: CanvasContext;
  readonly #menu: ContextMenu;
  readonly #labels: LabelEditPlacement;
  #gesture: Gesture | null = null;
  #pending = false;
  #selection: Promise<boolean> = Promise.resolve(true);
  #connectSource: string | null = null;
  #reconnect: { key: string; index: number } | null = null;
  #hoverTimer = 0;
  #lastClient: Point = { x: 0, y: 0 };
  #connectMarked: string | null = null;
  #frame = 0;
  #connectTarget: Element | null = null;
  #queued: { gesture: Gesture; point: Point; noSnap: boolean } | null = null;
  #pointerInside = false;
  #clipboardBounds: Bounds | null = null;

  public constructor(context: CanvasContext) {
    this.#context = context;
    this.#menu = new ContextMenu(context.host);
    const signal = context.signal;
    this.#labels = new LabelEditPlacement(context.host, context.paper, signal);
    const host = context.host;
    host.addEventListener('pointerdown', this.#pointerDown, { signal });
    host.addEventListener('pointermove', this.#pointerMove, { signal });
    // Releases are observed on the window in the capture phase: a release outside the canvas, or
    // one another handler swallows, must still end the gesture.
    const view = host.ownerDocument.defaultView ?? window;
    view.addEventListener('pointerup', this.#pointerUp, { capture: true, signal });
    view.addEventListener('pointercancel', this.#pointerCancel, { capture: true, signal });
    view.addEventListener('blur', this.#abandon, { signal });
    host.addEventListener('lostpointercapture', this.#lostCapture, { signal });
    host.addEventListener('pointerleave', this.#pointerLeave, { signal });
    host.addEventListener('dblclick', this.#doubleClick, { signal });
    host.addEventListener('contextmenu', this.#contextMenu, { signal });
    host.addEventListener('keydown', this.#keyDown, { capture: true, signal });
    registerStencilDrag(host, signal, () => context.readOnly, () => context.options?.armedTool ?? null,
      (kind, clientX, clientY) => {
        const point = context.toLocal(clientX, clientY);
        this.#create(kind, point);
      }, () => context.options?.highlightDropTarget !== false);
  }

  public get busy(): boolean {
    return this.#gesture?.moved === true || this.#pending;
  }

  public append(key: string, kind: number): boolean {
    const shape = this.#shape(key);
    if (this.busy || this.#gesture !== null || this.#context.readOnly
      || this.#context.selected.size !== 1 || !this.#context.selected.has(key)
      || shape === undefined || !appendKinds(shape.kind).includes(kind)) return false;
    this.#append(key, kind);
    return true;
  }

  public action(key: string | null, command: string): boolean {
    if (this.busy || this.#gesture !== null) return false;
    if (key !== null && !this.#context.selected.has(key)) return false;
    if (command === 'more' && key !== null) {
      const element = this.#context.a11y.element(key);
      if (element === null) return false;
      const bounds = element.getBoundingClientRect();
      this.#openMenu({ key, element }, bounds.right + 26, bounds.top);
      return true;
    }
    if (!this.#commands(key).some((entry) => entry.command === command && !entry.disabled)) return false;
    this.#action(command, key);
    return true;
  }

  public cancel(): void {
    this.#endGesture();
    this.#connectSource = null;
    this.#reconnect = null;
    this.#markConnect(null);
    this.#menu.close();
  }

  public synchronize(): void {
    if (this.#gesture !== null) return;
    this.#context.selected = new Set(this.#context.options?.selectedKeys ?? []);
  }

  public dispose(): void {
    window.clearTimeout(this.#hoverTimer);
    this.cancel();
  }

  #text(key: string, fallback: string): string {
    return this.#context.text(key, fallback);
  }

  #shape(key: string | null): DiagramShape | undefined {
    return key === null ? undefined : this.#context.view.shapes?.find((shape) => shape.key === key);
  }

  #edge(key: string | null): DiagramEdge | undefined {
    return key === null ? undefined : this.#context.view.edges?.find((edge) => edge.key === key);
  }

  #item(target: EventTarget | null): Item | null {
    if (!(target instanceof Element)) return null;
    const element = target.closest('[data-dmn-key]');
    const key = element?.getAttribute('data-dmn-key');
    if (element != null && key != null) return { key, element };
    const owner = target.closest('[data-dmn-label-for]')?.getAttribute('data-dmn-label-for');
    if (owner == null) return null;
    const ownerElement = this.#context.a11y.element(owner);
    return ownerElement === null ? null : { key: owner, element: ownerElement };
  }

  #focused(target: EventTarget | null): string | null {
    return this.#item(target)?.key ?? this.#context.a11y.current;
  }

  // Selection --------------------------------------------------------------------------------

  #select(keys: readonly string[]): void {
    const context = this.#context;
    context.selected = new Set(keys);
    context.decorate();
    const generation = context.generation;
    this.#selection = this.#selection.then(async () => {
      try {
        const result = await context.bridge.selectMany(keys, context.guard);
        if (result === null || generation !== context.generation) return false;
        const guard = context.guard;
        if (result.revision !== guard.revision || result.generation !== guard.generation
          || result.sourceRevision !== guard.sourceRevision) return false;
        context.guard = result;
        return true;
      } catch {
        return false;
      }
    });
  }

  // Commit -----------------------------------------------------------------------------------

  async #commit(edit: CanvasEdit): Promise<void> {
    const context = this.#context;
    if (this.#pending || (context.readOnly && !readOnlyEdits.has(edit.kind))) {
      context.restore();
      return;
    }
    this.#pending = true;
    const generation = context.generation;
    const active = document.activeElement;
    const handle = active instanceof SVGElement && active.hasAttribute('data-dmn-handle')
      ? { kind: active.getAttribute('data-dmn-handle') as HandleKind, key: active.getAttribute('data-key') ?? '', index: Number(active.getAttribute('data-index')) }
      : null;
    let sent = false;
    let accepted = false;
    const clipboardBounds = edit.kind === 'copy' || edit.kind === 'cut' ? this.#selectionBounds(edit.keys ?? []) : null;
    try {
      if (!await this.#selection || generation !== context.generation) return;
      sent = true;
      context.beginEdit();
      try {
        accepted = await context.bridge.edit(edit, context.guard);
        if (accepted && (edit.kind === 'copy' || edit.kind === 'cut')) {
          this.#clipboardBounds = clipboardBounds;
        }
        context.status(accepted ? '' : this.#text('Canvas.Rejected', 'Operation rejected. Review the editor diagnostics.'));
      } catch (error) {
        context.status(this.#text('Canvas.Failed', 'Canvas communication failed. The authoritative document is unchanged.'));
        throw error;
      }
    } finally {
      this.#pending = false;
      this.synchronize();
      if (sent) context.settle(accepted && generation === context.generation);
      else context.restore();
      if (handle !== null && !context.host.contains(document.activeElement)) {
        context.handles.find(handle.kind, handle.key, handle.index)?.focus({ preventScroll: true });
      }
    }
  }

  // Pointer ----------------------------------------------------------------------------------

  #selectionBounds(keys: readonly string[]): Bounds | null {
    const expanded = movingKeys(this.#context.view, keys);
    const boxes = visibleShapes(this.#context.view).filter((shape) => expanded.has(shape.key))
      .map((shape) => shape.bounds as Bounds);
    if (boxes.length === 0) return null;
    const x = Math.min(...boxes.map((box) => box.x));
    const y = Math.min(...boxes.map((box) => box.y));
    return { x, y, width: Math.max(...boxes.map((box) => box.x + box.width)) - x,
      height: Math.max(...boxes.map((box) => box.y + box.height)) - y };
  }

  #create(kind: number, point: Point, source?: string, growService?: string): void {
    const context = this.#context;
    const bounds = place(context.view, point, kind, { ...context.options?.editing, ...(growService === undefined ? {} : { growService }) });
    if (bounds === null) {
      context.status(this.#text('Canvas.NoPlacement', 'No clear space in the requested region.'));
      return;
    }
    void this.#commit({ kind: source === undefined ? 'create' : 'append', nodeKind: kind,
      x: bounds.x, y: bounds.y, ...(source === undefined ? {} : { source }) });
  }

  #append(key: string, kind: number): void {
    const shape = this.#shape(key);
    if (shape?.bounds == null || this.#context.readOnly) return;
    const box = shape.bounds;
    const size = defaultShapeSize(kind);
    const owner = compartmentAt(this.#context.view, box);
    const inside = owner !== null && owner !== 'invalid';
    // DMN: only decisions may be members; others go beside the service. A decision joins the source's compartment.
    const right = kind !== ShapeKind.Decision && inside
      ? (owner.service.bounds?.x ?? 0) + (owner.service.bounds?.width ?? 0) : box.x + box.width;
    this.#create(kind, { x: right + 50 + size.width / 2, y: box.y + box.height / 2 }, key,
      kind === ShapeKind.Decision && inside ? owner.service.key : undefined);
  }

  #clipboard(command: string): void {
    const context = this.#context;
    let delta = { x: 20, y: 20 };
    if (command === 'paste' && this.#clipboardBounds !== null) {
      const area = context.paper.getArea();
      const point = this.#pointerInside ? context.toLocal(this.#lastClient.x, this.#lastClient.y)
        : { x: area.x + area.width / 2, y: area.y + area.height / 2 };
      const bounds = place(context.view, point, ShapeKind.Decision, context.options?.editing, this.#clipboardBounds);
      if (bounds === null) {
        context.status(this.#text('Canvas.NoPlacement', 'No clear space in the requested region.'));
        return;
      }
      delta = { x: bounds.x - this.#clipboardBounds.x, y: bounds.y - this.#clipboardBounds.y };
    }
    void this.#commit({ kind: command, keys: [...context.selected], ...delta });
  }

  #begin(event: PointerEvent, kind: GestureKind, key: string | null, extra: Partial<Gesture> = {}): void {
    const context = this.#context;
    this.#gesture = {
      kind, key, index: 0, pointerId: event.pointerId, start: context.toLocal(event.clientX, event.clientY),
      generation: context.generation, keys: [], originals: [], peers: [], points: [], bounds: null,
      collapse: false, delta: { x: 0, y: 0 }, moved: false, ...extra,
    };
    // A blank press belongs to the viewport's pan; capturing it here would steal the pan's pointer.
    if (kind === 'blank') return;
    try {
      context.host.setPointerCapture(event.pointerId);
    } catch {
      // Synthetic pointers cannot be captured.
    }
  }

  readonly #pointerDown = (event: PointerEvent): void => {
    if (event.button !== 0) return;
    const context = this.#context;
    const target = event.target instanceof Element ? event.target : null;
    if (target?.closest('input,textarea,select,button,.dmn-canvas-context-menu') != null) return;
    this.#menu.close();

    const drill = target?.closest('[data-dmn-drill]')?.getAttribute('data-dmn-drill');
    if (drill != null) {
      event.preventDefault();
      void context.bridge.drillDown(drill, context.guard);
      return;
    }

    const handle = target?.closest<SVGElement>('[data-dmn-handle]');
    if (handle != null) {
      this.#beginHandle(event, handle);
      return;
    }

    const item = this.#item(target);
    if (item === null) {
      this.#blankDown(event);
      return;
    }
    const tool = context.options?.armedTool;
    if (tool != null && !context.readOnly && this.#shape(item.key)?.kind === ShapeKind.DecisionService) {
      this.#create(tool, context.toLocal(event.clientX, event.clientY));
      return;
    }
    if (this.#connectSource !== null && !context.readOnly) {
      event.preventDefault();
      this.#connectTo(item.key);
      return;
    }
    this.#itemDown(event, item);
  };

  #blankDown(event: PointerEvent): void {
    const context = this.#context;
    const tool = context.options?.armedTool ?? null;
    if (tool !== null && !context.readOnly) {
      const point = context.toLocal(event.clientX, event.clientY);
      this.#create(tool, point);
      return;
    }
    this.#connectSource = null;
    this.#reconnect = null;
    this.#begin(event, event.shiftKey && !context.readOnly ? 'box' : 'blank', null);
  }

  #itemDown(event: PointerEvent, item: Item): void {
    const context = this.#context;
    const additive = event.shiftKey;
    const toggle = event.ctrlKey || event.metaKey;
    const current = [...context.selected];
    let keys: string[];
    if (toggle) keys = context.selected.has(item.key) ? current.filter((key) => key !== item.key) : [...current, item.key];
    else if (additive) keys = context.selected.has(item.key) ? current : [...current, item.key];
    else keys = context.selected.has(item.key) ? current : [item.key];
    // A press on the line of the one selected connector drags the run under it, as in BPMN.
    const edge = this.#edge(item.key);
    const onLabel = event.target instanceof Element && event.target.closest('[data-dmn-label-for]') !== null;
    const sliding = edge !== undefined && !context.readOnly && !toggle && !additive
      && current.length === 1 && current[0] === item.key && (edge.waypoints?.length ?? 0) >= 2 && !onLabel;
    this.#select(keys);
    context.a11y.focus(item.key);
    // As in BPMN, a connector's label is dragged by the label itself rather than by a handle.
    const labelBounds = edge !== undefined && onLabel && !context.readOnly && !toggle && !additive ? labelBox(undefined, edge) : undefined;
    if (labelBounds !== undefined) {
      this.#begin(event, 'label', item.key, { bounds: labelBounds });
      return;
    }
    if (sliding) {
      const points = indexed(edge.waypoints ?? []);
      const start = context.toLocal(event.clientX, event.clientY);
      this.#begin(event, 'segment', item.key, { index: nearestSegment(points, start), points });
      return;
    }

    const shape = this.#shape(item.key);
    const shapes = visibleShapes(context.view);
    const moving = shape !== undefined && !context.readOnly && keys.includes(item.key);
    const movedKeys = moving ? [...movingKeys(context.view, keys)].filter((key) => shapes.some((candidate) => candidate.key === key)) : [];
    this.#begin(event, moving ? 'move' : 'select', item.key, {
      keys: movedKeys,
      originals: shapes.filter((candidate) => movedKeys.includes(candidate.key)).map((candidate) => candidate.bounds as Bounds),
      peers: shapes.filter((candidate) => !movedKeys.includes(candidate.key)).map((candidate) => candidate.bounds as Bounds),
      collapse: !toggle && !additive && keys.length > 1,
    });
  }

  #beginHandle(event: PointerEvent, handle: SVGElement): void {
    const context = this.#context;
    if (context.readOnly) return;
    event.preventDefault();
    event.stopPropagation();
    const kind = handle.getAttribute('data-dmn-handle') as HandleKind;
    const key = handle.getAttribute('data-key') ?? '';
    const index = Number(handle.getAttribute('data-index') ?? '0');
    window.clearTimeout(this.#hoverTimer);
    if (kind === 'remove') {
      // As BPMN's remove tool: the press itself removes the connector.
      void this.#commit({ kind: 'delete', keys: [key] });
      return;
    }
    const shape = this.#shape(key);
    const edge = this.#edge(key);
    this.#begin(event, kind, key, {
      index,
      bounds: kind === 'label' ? labelBox(shape, edge) ?? null : shape?.bounds ?? null,
      points: indexed(edge?.waypoints ?? []),
    });
  }

  readonly #pointerMove = (event: PointerEvent): void => {
    const hostBounds = this.#context.host.getBoundingClientRect();
    this.#pointerInside = event.clientX >= hostBounds.left && event.clientX <= hostBounds.right
      && event.clientY >= hostBounds.top && event.clientY <= hostBounds.bottom;
    this.#lastClient = { x: event.clientX, y: event.clientY };
    const gesture = this.#gesture;
    if (gesture === null) {
      this.#hover(event);
      return;
    }
    if (gesture.pointerId !== event.pointerId) return;
    if (event.pointerType === 'mouse' && event.buttons === 0) {
      // The release never reached us (for example over another window); drop the gesture.
      this.#abandon();
      return;
    }
    const context = this.#context;
    const point = context.toLocal(event.clientX, event.clientY);
    const delta = { x: point.x - gesture.start.x, y: point.y - gesture.start.y };
    if (!gesture.moved && Math.hypot(delta.x, delta.y) * context.viewport.state.zoom < DRAG_THRESHOLD) return;
    if (gesture.kind === 'blank' || gesture.kind === 'select') {
      gesture.moved = gesture.kind === 'select' ? gesture.moved : true;
      return;
    }
    gesture.moved = true;
    gesture.delta = delta;
    this.#lastClient = { x: event.clientX, y: event.clientY };
    // Pointer events can outpace the display; preview only the latest position once per frame.
    this.#queued = { gesture, point, noSnap: event.altKey };
    if (this.#frame === 0) this.#frame = window.requestAnimationFrame(this.#flushPreview);
  };

  readonly #flushPreview = (): void => {
    window.cancelAnimationFrame(this.#frame);
    this.#frame = 0;
    const queued = this.#queued;
    this.#queued = null;
    if (queued === null) return;
    if (queued.gesture !== this.#gesture) return;
    this.#previewGesture(queued.gesture, queued.point, queued.noSnap);
  };

  #previewGesture(gesture: Gesture, point: Point, noSnap: boolean): void {
    const context = this.#context;
    const view = context.view;
    const key = gesture.key ?? '';
    switch (gesture.kind) {
      case 'move': {
        gesture.delta = context.snap.move(gesture.originals, gesture.peers, gesture.delta, noSnap);
        const next = moveView(view, new Set(gesture.keys), gesture.delta.x, gesture.delta.y);
        context.preview(next);
        const shape = this.#shape(gesture.key);
        if ((shape?.kind === ShapeKind.Decision || shape?.kind === ShapeKind.InputData) && shape.bounds != null) {
          // Judged against the preview, where a member's service has already grown around it.
          const target = compartmentAt(next, { ...shape.bounds, x: shape.bounds.x + gesture.delta.x, y: shape.bounds.y + gesture.delta.y }, shape.kind);
          context.host.classList.toggle('dmn-canvas--invalid-drop', target === 'invalid');
          if (target !== null && target !== 'invalid') context.rubberBand.show(target.region);
          else context.rubberBand.clear();
        }
        break;
      }
      case 'divider': {
        const shape = this.#shape(key);
        if (shape !== undefined) context.preview(dividerView(view, key,
          clampedDivider(view, shape, dividerY(shape) + gesture.delta.y)));
        break;
      }
      case 'resize': {
        const next = this.#resized(gesture);
        if (next !== null) context.preview(resizeView(view, key, next));
        break;
      }
      case 'segment':
        context.preview(waypointsView(view, key, this.#movedPoints(gesture)));
        break;
      case 'label': {
        const bounds = gesture.bounds;
        if (bounds === null) return;
        context.preview(labelView(view, key, { ...bounds, x: bounds.x + gesture.delta.x, y: bounds.y + gesture.delta.y }));
        break;
      }
      case 'connect':
        this.#markConnect(key);
        this.#connectPreview(key, point, document.elementFromPoint(this.#lastClient.x, this.#lastClient.y));
        break;
      case 'reconnect':
        context.preview(waypointsView(view, key, gesture.points.map((original, index) => index === gesture.index ? point : original)));
        break;
      case 'box':
        context.rubberBand.show(boxFrom(gesture.start, point));
        break;
      default:
        break;
    }
  }

  #resized(gesture: Gesture): Bounds | null {
    const shape = this.#shape(gesture.key);
    const anchor = RESIZE_ANCHORS[gesture.index];
    if (gesture.bounds === null || shape === undefined || anchor === undefined || !isResizable(shape.kind)) return null;
    return constrainedServiceBounds(this.#context.view, shape, resizeBounds(gesture.bounds, anchor, gesture.delta, shape.kind));
  }

  /** The rubber-band connection from the source outline toward the pointer, BPMN-style. */
  #connectPreview(sourceKey: string, point: Point, under: Element | null): void {
    const context = this.#context;
    const source = this.#shape(sourceKey);
    if (source?.bounds == null) return;
    const alternative = context.view.useAlternativeInputDataShape === true;
    const hovered = this.#item(under);
    const target = hovered === null || hovered.key === sourceKey ? undefined : this.#shape(hovered.key);
    const valid = target?.bounds != null && !('violations' in relationshipFor(source, target));
    this.#setConnectTarget(valid && hovered !== null ? hovered.element : null);
    const end = valid ? boundaryPoint(target.kind, target.bounds, center(source.bounds), alternative) : point;
    context.handles.showPreview([boundaryPoint(source.kind, source.bounds, end, alternative), end]);
  }

  #setConnectTarget(element: Element | null): void {
    if (this.#connectTarget === element) return;
    this.#connectTarget?.classList.remove('dmn-connect-target');
    element?.classList.add('dmn-connect-target');
    this.#connectTarget = element;
  }

  /** Dims shapes that cannot take a connection from sourceKey, as BPMN's connect tool does. */
  #markConnect(sourceKey: string | null): void {
    if (this.#connectMarked === sourceKey) return;
    this.#connectMarked = sourceKey;
    const context = this.#context;
    const paper = context.paper.el;
    paper.classList.toggle('dmn-connecting', sourceKey !== null);
    if (sourceKey === null) {
      this.#connectTarget = null;
      for (const element of paper.querySelectorAll('.dmn-connect-source,.dmn-connect-available,.dmn-connect-target')) {
        element.classList.remove('dmn-connect-source', 'dmn-connect-available', 'dmn-connect-target');
      }
      return;
    }
    const source = this.#shape(sourceKey);
    for (const shape of visibleShapes(context.view)) {
      const element = context.a11y.element(shape.key);
      if (element === null) continue;
      element.classList.toggle('dmn-connect-source', shape.key === sourceKey);
      element.classList.toggle('dmn-connect-available', source !== undefined && shape.key !== sourceKey
        && !('violations' in relationshipFor(source, shape)));
    }
  }

  #movedPoints(gesture: Gesture): CanvasEditPoint[] {
    return dragSegment(gesture.points, gesture.index, gesture.start, gesture.delta);
  }

  readonly #pointerUp = (event: PointerEvent): void => {
    const gesture = this.#gesture;
    if (gesture?.pointerId !== event.pointerId) return;
    // The commit uses the snapped delta of the latest preview, so apply a pending frame first.
    if (this.#queued !== null) this.#flushPreview();
    this.#endGesture();
    if (gesture.generation !== this.#context.generation) {
      this.#context.restore();
      return;
    }
    this.#finish(gesture, event);
  };

  /** Ends the active gesture without committing it: blur, lost capture or a missed release. */
  readonly #abandon = (): void => {
    if (this.#gesture === null) return;
    this.#endGesture();
    this.#context.restore();
  };

  readonly #lostCapture = (event: PointerEvent): void => {
    if (this.#gesture?.pointerId !== event.pointerId) return;
    this.#abandon();
  };

  #finish(gesture: Gesture, event: PointerEvent): void {
    const context = this.#context;
    const key = gesture.key ?? '';
    if (!gesture.moved) {
      if (gesture.collapse) this.#select([key]);
      else if (gesture.kind === 'blank' && context.selected.size > 0) this.#select([]);
      else if (gesture.kind === 'connect') this.#startConnect(key);
      else if (gesture.kind !== 'move' && gesture.kind !== 'select' && gesture.kind !== 'box') context.restore();
      return;
    }
    const { x, y } = gesture.delta;
    switch (gesture.kind) {
      case 'move':
        this.#commitMove(gesture.keys, x, y);
        return;
      case 'resize': {
        const next = this.#resized(gesture);
        if (next === null) break;
        this.#commitResize(key, next);
        return;
      }
      case 'divider': {
        const shape = this.#shape(key);
        if (shape !== undefined) void this.#commit({ kind: 'divider', keys: [key],
          y: clampedDivider(context.view, shape, dividerY(shape) + gesture.delta.y) });
        return;
      }
      case 'segment':
        void this.#commit({ kind: 'waypoints', keys: [key], points: plain(this.#movedPoints(gesture)) });
        return;
      case 'label': {
        const bounds = gesture.bounds;
        if (bounds === null) break;
        void this.#commit({ kind: 'label', keys: [key], x: bounds.x + x, y: bounds.y + y, width: bounds.width, height: bounds.height });
        return;
      }
      case 'connect': {
        const target = this.#item(document.elementFromPoint(event.clientX, event.clientY));
        if (target !== null && target.key !== key) this.#connect(key, target.key);
        else this.#startConnect(key);
        return;
      }
      case 'reconnect': {
        const target = this.#item(document.elementFromPoint(event.clientX, event.clientY));
        if (target !== null) {
          this.#reconnectTo(key, gesture.index, target.key);
          return;
        }
        break;
      }
      case 'box': {
        const box = boxFrom(gesture.start, context.toLocal(event.clientX, event.clientY));
        this.#select(visibleShapes(context.view)
          .filter((shape) => shape.bounds != null && contains(box, shape.bounds)).map((shape) => shape.key));
        return;
      }
      default:
        break;
    }
    context.restore();
  }

  #commitMove(keys: readonly string[], x: number, y: number): void {
    const view = this.#context.view;
    const edges = changedEdges(view, moveView(view, new Set(keys), x, y));
    void this.#commit({ kind: 'move', keys, x, y, ...(edges.length > 0 ? { edges } : {}) });
  }

  #commitResize(key: string, next: Bounds): void {
    const view = this.#context.view;
    const edges = changedEdges(view, resizeView(view, key, next));
    void this.#commit({
      kind: 'resize', keys: [key], x: next.x, y: next.y, width: next.width, height: next.height,
      ...(edges.length > 0 ? { edges } : {}),
    });
  }

  readonly #pointerCancel = (event: PointerEvent): void => {
    if (this.#gesture?.pointerId !== event.pointerId) return;
    this.#abandon();
  };

  #endGesture(): void {
    const gesture = this.#gesture;
    this.#gesture = null;
    window.cancelAnimationFrame(this.#frame);
    this.#frame = 0;
    this.#queued = null;
    const context = this.#context;
    if (gesture !== null && context.host.hasPointerCapture(gesture.pointerId)) context.host.releasePointerCapture(gesture.pointerId);
    context.snap.clear();
    context.rubberBand.clear();
    context.host.classList.remove('dmn-canvas--invalid-drop');
    context.handles.showPreview(null);
    if (this.#connectSource === null) this.#markConnect(null);
  }

  // Hover connect affordance -----------------------------------------------------------------

  #hover(event: PointerEvent): void {
    const context = this.#context;
    if (context.readOnly || event.buttons !== 0) return;
    const target = event.target instanceof Element ? event.target : null;
    if (this.#connectSource !== null && this.#reconnect === null) {
      this.#connectPreview(this.#connectSource, context.toLocal(event.clientX, event.clientY), target);
    }
    if (target?.closest('[data-dmn-handle]') != null) {
      window.clearTimeout(this.#hoverTimer);
      return;
    }
    const item = this.#item(target);
    const key = item !== null && this.#shape(item.key) !== undefined ? item.key : null;
    if (key !== null) {
      window.clearTimeout(this.#hoverTimer);
      this.#setHovered(key);
    } else if (context.hovered !== null) {
      window.clearTimeout(this.#hoverTimer);
      this.#hoverTimer = window.setTimeout(() => { this.#setHovered(null); }, HOVER_GRACE);
    }
  }

  readonly #pointerLeave = (): void => {
    this.#pointerInside = false;
    if (this.#gesture !== null || this.#context.hovered === null) return;
    window.clearTimeout(this.#hoverTimer);
    this.#hoverTimer = window.setTimeout(() => { this.#setHovered(null); }, HOVER_GRACE);
  };

  #setHovered(key: string | null): void {
    if (this.#context.hovered === key) return;
    this.#context.hovered = key;
    this.#context.decorate();
  }

  // Connections ------------------------------------------------------------------------------

  #startConnect(key: string): void {
    this.#connectSource = key;
    this.#markConnect(key);
    this.#context.status(this.#text('Canvas.ChooseTarget', 'Choose a target element.'));
  }

  #connectTo(target: string): void {
    const source = this.#connectSource;
    const reconnect = this.#reconnect;
    this.#connectSource = null;
    this.#reconnect = null;
    this.#markConnect(null);
    this.#context.handles.showPreview(null);
    if (reconnect !== null) this.#reconnectTo(reconnect.key, reconnect.index, target);
    else if (source !== null && source !== target) this.#connect(source, target);
  }

  #connect(sourceKey: string, targetKey: string): void {
    const source = this.#shape(sourceKey);
    const target = this.#shape(targetKey);
    if (source?.bounds == null || target?.bounds == null) {
      this.#context.restore();
      return;
    }
    const relationship = relationshipFor(source, target);
    if ('violations' in relationship) {
      this.#context.status(relationship.violations.join(' ') || this.#text('Canvas.Rejected', 'Operation rejected. Review the editor diagnostics.'));
      return;
    }
    const alternative = this.#context.view.useAlternativeInputDataShape === true;
    void this.#commit({
      kind: 'connect', source: sourceKey, target: targetKey, relationshipKind: relationship.kind,
      points: [boundaryPoint(source.kind, source.bounds, center(target.bounds), alternative),
        boundaryPoint(target.kind, target.bounds, center(source.bounds), alternative)],
    });
  }

  #reconnectTo(edgeKey: string, index: number, shapeKey: string): void {
    const edge = this.#edge(edgeKey);
    const shape = this.#shape(shapeKey);
    if (edge === undefined || shape?.bounds == null) {
      this.#context.restore();
      return;
    }
    const points = edge.waypoints ?? [];
    const sourceKey = index === 0 ? shapeKey : edge.sourceShapeKey ?? '';
    const targetKey = index === 0 ? edge.targetShapeKey ?? '' : shapeKey;
    const source = this.#shape(sourceKey);
    const target = this.#shape(targetKey);
    if (source !== undefined && target !== undefined) {
      const result = validateDmnRelationship(relationshipNames[edge.kind] ?? 'unknown',
        endpointNames[source.kind] ?? 'unknown', endpointNames[target.kind] ?? 'unknown');
      if (!result.isValid) {
        this.#context.status(result.violations.map((violation) => violation.message).join(' '));
        this.#context.restore();
        return;
      }
    }
    const neighbour = points.length > 2 ? points[index === 0 ? 1 : points.length - 2] : undefined;
    const other = this.#shape(index === 0 ? targetKey : sourceKey)?.bounds;
    const toward = neighbour ?? (other == null ? points[index === 0 ? points.length - 1 : 0] : center(other)) ?? center(shape.bounds);
    const port = boundaryPoint(shape.kind, shape.bounds, toward, this.#context.view.useAlternativeInputDataShape === true);
    void this.#commit({
      kind: 'reconnect', keys: [edgeKey], source: sourceKey, target: targetKey,
      points: indexed(points).map((point, position) => position === index ? { ...port, originalIndex: position } : point),
    });
  }

  // Commands ---------------------------------------------------------------------------------

  #commands(item: string | null): ContextCommand[] {
    const readOnly = this.#context.readOnly;
    const entry = (command: string, key: string, fallback: string, disabled = readOnly): ContextCommand =>
      ({ command, label: this.#text(key, fallback), disabled });
    const tail = [entry('paste', 'Canvas.Paste', 'Paste'), entry('undo', 'Canvas.Undo', 'Undo'), entry('redo', 'Canvas.Redo', 'Redo')];
    if (item === null) return tail;
    const commands = [entry('rename', 'Canvas.Rename', 'Rename'), entry('inspect', 'Canvas.Inspect', 'Properties', false)];
    if (this.#shape(item) !== undefined) commands.push(entry('connect', 'Canvas.Connect', 'Connect'));
    for (const kind of appendKinds(this.#shape(item)?.kind ?? ShapeKind.Unknown)) {
      commands.push(entry(`append-${String(kind)}`, `Canvas.Append${String(kind)}`,
        kind === ShapeKind.Decision ? 'Append decision' : kind === ShapeKind.InputData ? 'Append input data' : 'Append knowledge source'));
    }
    if (this.#context.options?.drillDown === true && canDrillDown(this.#shape(item))) {
      commands.push(entry('drillDown', 'Canvas.DrillDown', 'Open decision logic', false));
    }
    commands.push(entry('copy', 'Canvas.Copy', 'Copy', false), entry('cut', 'Canvas.Cut', 'Cut'),
      ...tail.slice(0, 1), entry('duplicate', 'Canvas.Duplicate', 'Duplicate'), entry('delete', 'Canvas.Delete', 'Delete'),
      entry('removeDepiction', 'Canvas.RemoveDepiction', 'Remove from diagram'), ...tail.slice(1));
    return commands;
  }

  /**
   * The context menu's commands, matching BPMN: edit label, copy, cut, duplicate and delete on an
   * element, nothing on blank paper. The rest stay reachable through the toolbar and keyboard.
   */
  #menuCommands(item: string | null): ContextCommand[] {
    if (item === null) return [];
    const entry = (command: string, key: string, fallback: string): ContextCommand =>
      ({ command, label: this.#text(key, fallback), disabled: false });
    const commands = this.#context.readOnly ? [] : [entry('rename', 'Canvas.EditLabel', 'Edit label')];
    commands.push(entry('copy', 'Canvas.Copy', 'Copy'));
    if (!this.#context.readOnly) {
      commands.push(entry('cut', 'Canvas.Cut', 'Cut'), entry('duplicate', 'Canvas.Duplicate', 'Duplicate'),
        entry('delete', 'Canvas.Delete', 'Delete'));
    }
    return commands;
  }

  #openMenu(item: Item | null, clientX: number, clientY: number): void {
    const context = this.#context;
    if (item !== null && !context.selected.has(item.key)) this.#select([item.key]);
    if (context.options?.contextMenu === 2) return;
    if (context.options?.contextMenu === 1) {
      const generation = context.generation;
      void this.#selection.then((selected) => {
        if (!selected || context.signal.aborted || generation !== context.generation
          || (item !== null && !context.selected.has(item.key))) return;
        const bounds = context.host.parentElement?.getBoundingClientRect() ?? context.host.getBoundingClientRect();
        return context.bridge.contextMenuRequested({
          key: item?.key ?? null, x: clientX - bounds.left, y: clientY - bounds.top,
          commands: this.#menuCommands(item?.key ?? null), guard: context.guard,
        });
      });
      return;
    }
    this.#menu.open(clientX, clientY, this.#text('Canvas.Tools', 'Canvas tools'), this.#menuCommands(item?.key ?? null),
      (command) => { this.#action(command, item?.key ?? null); }, item?.element ?? context.host,
      this.#text('ContextMenu.Empty', 'Nothing to do here'));
  }

  #action(command: string, focused: string | null): void {
    const context = this.#context;
    const last = [...context.selected].at(-1) ?? focused;
    if (command.startsWith('append-') && last !== null) {
      this.#append(last, Number(command.slice(7)));
      return;
    }
    switch (command) {
      case 'rename':
        if (last !== null) this.#rename(last);
        return;
      case 'connect':
        if (last !== null && !context.readOnly) this.#startConnect(last);
        return;
      case 'drillDown':
        if (last !== null) void context.bridge.drillDown(last, context.guard);
        return;
      case 'inspect':
        if (last !== null) void context.bridge.inspect(last, this.#shape(last) === undefined ? 1 : 0, context.guard);
        return;
      default:
        this.#clipboard(command);
    }
  }

  #rename(key: string): void {
    const context = this.#context;
    if (context.readOnly) return;
    const shape = this.#shape(key);
    const edge = shape === undefined ? this.#edge(key) : undefined;
    const request = this.#labels.request(shape, edge);
    if (request === null) return;
    // The managed side checks the request against the guard of the selection the click just made.
    void this.#selection.then(() => context.bridge.labelEditRequested(request, context.guard));
  }

  readonly #doubleClick = (event: MouseEvent): void => {
    const context = this.#context;
    // Pointer capture retargets the click sequence to the host; resolve the item under the pointer.
    const item = this.#item(event.target) ?? this.#item(document.elementFromPoint(event.clientX, event.clientY));
    if (item === null || context.readOnly) return;
    const edge = this.#edge(item.key);
    if (event.shiftKey && edge !== undefined) {
      const points = indexed(edge.waypoints ?? []);
      const point = context.toLocal(event.clientX, event.clientY);
      const at = nearestSegment(points, point) + 1;
      void this.#commit({ kind: 'waypoints', keys: [item.key], points: [...points.slice(0, at), point, ...points.slice(at)] });
      return;
    }
    // As in BPMN, a double-click edits the label in place; inspect and drill-down stay on Enter,
    // Ctrl+Enter, the drill-down glyph and the context menu.
    event.preventDefault();
    this.#rename(item.key);
  };

  readonly #contextMenu = (event: MouseEvent): void => {
    if (event.target instanceof Element && event.target.closest('.dmn-canvas-context-menu,.dmn-menu,input,textarea,select') !== null) return;
    event.preventDefault();
    this.#pointerInside = true;
    this.#lastClient = { x: event.clientX, y: event.clientY };
    this.#openMenu(this.#item(event.target), event.clientX, event.clientY);
  };

  // Keyboard ---------------------------------------------------------------------------------

  readonly #keyDown = (event: KeyboardEvent): void => {
    const target = event.target instanceof Element ? event.target : null;
    if (event.isComposing || event.altKey) return;
    if (target?.closest('input,textarea,select,button,[contenteditable="true"],.dmn-canvas-context-menu') != null) return;
    const handle = target?.closest<SVGElement>('[data-dmn-handle]');
    if (handle != null && this.#handleKey(event, handle)) {
      event.preventDefault();
      event.stopPropagation();
      return;
    }
    const shortcut = resolveCanvasShortcut(event, this.#context.host, this.#context.options?.editing?.keyboard, this.#context.readOnly);
    if (shortcut === null) return;
    let handled = shortcut.blocked;
    const focused = this.#focused(target);
    if (!handled && shortcut.command.startsWith('append') && focused !== null) {
      const kind = shortcut.command === 'appendDecision' ? 1 : shortcut.command === 'appendInputData' ? 2 : 4;
      this.#append(focused, kind);
      handled = true;
    } else if (!handled && shortcut.command.startsWith('move') && shortcut.delta !== undefined) {
      const keys = [...this.#context.selected].filter((key) => this.#shape(key) !== undefined);
      if (keys.length > 0) {
        this.#commitMove(keys, shortcut.delta.x, shortcut.delta.y);
        handled = true;
      }
    }
    if (!handled) handled = this.#canvasKey(shortcut.event, target);
    if (handled) {
      event.preventDefault();
      event.stopPropagation();
    }
  };

  #handleKey(event: KeyboardEvent, handle: SVGElement): boolean {
    const context = this.#context;
    if (context.readOnly || event.ctrlKey || event.metaKey) return false;
    const kind = handle.getAttribute('data-dmn-handle') as HandleKind;
    const key = handle.getAttribute('data-key') ?? '';
    const index = Number(handle.getAttribute('data-index') ?? '0');
    const step = arrows[event.key];
    const shape = this.#shape(key);
    const edge = this.#edge(key);
    if (kind === 'remove' && (event.key === 'Enter' || event.key === ' ' || event.key === 'Spacebar')) {
      void this.#commit({ kind: 'delete', keys: [key] });
      return true;
    }
    if (kind === 'divider' && shape !== undefined && (event.key === 'ArrowUp' || event.key === 'ArrowDown')) {
      void this.#commit({ kind: 'divider', keys: [key], y: clampedDivider(context.view, shape,
        dividerY(shape) + (event.key === 'ArrowUp' ? -10 : 10)) });
      return true;
    }
    if (event.key === 'Enter' && (kind === 'connect' || kind === 'reconnect')) {
      if (kind === 'reconnect') {
        this.#reconnect = { key, index };
        this.#startConnect(edge?.sourceShapeKey ?? key);
      } else {
        this.#startConnect(key);
      }
      return true;
    }
    if (step === undefined) return false;
    switch (kind) {
      case 'resize': {
        const anchor = RESIZE_ANCHORS[index];
        if (shape?.bounds == null || anchor === undefined || !isResizable(shape.kind)) return false;
        this.#commitResize(key, constrainedServiceBounds(context.view, shape, resizeBounds(shape.bounds, anchor, step, shape.kind)));
        return true;
      }
      case 'label': {
        const box = labelBox(shape, edge);
        if (box === undefined) return false;
        void this.#commit({ kind: 'label', keys: [key], x: box.x + step.x, y: box.y + step.y, width: box.width, height: box.height });
        return true;
      }
      default:
        return false;
    }
  }

  #canvasKey(event: KeyboardEvent, target: Element | null): boolean {
    const context = this.#context;
    const focused = this.#focused(target);
    const selected = [...context.selected];
    const modifier = event.ctrlKey || event.metaKey;
    const key = event.key.length === 1 ? event.key.toLowerCase() : event.key;

    if (event.key === 'Escape') {
      context.cancel();
      void this.#selection.then(() => context.bridge.edit({ kind: 'cancel' }, context.guard)).catch(() => undefined);
      return true;
    }
    if (event.key === 'F10' && event.shiftKey || event.key === 'ContextMenu') {
      const element = focused === null ? null : context.a11y.element(focused);
      const box = (element ?? context.host).getBoundingClientRect();
      this.#openMenu(element === null || focused === null ? null : { key: focused, element }, box.left + box.width / 2, box.top + box.height / 2);
      return true;
    }
    if (modifier) {
      const command = { c: 'copy', x: 'cut', v: 'paste', d: 'duplicate', y: 'redo' }[key]
        ?? (key === 'z' ? event.shiftKey ? 'redo' : 'undo' : undefined);
      if (key === 'a') {
        this.#select([...visibleShapes(context.view), ...visibleEdges(context.view)].map((item) => item.key));
        return true;
      }
      if (event.key === 'Enter' && focused !== null && canDrillDown(this.#shape(focused)) && context.options?.drillDown === true) {
        void context.bridge.drillDown(focused, context.guard);
        return true;
      }
      if (command === undefined) return false;
      if (context.readOnly && !readOnlyEdits.has(command)) return true;
      this.#clipboard(command);
      return true;
    }
    if (event.key === 'F2') {
      const last = selected.at(-1) ?? focused;
      if (last !== null) this.#rename(last);
      return true;
    }
    if (event.key === 'Delete' || event.key === 'Backspace') {
      if (!context.readOnly && selected.length > 0) void this.#commit({ kind: 'delete', keys: selected });
      return true;
    }
    if (event.key === 'Enter') return this.#enter(target, focused);
    if (event.key === ' ' || event.key === 'Spacebar') {
      if (focused !== null) this.#select(event.shiftKey ? [...new Set([...selected, focused])] : [focused]);
      return true;
    }
    if (key === 'c' && !event.shiftKey) {
      const source = selected.at(-1) ?? focused;
      if (source !== null && !context.readOnly && this.#shape(source) !== undefined) this.#startConnect(source);
      return true;
    }
    const step = arrows[event.key];
    if (step !== undefined && event.shiftKey) {
      const keys = selected.filter((candidate) => this.#shape(candidate) !== undefined);
      if (!context.readOnly && keys.length > 0) {
        this.#commitMove(keys, step.x, step.y);
        return true;
      }
      // Without a handle, Shift+arrow on one selected connector nudges its label instead.
      const edge = selected.length === 1 ? this.#edge(selected[0] ?? null) : undefined;
      const box = edge !== undefined && (edge.labelBounds != null || edgeLabelText(edge) !== '') ? labelBox(undefined, edge) : undefined;
      if (!context.readOnly && box !== undefined) {
        void this.#commit({ kind: 'label', keys: [edge?.key ?? ''], x: box.x + step.x, y: box.y + step.y, width: box.width, height: box.height });
      }
      return true;
    }
    if (roving.has(event.key) && focused !== null) {
      context.a11y.move(focused, event.key as 'Home');
      return true;
    }
    return false;
  }

  #enter(target: Element | null, focused: string | null): boolean {
    const context = this.#context;
    const drill = target?.closest('[data-dmn-drill]')?.getAttribute('data-dmn-drill');
    if (drill != null) {
      void context.bridge.drillDown(drill, context.guard);
      return true;
    }
    const onItem = this.#item(target) !== null;
    if ((this.#connectSource !== null || this.#reconnect !== null) && focused !== null && onItem) {
      this.#connectTo(focused);
      return true;
    }
    const tool = context.options?.armedTool ?? null;
    if (tool !== null && !context.readOnly && !onItem) {
      const area = context.paper.getArea();
      this.#create(tool, { x: area.x + area.width / 2, y: area.y + area.height / 2 });
      return true;
    }
    if (focused === null || !onItem) return false;
    void context.bridge.inspect(focused, this.#shape(focused) === undefined ? 1 : 0, context.guard);
    return true;
  }
}
