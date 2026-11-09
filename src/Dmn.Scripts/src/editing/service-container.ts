import { ShapeKind, type Bounds, type DiagramShape, type DiagramView } from '../interop/contracts.js';
import { contains } from './rubber-band.js';
import { validateDmnContainer } from '../rules/dmn-relationship-rules.js';

export const SERVICE_PADDING = 10;
export const SERVICE_TITLE = 30;
export const SERVICE_REGION_MIN = 80;

/** Explicit membership, not geometric overlap, determines which decisions move with a service. */
export function movingKeys(view: DiagramView, keys: readonly string[]): Set<string> {
  const result = new Set(keys);
  for (const shape of view.shapes ?? []) {
    if (!result.has(shape.key) || shape.kind !== ShapeKind.DecisionService) continue;
    for (const key of [...shape.outputDecisionKeys ?? [], ...shape.internalDecisionKeys ?? []]) result.add(key);
  }
  return result;
}

export function dividerY(shape: DiagramShape): number {
  return shape.decisionServiceDividerWaypoints?.[0]?.y
    ?? (shape.bounds === null || shape.bounds === undefined ? 0 : shape.bounds.y + shape.bounds.height / 2);
}

function members(view: DiagramView, keys: readonly string[] | undefined): Bounds[] {
  const selected = new Set(keys);
  return (view.shapes ?? []).filter((shape) => selected.has(shape.key) && shape.bounds != null)
    .map((shape) => shape.bounds as Bounds);
}

/** Divider motion never crosses a member or changes its semantic compartment. */
export function clampedDivider(view: DiagramView, shape: DiagramShape, requested: number): number {
  const bounds = shape.bounds;
  if (bounds == null) return requested;
  const outputs = members(view, shape.outputDecisionKeys);
  const internals = members(view, shape.internalDecisionKeys);
  const minimum = Math.max(bounds.y + SERVICE_TITLE + SERVICE_REGION_MIN,
    ...outputs.map((box) => box.y + box.height + SERVICE_PADDING));
  const maximum = Math.min(bounds.y + bounds.height - SERVICE_REGION_MIN,
    ...internals.map((box) => box.y - SERVICE_PADDING));
  return minimum > maximum ? dividerY(shape) : Math.max(minimum, Math.min(maximum, requested));
}

/** Resizing a service cannot clip its members or scale their dimensions. */
export function constrainedServiceBounds(view: DiagramView, shape: DiagramShape, next: Bounds): Bounds {
  if (shape.kind !== ShapeKind.DecisionService || shape.isCollapsed === true || shape.bounds == null) return next;
  const children = members(view, [...shape.outputDecisionKeys ?? [], ...shape.internalDecisionKeys ?? []]);
  const left = Math.min(next.x, ...children.map((box) => box.x - SERVICE_PADDING));
  const top = Math.min(next.y, ...children.map((box) => box.y - SERVICE_TITLE));
  const right = Math.max(next.x + Math.max(next.width, SERVICE_PADDING * 2),
    ...children.map((box) => box.x + box.width + SERVICE_PADDING));
  const bottom = Math.max(next.y + Math.max(next.height, SERVICE_REGION_MIN * 2 + SERVICE_TITLE),
    ...children.map((box) => box.y + box.height + SERVICE_PADDING));
  return { x: left, y: top, width: right - left, height: bottom - top };
}

export interface Compartment {
  readonly service: DiagramShape;
  readonly region: Bounds;
  readonly output: boolean;
}

/** Expanded decision services whose outlines intersect the bounds. */
export function overlappingServices(view: DiagramView, bounds: Bounds): DiagramShape[] {
  return (view.shapes ?? []).filter((shape) => shape.kind === ShapeKind.DecisionService
    && shape.bounds != null && bounds.x < shape.bounds.x + shape.bounds.width && bounds.x + bounds.width > shape.bounds.x
    && bounds.y < shape.bounds.y + shape.bounds.height && bounds.y + bounds.height > shape.bounds.y);
}

/**
 * Grow-only service bounds admitting a decision that crosses the outer border while lying wholly on one side
 * of the divider, as BPMN expands a container around its children. Mirrors the C# container placement growth.
 */
export function grownService(service: DiagramShape, bounds: Bounds): Bounds | null {
  const box = service.bounds;
  if (box == null || service.isCollapsed === true) return null;
  const split = dividerY(service);
  const output = bounds.y + bounds.height <= split - SERVICE_PADDING;
  if (!output && bounds.y < split + SERVICE_PADDING) return null;
  const left = Math.min(box.x, bounds.x - SERVICE_PADDING);
  const right = Math.max(box.x + box.width, bounds.x + bounds.width + SERVICE_PADDING);
  const top = output ? Math.min(box.y, bounds.y - SERVICE_TITLE) : box.y;
  const bottom = output ? box.y + box.height
    : Math.max(box.y + box.height, bounds.y + bounds.height + SERVICE_PADDING);
  return { x: left, y: top, width: right - left, height: bottom - top };
}

/** Ambiguous overlaps and boundary-straddling drops are not guessed into a service. */
export function compartmentAt(view: DiagramView, bounds: Bounds, kind: number = ShapeKind.Decision): Compartment | null | 'invalid' {
  const overlapping = overlappingServices(view, bounds);
  if (overlapping.length === 0) return null;
  const service = overlapping[0];
  if (service?.bounds == null) return 'invalid';
  const box = service.bounds;
  const split = dividerY(service);
  const output = bounds.y + bounds.height <= split - SERVICE_PADDING;
  const region = output
    ? { x: box.x + SERVICE_PADDING, y: box.y + SERVICE_TITLE, width: box.width - SERVICE_PADDING * 2,
      height: split - box.y - SERVICE_TITLE - SERVICE_PADDING }
    : { x: box.x + SERVICE_PADDING, y: split + SERVICE_PADDING, width: box.width - SERVICE_PADDING * 2,
      height: box.y + box.height - split - SERVICE_PADDING * 2 };
  return validateDmnContainer({
    ambiguous: overlapping.length > 1, inputInside: kind === ShapeKind.InputData,
    collapsed: service.isCollapsed === true, invalidBounds: !contains(region, bounds),
  }).isValid ? { service, region, output } : 'invalid';
}
