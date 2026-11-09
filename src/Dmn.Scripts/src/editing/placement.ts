import { ShapeKind, type Bounds, type DiagramView, type Point } from '../interop/contracts.js';
import { defaultShapeSize } from '../shapes/constants.js';
import { compartmentAt, grownService, overlappingServices, type Compartment } from './service-container.js';

export interface PlacementOptions {
  readonly gridSize?: number;
  readonly snapEnabled?: boolean;
  readonly preventCollisions?: boolean;
  readonly collisionClearance?: number;
  /** A service a new decision may extend by crossing its outer border, as committed growth will. */
  readonly growService?: string;
}

function compartmentFor(view: DiagramView, bounds: Bounds, kind: number, growService?: string): Compartment | null | 'invalid' {
  if (kind === ShapeKind.DecisionService) return null;
  const target = compartmentAt(view, bounds, kind);
  if (target !== 'invalid' || growService === undefined || kind !== ShapeKind.Decision) return target;
  const overlapping = overlappingServices(view, bounds);
  const service = overlapping[0];
  if (overlapping.length !== 1 || service?.key !== growService) return target;
  const grown = grownService(service, bounds);
  return grown === null ? target : compartmentAt({
    ...view, shapes: (view.shapes ?? []).map((shape) => shape === service ? { ...service, bounds: grown } : shape),
  }, bounds, kind);
}

export function overlaps(a: Bounds, b: Bounds, clearance = 0): boolean {
  return a.x < b.x + b.width + clearance && a.x + a.width + clearance > b.x
    && a.y < b.y + b.height + clearance && a.y + a.height + clearance > b.y;
}

/** BPMN convention: snap the pointer centre, then subtract half the notation size. */
export function centeredBounds(point: Point, size: { readonly width: number; readonly height: number },
  options: PlacementOptions = {}): Bounds {
  const grid = options.gridSize ?? 10;
  const snap = (value: number): number => options.snapEnabled === true ? Math.round(value / grid) * grid : value;
  return { x: snap(point.x) - size.width / 2, y: snap(point.y) - size.height / 2, width: size.width, height: size.height };
}

/** Bounded BPMN-style diagonal collision nudge, constrained to the intended service compartment. */
export function place(view: DiagramView, point: Point, kind: number, options: PlacementOptions = {},
  size = defaultShapeSize(kind)): Bounds | null {
  if (![point.x, point.y, size.width, size.height].every(Number.isFinite)) return null;
  const first = centeredBounds(point, size, options);
  const compartment = compartmentFor(view, first, kind, options.growService);
  if (compartment === 'invalid') return null;
  const step = options.snapEnabled === true ? options.gridSize ?? 10 : 20;
  const peers = (view.shapes ?? []).filter((shape) => shape.bounds != null
    && shape.isListedInputData !== true && shape.kind !== ShapeKind.DecisionService);
  for (let attempt = 0; attempt <= 40; attempt++) {
    const candidate = { ...first, x: first.x + attempt * step, y: first.y + attempt * step };
    const target = compartmentFor(view, candidate, kind, options.growService);
    if (target === 'invalid' || (target?.service.key ?? null) !== (compartment?.service.key ?? null)
      || target?.output !== compartment?.output) continue;
    if (options.preventCollisions !== false
      && peers.some((shape) => overlaps(candidate, shape.bounds as Bounds, options.collisionClearance ?? 0))) continue;
    return candidate;
  }
  return null;
}
