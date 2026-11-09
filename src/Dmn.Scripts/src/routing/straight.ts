import type { Bounds, DiagramShape, Point } from '../interop/contracts.js';

/** Where a new requirement leaves its source: the bottom centre, as dmn-js draws them. */
export function sourcePort(bounds: Bounds): Point {
  return { x: bounds.x + bounds.width / 2, y: bounds.y + bounds.height };
}

/** Where a new requirement enters its target: the top centre. */
export function targetPort(bounds: Bounds): Point {
  return { x: bounds.x + bounds.width / 2, y: bounds.y };
}

/** DMN requirements are drawn straight; a new connection is its two ports. */
export function straightRoute(source: DiagramShape, target: DiagramShape): Point[] | null {
  if (source.bounds == null || target.bounds == null) return null;
  return [sourcePort(source.bounds), targetPort(target.bounds)];
}

/** The index of the segment of `points` closest to `point`. */
export function nearestSegment(points: readonly Point[], point: Point): number {
  let best = 0;
  let distance = Infinity;
  for (let index = 0; index < points.length - 1; index++) {
    const a = points[index] as Point;
    const b = points[index + 1] as Point;
    const length = (b.x - a.x) ** 2 + (b.y - a.y) ** 2;
    const t = length === 0 ? 0 : Math.max(0, Math.min(1, ((point.x - a.x) * (b.x - a.x) + (point.y - a.y) * (b.y - a.y)) / length));
    const near = Math.hypot(point.x - (a.x + t * (b.x - a.x)), point.y - (a.y + t * (b.y - a.y)));
    if (near < distance) {
      distance = near;
      best = index;
    }
  }
  return best;
}
