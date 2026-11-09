import { ShapeKind, type Bounds, type CanvasEdgeEdit, type DiagramEdge, type DiagramShape, type DiagramView, type Point } from '../interop/contracts.js';
import { boundaryPoint, center } from '../routing/boundary.js';
import { scalePoint } from '../shapes/geometry.js';
import { clampedDivider, dividerY, grownService, movingKeys, overlappingServices } from './service-container.js';

/**
 * Provisional geometry for in-progress gestures.
 *
 * Previews are whole views run through the same projection and keyed renderer as authoritative
 * updates, so the preview and the accepted result are drawn by identical code. When Blazor's update
 * equals the preview, the renderer finds equal signatures and touches nothing.
 */
function shift(point: Point, dx: number, dy: number): Point {
  return { x: point.x + dx, y: point.y + dy };
}

function shiftBox(box: Bounds | null | undefined, dx: number, dy: number): Bounds | null {
  return box == null ? null : { ...box, x: box.x + dx, y: box.y + dy };
}

function withEdges(view: DiagramView, map: (edge: DiagramEdge) => DiagramEdge): DiagramView {
  return { ...view, edges: (view.edges ?? []).map(map) };
}

type ShapeLookup = ReadonlyMap<string, DiagramShape>;

/** Drawn shapes by key, first occurrence wins like a linear search would. */
function drawnShapes(view: DiagramView): ShapeLookup {
  const result = new Map<string, DiagramShape>();
  for (const shape of view.shapes ?? []) {
    if (shape.isListedInputData !== true && !result.has(shape.key)) result.set(shape.key, shape);
  }
  return result;
}

function anchoredEnds(view: DiagramView, shapes: ShapeLookup, edge: DiagramEdge, source: boolean, target: boolean): DiagramEdge {
  const points = [...(edge.waypoints ?? [])];
  if (points.length < 2) return edge;
  const from = edge.sourceShapeKey == null ? undefined : shapes.get(edge.sourceShapeKey);
  const to = edge.targetShapeKey == null ? undefined : shapes.get(edge.targetShapeKey);
  const straight = points.length === 2 && from?.bounds != null && to?.bounds != null;
  const alternative = view.useAlternativeInputDataShape === true;
  const last = points.length - 1;
  if ((source || straight) && from?.bounds != null) {
    const toward = points.length > 2 ? points[1] as Point : to?.bounds != null ? center(to.bounds) : points[last] as Point;
    points[0] = boundaryPoint(from.kind, from.bounds, toward, alternative);
  }
  if ((target || straight) && to?.bounds != null) {
    const toward = points.length > 2 ? points[last - 1] as Point : from?.bounds != null ? center(from.bounds) : points[0] as Point;
    points[last] = boundaryPoint(to.kind, to.bounds, toward, alternative);
  }
  return { ...edge, waypoints: points };
}

/**
 * Grows stationary services around moved member decisions that cross their outer border, as the C# container
 * placement does on commit, so the preview equals the authoritative result.
 */
function growServices(before: DiagramView, shapes: DiagramShape[], keys: ReadonlySet<string>, grown: Set<string>): DiagramShape[] {
  let result = shapes;
  for (const shape of shapes) {
    if (!keys.has(shape.key) || shape.kind !== ShapeKind.Decision || shape.bounds == null) continue;
    const bounds = shape.bounds;
    const overlapping = overlappingServices({ ...before, shapes: result }, bounds);
    const service = overlapping[0];
    if (overlapping.length !== 1 || service === undefined || keys.has(service.key)) continue;
    const original = (before.shapes ?? []).find((item) => item.key === service.key);
    const member = [...original?.outputDecisionKeys ?? [], ...original?.internalDecisionKeys ?? []].includes(shape.key);
    const next = member ? grownService(service, bounds) : null;
    const box = service.bounds;
    if (next === null || box == null || (next.x === box.x && next.y === box.y
      && next.width === box.width && next.height === box.height)) continue;
    const divider = service.decisionServiceDividerWaypoints;
    const split = dividerY(service);
    const replacement: DiagramShape = {
      ...service,
      bounds: next,
      decisionServiceDividerWaypoints: divider != null && divider.length >= 2
        ? [{ x: next.x, y: split }, { x: next.x + next.width, y: split }] : divider ?? null,
    };
    result = result.map((item) => item === service ? replacement : item);
    grown.add(service.key);
  }
  return result;
}

/** Moves shapes by a delta; connected requirement ends follow the moved outlines, enclosed edges move whole. */
export function moveView(view: DiagramView, keys: ReadonlySet<string>, dx: number, dy: number): DiagramView {
  if (dx === 0 && dy === 0) return view;
  keys = movingKeys(view, [...keys]);
  const shapes = (view.shapes ?? []).map((shape): DiagramShape => keys.has(shape.key)
    ? {
      ...shape,
      bounds: shiftBox(shape.bounds, dx, dy),
      labelBounds: shiftBox(shape.labelBounds, dx, dy),
      decisionServiceDividerWaypoints: shape.decisionServiceDividerWaypoints?.map((point) => shift(point, dx, dy)) ?? null,
    }
    : shape);
  const grown = new Set<string>();
  const moved: DiagramView = { ...view, shapes: growServices(view, shapes, keys, grown) };
  const lookup = drawnShapes(moved);
  return withEdges(moved, (edge) => {
    const source = keys.has(edge.sourceShapeKey ?? '');
    const target = keys.has(edge.targetShapeKey ?? '');
    if (!source && !target) {
      const from = grown.has(edge.sourceShapeKey ?? '');
      const to = grown.has(edge.targetShapeKey ?? '');
      return from || to ? anchoredEnds(moved, lookup, edge, from, to) : edge;
    }
    if (source && target) {
      return {
        ...edge,
        labelBounds: shiftBox(edge.labelBounds, dx, dy),
        waypoints: (edge.waypoints ?? []).map((point) => shift(point, dx, dy)),
      };
    }
    return anchoredEnds(moved, lookup, edge, source, target);
  });
}

/** Resizes one shape; service dividers clamp around members and attached ends follow the outline. */
export function resizeView(view: DiagramView, key: string, next: Bounds): DiagramView {
  const originalShape = (view.shapes ?? []).find((shape) => shape.key === key);
  const original = originalShape?.bounds;
  if (original == null || originalShape === undefined) return view;
  const split = clampedDivider(view, { ...originalShape, bounds: next }, dividerY(originalShape));
  const shapes = (view.shapes ?? []).map((shape): DiagramShape => shape.key === key
    ? {
      ...shape,
      bounds: next,
      decisionServiceDividerWaypoints: shape.kind === 5 && shape.isCollapsed !== true && (shape.decisionServiceDividerWaypoints?.length ?? 0) >= 2
        ? [{ x: next.x, y: split }, { x: next.x + next.width, y: split }]
        : shape.decisionServiceDividerWaypoints?.map((point) => scalePoint(point, original, next)) ?? null,
    }
    : shape);
  const resized: DiagramView = { ...view, shapes };
  const lookup = drawnShapes(resized);
  return withEdges(resized, (edge) => edge.sourceShapeKey !== key && edge.targetShapeKey !== key
    ? edge
    : anchoredEnds(resized, lookup, edge, edge.sourceShapeKey === key, edge.targetShapeKey === key));
}

export function dividerView(view: DiagramView, key: string, y: number): DiagramView {
  return { ...view, shapes: (view.shapes ?? []).map((shape) => shape.key === key && shape.bounds != null
    ? { ...shape, decisionServiceDividerWaypoints: [
      { x: shape.bounds.x, y }, { x: shape.bounds.x + shape.bounds.width, y },
    ] } : shape) };
}

function samePoint(a: Point, b: Point | undefined): boolean {
  return a.x === b?.x && a.y === b.y;
}

/** The incident edges whose waypoints a gesture changed, for the atomic commit. */
export function changedEdges(before: DiagramView, after: DiagramView): CanvasEdgeEdit[] {
  const original = new Map((before.edges ?? []).map((edge) => [edge.key, edge.waypoints ?? []]));
  const result: CanvasEdgeEdit[] = [];
  for (const edge of after.edges ?? []) {
    const points = edge.waypoints ?? [];
    const old = original.get(edge.key);
    if (old?.length !== points.length
      || points.every((point, index) => samePoint(point, old[index]))) continue;
    result.push({ key: edge.key, points: points.map((point, index) => ({ x: point.x, y: point.y, originalIndex: index })) });
  }
  return result;
}
export function waypointsView(view: DiagramView, key: string, points: readonly Point[]): DiagramView {
  return withEdges(view, (edge) => edge.key === key ? { ...edge, waypoints: points.map((point) => ({ x: point.x, y: point.y })) } : edge);
}

export function labelView(view: DiagramView, key: string, bounds: Bounds): DiagramView {
  return {
    ...withEdges(view, (edge) => edge.key === key ? { ...edge, labelBounds: bounds } : edge),
    shapes: (view.shapes ?? []).map((shape) => shape.key === key ? { ...shape, labelBounds: bounds } : shape),
  };
}
