import { edgeLabelBox } from '../graph/edge-label.js';
import { ShapeKind, type Bounds, type DiagramEdge, type DiagramShape, type Point } from '../interop/contracts.js';
import { clampedDivider, dividerY } from './service-container.js';

const SVG = 'http://www.w3.org/2000/svg';
/** BPMN's connect tool: a 7-unit disc 12 units off the shape's side, carrying a plus glyph. */
const CONNECT_OFFSET = 12;
const CONNECT_RADIUS = 7;
const RESIZE_SIZE = 8;
/** BPMN's connector ends: an invisible 9-unit grab area, so the line's own marker shows through. */
const ENDPOINT_RADIUS = 9;
/** BPMN's connector remove tool: a 7-unit disc 24 units along the route and 18 units off it. */
const REMOVE_DISTANCE = 24;
const REMOVE_OFFSET = 18;
const REMOVE_RADIUS = 7;

export type HandleKind = 'resize' | 'connect' | 'label' | 'reconnect' | 'remove' | 'divider';

export interface HandleSpec {
  readonly kind: HandleKind;
  readonly key: string;
  readonly index: number;
  readonly point: Point;
  readonly label: string;
  readonly range?: { readonly minimum: number; readonly maximum: number };
  /** A hover affordance rather than a tool on the selection. */
  readonly affordance?: boolean;
}

/** The eight resize anchors, in handle index order, as BPMN's resize tool lays them out. */
export const RESIZE_ANCHORS = ['nw', 'n', 'ne', 'e', 'se', 's', 'sw', 'w'] as const;
export type ResizeAnchor = typeof RESIZE_ANCHORS[number];

/** The smallest box a resizable container may shrink to. */
export const MIN_RESIZE: Readonly<Record<number, { readonly width: number; readonly height: number }>> = {
  [ShapeKind.DecisionService]: { width: 120, height: 80 },
  [ShapeKind.TextAnnotation]: { width: 40, height: 20 },
};

/** Decisions, inputs, knowledge models and sources keep the notation's size, as BPMN tasks do. */
export function isResizable(kind: number): boolean {
  return kind === ShapeKind.DecisionService || kind === ShapeKind.TextAnnotation;
}

/** The bounds a resize anchor dragged by delta produces; the opposite edges stay put. */
export function resizeBounds(bounds: Bounds, anchor: ResizeAnchor, delta: Point, kind: number): Bounds {
  const min = MIN_RESIZE[kind] ?? { width: 20, height: 20 };
  let left = bounds.x;
  let top = bounds.y;
  let right = bounds.x + bounds.width;
  let bottom = bounds.y + bounds.height;
  if (anchor.includes('w')) left = Math.min(left + delta.x, right - min.width);
  if (anchor.includes('e')) right = Math.max(right + delta.x, left + min.width);
  if (anchor.includes('n')) top = Math.min(top + delta.y, bottom - min.height);
  if (anchor.includes('s')) bottom = Math.max(bottom + delta.y, top + min.height);
  return { x: left, y: top, width: right - left, height: bottom - top };
}

function anchorPoint(bounds: Bounds, anchor: ResizeAnchor): Point {
  const x = anchor.includes('w') ? bounds.x : anchor.includes('e') ? bounds.x + bounds.width : bounds.x + bounds.width / 2;
  const y = anchor.includes('n') ? bounds.y : anchor.includes('s') ? bounds.y + bounds.height : bounds.y + bounds.height / 2;
  return { x, y };
}

/** The label box of an item: its own bounds, or a default box at an edge's midpoint. */
export function labelBox(shape: DiagramShape | undefined, edge: DiagramEdge | undefined): Bounds | undefined {
  if (shape?.labelBounds != null) return shape.labelBounds;
  if (edge === undefined) return undefined;
  return edgeLabelBox(edge);
}

/**
 * Where a connector's remove tool sits, as JointJS places BPMN's: `distance` along the route from
 * its source and `offset` to the left of the direction of travel there, so it stays above a line
 * drawn left to right.
 */
export function removePoint(points: readonly Point[]): Point | undefined {
  if (points.length < 2) return undefined;
  let remaining = REMOVE_DISTANCE;
  for (let index = 1; index < points.length; index++) {
    const from = points[index - 1] as Point;
    const to = points[index] as Point;
    const length = Math.hypot(to.x - from.x, to.y - from.y);
    if (length === 0) continue;
    const last = index === points.length - 1;
    if (remaining <= length || last) {
      const along = Math.min(remaining, length);
      const ux = (to.x - from.x) / length;
      const uy = (to.y - from.y) / length;
      return { x: from.x + ux * along + uy * REMOVE_OFFSET, y: from.y + uy * along - ux * REMOVE_OFFSET };
    }
    remaining -= length;
  }
  return undefined;
}

/** Writes an attribute only when it differs, so unchanged handles cause no style invalidation. */
function update(element: Element, name: string, value: string): void {
  if (element.getAttribute(name) !== value) element.setAttribute(name, value);
}

/** The tools a selected or hovered item offers, as on the BPMN canvas's context pad. */
export function handlesFor(
  shapes: readonly DiagramShape[],
  edges: readonly DiagramEdge[],
  selected: ReadonlySet<string>,
  hovered: string | null,
  text: (key: string, fallback: string) => string,
): HandleSpec[] {
  const result: HandleSpec[] = [];
  for (const shape of shapes) {
    const bounds = shape.bounds;
    if (bounds == null) continue;
    if (selected.has(shape.key)) {
      if (shape.kind === ShapeKind.DecisionService && shape.isCollapsed !== true) {
        result.push({ kind: 'divider', key: shape.key, index: 0,
          point: { x: bounds.x + bounds.width / 2, y: dividerY(shape) },
          range: { minimum: clampedDivider({ shapes }, shape, -Infinity), maximum: clampedDivider({ shapes }, shape, Infinity) },
          label: text('Canvas.ResizeDivider', 'Resize decision service compartments') });
      }
      if (isResizable(shape.kind)) {
        RESIZE_ANCHORS.forEach((anchor, index) => {
          result.push({ kind: 'resize', key: shape.key, index, point: anchorPoint(bounds, anchor), label: text('Canvas.Resize', 'Resize') });
        });
      }
      if (shape.labelBounds != null) {
        const box = shape.labelBounds;
        result.push({ kind: 'label', key: shape.key, index: 0, point: { x: box.x + box.width / 2, y: box.y + box.height / 2 }, label: text('Canvas.Label', 'Move label') });
      }
    }
    if (selected.has(shape.key) || hovered === shape.key) {
      result.push({
        kind: 'connect', key: shape.key, index: 0,
        point: shape.kind === ShapeKind.TextAnnotation
          ? { x: bounds.x - CONNECT_OFFSET, y: bounds.y + bounds.height / 2 }
          : { x: bounds.x + bounds.width + CONNECT_OFFSET, y: bounds.y + bounds.height / 2 },
        label: text('Canvas.Connect', 'Connect'), affordance: !selected.has(shape.key),
      });
    }
  }
  for (const edge of edges) {
    if (!selected.has(edge.key)) continue;
    // As on the BPMN canvas: invisible ends and a remove tool; the route is reshaped by dragging a
    // segment and the label by dragging the label itself.
    const points = edge.waypoints ?? [];
    for (const index of points.length < 2 ? [] : [0, points.length - 1]) {
      result.push({ kind: 'reconnect', key: edge.key, index, point: points[index] as Point, label: text('Canvas.Connect', 'Connect') });
    }
    const remove = removePoint(points);
    if (remove !== undefined) {
      result.push({ kind: 'remove', key: edge.key, index: 0, point: remove, label: text('Canvas.Delete', 'Delete') });
    }
  }
  return result;
}

/**
 * The SVG overlay of interactive handles, in model coordinates inside the paper's tool layer.
 *
 * Handles are reconciled by identity, so a focused handle keeps its node — and focus — when the
 * authoritative update moves it.
 */
export class HandleLayer {
  readonly #group: SVGGElement;
  readonly #preview: SVGPathElement;
  readonly #handles = new Map<string, SVGGraphicsElement>();

  public constructor(parent: SVGElement) {
    this.#group = document.createElementNS(SVG, 'g');
    this.#group.setAttribute('class', 'dmn-canvas-tools');
    this.#preview = document.createElementNS(SVG, 'path');
    this.#preview.setAttribute('class', 'dmn-connect-preview');
    this.#preview.setAttribute('aria-hidden', 'true');
    this.#preview.setAttribute('pointer-events', 'none');
    this.#preview.style.display = 'none';
    this.#group.append(this.#preview);
    parent.append(this.#group);
  }

  public get element(): SVGGElement {
    return this.#group;
  }

  #create(handle: HandleSpec): SVGGraphicsElement {
    if (handle.kind === 'connect') {
      const tool = document.createElementNS(SVG, 'g');
      const disc = document.createElementNS(SVG, 'circle');
      disc.setAttribute('class', 'dmn-connect-tool__button');
      disc.setAttribute('r', String(CONNECT_RADIUS));
      const glyph = document.createElementNS(SVG, 'path');
      glyph.setAttribute('class', 'dmn-connect-tool__glyph');
      glyph.setAttribute('d', 'M -3 0 L 3 0 M 0 -3 L 0 3');
      glyph.setAttribute('pointer-events', 'none');
      tool.append(disc, glyph);
      return tool;
    }
    if (handle.kind === 'remove') {
      const tool = document.createElementNS(SVG, 'g');
      const disc = document.createElementNS(SVG, 'circle');
      disc.setAttribute('class', 'dmn-remove-tool__button');
      disc.setAttribute('r', String(REMOVE_RADIUS));
      const glyph = document.createElementNS(SVG, 'path');
      glyph.setAttribute('class', 'dmn-remove-tool__glyph');
      glyph.setAttribute('d', 'M -3 -3 3 3 M -3 3 3 -3');
      glyph.setAttribute('pointer-events', 'none');
      tool.append(disc, glyph);
      return tool;
    }
    if (handle.kind === 'resize') {
      const anchor = RESIZE_ANCHORS[handle.index] ?? 'se';
      const box = document.createElementNS(SVG, 'rect');
      box.setAttribute('width', String(RESIZE_SIZE));
      box.setAttribute('height', String(RESIZE_SIZE));
      box.setAttribute('data-anchor', anchor);
      box.style.cursor = `${anchor}-resize`;
      return box;
    }
    if (handle.kind === 'divider') {
      const box = document.createElementNS(SVG, 'rect');
      box.setAttribute('width', '40');
      box.setAttribute('height', '8');
      box.style.cursor = 'ns-resize';
      return box;
    }
    return document.createElementNS(SVG, 'circle');
  }

  public render(handles: readonly HandleSpec[], scale: number): void {
    const unit = 1 / Math.max(scale, 0.01);
    const wanted = new Set<string>();
    for (const handle of handles) {
      const id = `${handle.kind}:${handle.key}:${String(handle.index)}`;
      wanted.add(id);
      let element = this.#handles.get(id);
      if (element === undefined) {
        element = this.#create(handle);
        element.setAttribute('data-dmn-handle', handle.kind);
        element.setAttribute('data-key', handle.key);
        element.setAttribute('data-index', String(handle.index));
        element.setAttribute('tabindex', handle.affordance === true ? '-1' : '0');
        element.setAttribute('role', handle.kind === 'divider' ? 'separator' : 'button');
        if (handle.kind === 'divider') element.setAttribute('aria-orientation', 'horizontal');
        this.#handles.set(id, element);
        this.#group.append(element);
      }
      const extra = handle.kind === 'connect'
        ? ` dmn-connect-tool${handle.affordance === true ? ' dmn-connect-handle' : ''}`
        : handle.kind === 'resize' ? ' dmn-resize-tool'
          : handle.kind === 'remove' ? ' dmn-remove-tool'
            : handle.kind === 'reconnect' ? ' dmn-endpoint-handle' : '';
      update(element, 'class', `dmn-handle dmn-handle--${handle.kind}${extra}`);
      update(element, 'aria-label', handle.label);
      if (handle.kind === 'connect' || handle.kind === 'remove') {
        update(element, 'transform', `translate(${String(handle.point.x)},${String(handle.point.y)})`);
      } else if (handle.kind === 'resize') {
        update(element, 'x', String(handle.point.x - RESIZE_SIZE / 2));
        update(element, 'y', String(handle.point.y - RESIZE_SIZE / 2));
      } else if (handle.kind === 'divider') {
        update(element, 'x', String(handle.point.x - 20));
        update(element, 'y', String(handle.point.y - 4));
        update(element, 'aria-valuenow', String(handle.point.y));
        update(element, 'aria-valuemin', String(handle.range?.minimum ?? handle.point.y));
        update(element, 'aria-valuemax', String(handle.range?.maximum ?? handle.point.y));
      } else if (handle.kind === 'reconnect') {
        update(element, 'cx', String(handle.point.x));
        update(element, 'cy', String(handle.point.y));
        update(element, 'r', String(ENDPOINT_RADIUS));
      } else {
        update(element, 'cx', String(handle.point.x));
        update(element, 'cy', String(handle.point.y));
        update(element, 'r', String(5 * unit));
        const stroke = String(1.5 * unit);
        if (element.style.strokeWidth !== stroke) element.style.strokeWidth = stroke;
      }
    }
    for (const [id, element] of this.#handles) {
      if (wanted.has(id)) continue;
      element.remove();
      this.#handles.delete(id);
    }
  }

  public find(kind: HandleKind, key: string, index: number): SVGGraphicsElement | undefined {
    return this.#handles.get(`${kind}:${key}:${String(index)}`);
  }

  /** The provisional connection drawn while a connect gesture is in progress. */
  public showPreview(points: readonly Point[] | null): void {
    if (points === null || points.length < 2) {
      this.#preview.style.display = 'none';
      return;
    }
    this.#preview.style.display = '';
    this.#preview.setAttribute('d', points.map((point, index) => `${index === 0 ? 'M' : 'L'} ${String(point.x)} ${String(point.y)}`).join(' '));
  }

  public destroy(): void {
    this.#group.remove();
    this.#handles.clear();
  }
}