import {
  EdgeKind, LogicKind, ShapeKind, type Bounds, type DiagramEdge, type DiagramShape, type DiagramView, type Point,
} from '../interop/contracts.js';
import { iconById, iconFor, iconTransform } from '../icons/registry.js';
import { edgeLabelBox, edgeLabelText } from './edge-label.js';
import type { FontMetricsProvider } from '../labels/font-metrics.js';
import { layoutLabel, toLabelAttrs } from '../labels/label-layout.js';
import { requirementStyle } from '../markers/requirement-markers.js';
import * as constants from '../shapes/constants.js';
import { collapsedMarkPath, dividerPath, inputArrowPath, outlinePath } from '../shapes/geometry.js';
import { accessibleName, type CanvasText } from '../a11y/accessible-name.js';

/** One JointJS cell the document should contain, with a signature for change detection. */
export interface CellSpec {
  readonly id: string;
  readonly type: 'dmn.Node' | 'dmn.Label' | 'dmn.Requirement';
  /** The DMN item the cell belongs to; label cells name their owner. */
  readonly key: string;
  readonly props: Readonly<Record<string, unknown>>;
  readonly signature: string;
}

export interface ProjectionOptions {
  readonly metrics: FontMetricsProvider;
  /** Whether decisions with logic show the drill-down affordance. */
  readonly drillDown: boolean;
  readonly text?: CanvasText;
}

const fallbackText: CanvasText = (_key, fallback) => fallback;
const shapeKindNames = ['unknown', 'decision', 'input data', 'business knowledge model', 'knowledge source',
  'decision service', 'text annotation'];
const edgeKindNames = ['unknown relationship', 'information requirement', 'knowledge requirement',
  'authority requirement', 'association'];
const logicTypes = ['', 'DecisionTable', 'LiteralExpression', ''];

export function isBounds(value: Bounds | null | undefined): value is Bounds {
  return value !== null && value !== undefined
    && Number.isFinite(value.x) && Number.isFinite(value.y)
    && Number.isFinite(value.width) && Number.isFinite(value.height)
    && value.width >= 0 && value.height >= 0;
}

export function visibleShapes(view: DiagramView): DiagramShape[] {
  return (view.shapes ?? []).filter((shape) => shape.isListedInputData !== true && isBounds(shape.bounds));
}

export function visibleEdges(view: DiagramView): DiagramEdge[] {
  return (view.edges ?? []).filter((edge) => (edge.waypoints?.length ?? 0) >= 2
    && (edge.waypoints ?? []).every((point) => Number.isFinite(point.x) && Number.isFinite(point.y)));
}

export function shapeName(shape: DiagramShape): string {
  return [shape.label, shape.name, shape.semanticId, shape.shapeId, shapeKindNames[shape.kind]]
    .find((value) => value !== null && value !== undefined && value.length > 0) ?? 'DMN element';
}

export function cellId(kind: 'shape' | 'edge', key: string, decoration?: string): string {
  return `${kind}:${encodeURIComponent(key)}${decoration === undefined ? '' : `:${decoration}`}`;
}

/** Whether a shape is a decision the host can open in a logic editor. */
export function canDrillDown(shape: DiagramShape | undefined): boolean {
  return shape?.kind === ShapeKind.Decision && (shape.logicKind ?? LogicKind.None) !== LogicKind.None;
}

/** Inputs listed inside decisions instead of being drawn, keyed by decision. */
export function listedInputsByDecision(view: DiagramView): Map<string, DiagramShape[]> {
  const shapes = view.shapes ?? [];
  const inputs = new Map(shapes.filter((shape) => shape.kind === ShapeKind.InputData && shape.isListedInputData === true)
    .map((shape) => [shape.key, shape]));
  const decisions = new Set(shapes.filter((shape) => shape.kind === ShapeKind.Decision).map((shape) => shape.key));
  const result = new Map<string, DiagramShape[]>();
  const seen = new Set<string>();
  for (const edge of view.edges ?? []) {
    if (edge.kind !== EdgeKind.InformationRequirement || edge.sourceShapeKey == null || edge.targetShapeKey == null) continue;
    const input = inputs.get(edge.sourceShapeKey);
    if (input === undefined || !decisions.has(edge.targetShapeKey)) continue;
    const pair = `${input.key}\u0000${edge.targetShapeKey}`;
    if (seen.has(pair)) continue;
    seen.add(pair);
    const items = result.get(edge.targetShapeKey) ?? [];
    items.push(input);
    result.set(edge.targetShapeKey, items);
  }
  return result;
}

/** The area every drawn item covers, or null for an empty diagram. */
export function contentBounds(view: DiagramView): Bounds | null {
  const points: Point[] = [];
  const addBox = (box: Bounds): void => {
    points.push({ x: box.x, y: box.y }, { x: box.x + box.width, y: box.y + box.height });
  };
  for (const shape of visibleShapes(view)) {
    if (isBounds(shape.bounds)) addBox(shape.bounds);
    if (isBounds(shape.labelBounds)) addBox(shape.labelBounds);
  }
  for (const edge of visibleEdges(view)) {
    points.push(...(edge.waypoints ?? []));
    if (isBounds(edge.labelBounds)) addBox(edge.labelBounds);
  }
  if (points.length === 0) return null;
  const minX = Math.min(...points.map((point) => point.x));
  const minY = Math.min(...points.map((point) => point.y));
  const maxX = Math.max(...points.map((point) => point.x));
  const maxY = Math.max(...points.map((point) => point.y));
  return { x: minX, y: minY, width: Math.max(maxX - minX, 1), height: Math.max(maxY - minY, 1) };
}

function spec(id: string, type: CellSpec['type'], key: string, props: Record<string, unknown>): CellSpec {
  return { id, type, key, props, signature: JSON.stringify(props) };
}

function zOf(kind: number): number {
  return kind === ShapeKind.DecisionService ? 2 : 3;
}

function nodeSpec(shape: DiagramShape, view: DiagramView, listed: readonly DiagramShape[], options: ProjectionOptions): CellSpec {
  const bounds = shape.bounds as Bounds;
  const { width, height } = bounds;
  const name = shapeName(shape);
  const alternative = view.useAlternativeInputDataShape === true;
  const kind = shape.kind;
  const unfilled = kind === ShapeKind.DecisionService;
  const decor: string[] = [];
  if (kind === ShapeKind.DecisionService && shape.isCollapsed === true) decor.push(collapsedMarkPath(width, height));
  if (kind === ShapeKind.DecisionService && shape.isCollapsed !== true) {
    decor.push(dividerPath(shape.decisionServiceDividerWaypoints ?? [], bounds));
  }

  const listedTop = height * 0.42;
  if (kind === ShapeKind.Decision && listed.length > 0) decor.push(`M 0 ${String(listedTop)} H ${String(width)}`);

  const external = isBounds(shape.labelBounds);
  const labelAlign = kind === ShapeKind.TextAnnotation
    ? 'top-left'
    : kind === ShapeKind.DecisionService && shape.isCollapsed !== true ? 'top' : 'center';
  const labelHeight = kind === ShapeKind.Decision && listed.length > 0 ? listedTop : height;
  const label = layoutLabel(external ? '' : name, width, labelHeight, options.metrics, labelAlign);
  const listedLayout = listed.length === 0
    ? null
    : { text: listed.map(shapeName).join('\n'), lineHeight: (height - listedTop) / listed.length };

  const logicIcon = kind === ShapeKind.Decision ? iconFor('logic', logicTypes[shape.logicKind ?? 0] ?? '') : undefined;
  const drill = options.drillDown && canDrillDown(shape);
  const drillIcon = iconById('drill-down');
  const drillX = width - constants.DRILL_SIZE - constants.GLYPH_INSET;
  const drillY = height - constants.DRILL_SIZE - constants.GLYPH_INSET;

  return spec(cellId('shape', shape.key), 'dmn.Node', shape.key, {
    position: { x: bounds.x, y: bounds.y },
    size: { width, height },
    z: zOf(kind),
    dmnKey: shape.key,
    dmnKind: 0,
    dmnShapeKind: kind,
    dmnClass: `dmn-shape dmn-shape--${(shapeKindNames[kind] ?? 'unknown').replaceAll(' ', '-')}`,
    attrs: {
      root: {
        role: 'graphics-symbol',
        'data-dmn-key': shape.key,
        'data-dmn-type': 'shape',
        'data-dmn-kind': shapeKindNames[kind] ?? 'unknown',
        'data-dmn-element-kind': '0',
        'data-dmn-shape-kind': String(kind),
        'data-dmn-logic': String(shape.logicKind ?? 0),
        'aria-label': accessibleName(shape, false, options.text ?? fallbackText),
        'aria-roledescription': shapeKindNames[kind] ?? 'element',
      },
      hit: { pointerEvents: kind === ShapeKind.TextAnnotation ? 'all' : 'none' },
      body: {
        d: outlinePath(kind, width, height, alternative),
        fill: unfilled || kind === ShapeKind.TextAnnotation ? 'none' : constants.FILL,
        strokeWidth: kind === ShapeKind.DecisionService ? constants.STROKE_THICK : constants.STROKE_THIN,
        strokeDasharray: kind === ShapeKind.Unknown ? '6 4' : null,
      },
      decor: { d: decor.filter((part) => part !== '').join(' ') || 'M 0 0' },
      arrow: { d: kind === ShapeKind.InputData && alternative ? inputArrowPath(width, height) : 'M 0 0' },
      logic: logicIcon === undefined
        ? { d: 'M 0 0', transform: null }
        : { d: logicIcon.pathData, transform: iconTransform(constants.GLYPH_INSET, constants.GLYPH_INSET, constants.GLYPH_SIZE) },
      label: toLabelAttrs(label),
      listed: listedLayout === null
        ? { text: '' }
        : {
          text: listedLayout.text,
          x: width / 2,
          y: listedTop + listedLayout.lineHeight / 2,
          lineHeight: listedLayout.lineHeight,
          textAnchor: 'middle',
          textVerticalAnchor: 'middle',
          fontSize: constants.LABEL_FONT_SIZE,
          fontFamily: constants.LABEL_FONT_FAMILY,
        },
      drill: drill
        ? {
          display: null,
          transform: `translate(${String(drillX)},${String(drillY)})`,
          tabindex: -1,
          role: 'button',
          'data-dmn-drill': shape.key,
        }
        : { display: 'none', transform: null, tabindex: null, role: null, 'data-dmn-drill': null },
      drillHit: { width: constants.DRILL_SIZE, height: constants.DRILL_SIZE, rx: 2 },
      drillIcon: drillIcon === undefined
        ? { d: 'M 0 0' }
        : { d: drillIcon.pathData, transform: `scale(${String(constants.DRILL_SIZE / 24)})`, strokeWidth: 1.5 / (constants.DRILL_SIZE / 24) },
    },
  });
}

function labelSpec(id: string, ownerKey: string, text: string, bounds: Bounds, metrics: FontMetricsProvider, edge = false): CellSpec {
  const layout = layoutLabel(text, bounds.width, bounds.height, metrics);
  return spec(id, 'dmn.Label', ownerKey, {
    position: { x: bounds.x, y: bounds.y },
    size: { width: bounds.width, height: bounds.height },
    z: 5,
    dmnDecorFor: ownerKey,
    attrs: { root: { 'data-dmn-label-for': ownerKey, ...edge ? { 'data-dmn-edge-label': '' } : {} }, label: toLabelAttrs(layout) },
  });
}

function edgeSpec(edge: DiagramEdge, options: ProjectionOptions): CellSpec {
  const points = edge.waypoints ?? [];
  const first = points[0] as Point;
  const last = points.at(-1) as Point;
  const style = requirementStyle(edge.kind, edge.associationDirection ?? 0);
  return spec(cellId('edge', edge.key), 'dmn.Requirement', edge.key, {
    source: { x: first.x, y: first.y },
    target: { x: last.x, y: last.y },
    vertices: points.slice(1, -1).map((point) => ({ x: point.x, y: point.y })),
    connector: { name: 'straight' },
    z: 4,
    dmnKey: edge.key,
    dmnKind: 1,
    dmnEdgeKind: edge.kind,
    dmnClass: 'dmn-edge',
    attrs: {
      root: {
        role: 'graphics-symbol',
        'data-dmn-key': edge.key,
        'data-dmn-type': 'edge',
        'data-dmn-kind': edgeKindNames[edge.kind] ?? 'unknown relationship',
        'data-dmn-element-kind': '1',
        'aria-label': accessibleName(edge, true, options.text ?? fallbackText),
        'aria-roledescription': edgeKindNames[edge.kind] ?? 'relationship',
      },
      line: {
        strokeDasharray: style.strokeDasharray,
        strokeLinecap: style.strokeLinecap,
        sourceMarker: style.sourceMarker,
        targetMarker: style.targetMarker,
      },
    },
  });
}

interface CachedItem<T> {
  item: T;
  context: string;
  input: string;
  readonly specs: readonly CellSpec[];
}

function shapeSpecs(shape: DiagramShape, view: DiagramView, listed: readonly DiagramShape[], options: ProjectionOptions): CellSpec[] {
  const specs = [nodeSpec(shape, view, listed, options)];
  if (isBounds(shape.labelBounds)) {
    specs.push(labelSpec(cellId('shape', shape.key, 'label'), shape.key, shapeName(shape), shape.labelBounds, options.metrics));
  }
  return specs;
}

function edgeSpecs(edge: DiagramEdge, options: ProjectionOptions): CellSpec[] {
  const specs = [edgeSpec(edge, options)];
  const text = edgeLabelText(edge);
  // An edge without label bounds still shows its text, at a view-only box on the route's midpoint.
  const box = text === '' ? undefined : edgeLabelBox(edge);
  if (isBounds(box)) {
    specs.push(labelSpec(cellId('edge', edge.key, 'label'), edge.key, text, box, options.metrics, true));
  }
  return specs;
}

/**
 * Projects views while remembering each item's specs.
 *
 * A gesture preview replaces only the items it changes, so every other shape and edge is the same
 * object as in the previous pass and reuses its specs without wrapping labels or building
 * signatures again. Fresh but equal items from Blazor are recognized by their serialized input,
 * which is far smaller than the cell properties it produces.
 */
export class ViewProjector {
  readonly #options: ProjectionOptions;
  #shapes = new Map<string, CachedItem<DiagramShape>>();
  #edges = new Map<string, CachedItem<DiagramEdge>>();

  public constructor(options: ProjectionOptions) {
    this.#options = options;
  }

  public get options(): ProjectionOptions {
    return this.#options;
  }

  /**
   * Projects a view, reusing cached specs for items whose content is unchanged. Pass
   * `trustReferences` only for views whose items are never mutated in place (e.g. previews derived
   * from a previous view), letting identical references skip the content comparison.
   */
  public project(view: DiagramView, trustReferences = false): CellSpec[] {
    const listed = listedInputsByDecision(view);
    const alternative = view.useAlternativeInputDataShape === true ? '1' : '0';
    const specs: CellSpec[] = [];
    const shapes = new Map<string, CachedItem<DiagramShape>>();
    for (const shape of visibleShapes(view)) {
      const items = listed.get(shape.key) ?? [];
      const context = items.length === 0 ? alternative : `${alternative}\u0000${items.map(shapeName).join('\u0000')}`;
      const entry = reuse(this.#shapes.get(shape.key), shape, context, trustReferences)
        ?? { item: shape, context, input: JSON.stringify(shape), specs: shapeSpecs(shape, view, items, this.#options) };
      shapes.set(shape.key, entry);
      specs.push(...entry.specs);
    }
    const edges = new Map<string, CachedItem<DiagramEdge>>();
    for (const edge of visibleEdges(view)) {
      const entry = reuse(this.#edges.get(edge.key), edge, '', trustReferences)
        ?? { item: edge, context: '', input: JSON.stringify(edge), specs: edgeSpecs(edge, this.#options) };
      edges.set(edge.key, entry);
      specs.push(...entry.specs);
    }
    this.#shapes = shapes;
    this.#edges = edges;
    return specs;
  }
}

function reuse<T>(entry: CachedItem<T> | undefined, item: T, context: string, trustReferences: boolean): CachedItem<T> | null {
  if (entry?.context !== context) return null;
  if (trustReferences && entry.item === item) return entry;
  const input = JSON.stringify(item);
  if (entry.input !== input) return null;
  entry.item = item;
  return entry;
}

/**
 * Projects the managed DRD view into cell specifications.
 *
 * Pure and deterministic: the same view always yields the same specs and signatures, which is
 * what lets the renderer leave unchanged cells untouched.
 */
export function projectView(view: DiagramView, options: ProjectionOptions): CellSpec[] {
  return new ViewProjector(options).project(view);
}
