import { g } from '@joint/core';

import { ShapeKind, type Bounds, type Point } from '../interop/contracts.js';
import { outlinePath } from '../shapes/geometry.js';

const SAMPLES = 16;

function round(value: number): number {
  return Math.round(value * 100) / 100;
}

export function center(bounds: Bounds): Point {
  return { x: bounds.x + bounds.width / 2, y: bounds.y + bounds.height / 2 };
}

function arcPoints(from: Point, rx: number, ry: number, large: boolean, sweep: boolean, to: Point): Point[] {
  if (rx === 0 || ry === 0) return [to];
  const hx = (from.x - to.x) / 2;
  const hy = (from.y - to.y) / 2;
  const scale = Math.max(1, Math.sqrt((hx * hx) / (rx * rx) + (hy * hy) / (ry * ry)));
  rx *= scale;
  ry *= scale;
  const numerator = Math.max(0, rx * rx * ry * ry - rx * rx * hy * hy - ry * ry * hx * hx);
  const factor = (large === sweep ? -1 : 1) * Math.sqrt(numerator / (rx * rx * hy * hy + ry * ry * hx * hx || 1));
  const cx = factor * ((rx * hy) / ry) + (from.x + to.x) / 2;
  const cy = factor * (-(ry * hx) / rx) + (from.y + to.y) / 2;
  const start = Math.atan2((from.y - cy) / ry, (from.x - cx) / rx);
  let sweepAngle = Math.atan2((to.y - cy) / ry, (to.x - cx) / rx) - start;
  if (sweep && sweepAngle < 0) sweepAngle += 2 * Math.PI;
  if (!sweep && sweepAngle > 0) sweepAngle -= 2 * Math.PI;
  const points: Point[] = [];
  for (let step = 1; step <= SAMPLES; step++) {
    const angle = start + (sweepAngle * step) / SAMPLES;
    points.push({ x: cx + rx * Math.cos(angle), y: cy + ry * Math.sin(angle) });
  }
  return points;
}

function cubicPoints(from: Point, c1: Point, c2: Point, to: Point): Point[] {
  const points: Point[] = [];
  for (let step = 1; step <= SAMPLES; step++) {
    const t = step / SAMPLES;
    const u = 1 - t;
    points.push({
      x: u * u * u * from.x + 3 * u * u * t * c1.x + 3 * u * t * t * c2.x + t * t * t * to.x,
      y: u * u * u * from.y + 3 * u * u * t * c1.y + 3 * u * t * t * c2.y + t * t * t * to.y,
    });
  }
  return points;
}

/** Flattens the absolute M/L/H/V/C/A/Z outline the shape geometry emits into closed polylines. */
export function outlinePolylines(data: string): Point[][] {
  const tokens = data.trim().split(/[\s,]+/);
  const result: Point[][] = [];
  let current: Point[] = [];
  let at: Point = { x: 0, y: 0 };
  let index = 0;
  const next = (): number => Number(tokens[index++]);
  while (index < tokens.length) {
    const command = tokens[index++];
    switch (command) {
      case 'M':
        if (current.length > 1) result.push(current);
        at = { x: next(), y: next() };
        current = [at];
        break;
      case 'L':
        at = { x: next(), y: next() };
        current.push(at);
        break;
      case 'H':
        at = { x: next(), y: at.y };
        current.push(at);
        break;
      case 'V':
        at = { x: at.x, y: next() };
        current.push(at);
        break;
      case 'C': {
        const c1 = { x: next(), y: next() };
        const c2 = { x: next(), y: next() };
        const to = { x: next(), y: next() };
        current.push(...cubicPoints(at, c1, c2, to));
        at = to;
        break;
      }
      case 'A': {
        const rx = Math.abs(next());
        const ry = Math.abs(next());
        next();
        const large = next() !== 0;
        const sweep = next() !== 0;
        const to = { x: next(), y: next() };
        current.push(...arcPoints(at, rx, ry, large, sweep, to));
        at = to;
        break;
      }
      case 'Z':
        if (current.length > 0) {
          at = current[0] ?? at;
          current.push(at);
        }
        break;
      default:
        return [];
    }
  }
  if (current.length > 1) result.push(current);
  return result;
}

const OUTLINE_CACHE_LIMIT = 256;
const outlines = new Map<string, readonly g.Polyline[]>();

/** Flattened outlines in shape-local coordinates, memoized by shape kind and size. */
function localOutline(kind: number, width: number, height: number, alternativeInput: boolean): readonly g.Polyline[] {
  const key = `${String(kind)}|${String(width)}|${String(height)}|${alternativeInput ? '1' : '0'}`;
  const cached = outlines.get(key);
  if (cached !== undefined) return cached;
  const polylines = outlinePolylines(outlinePath(kind, width, height, alternativeInput))
    .map((polyline) => new g.Polyline(polyline.map((point) => new g.Point(point.x, point.y))));
  if (outlines.size >= OUTLINE_CACHE_LIMIT) outlines.delete(outlines.keys().next().value as string);
  outlines.set(key, polylines);
  return polylines;
}

/**
 * Where the line from a shape's centre toward `toward` crosses the shape's outline, so requirement
 * ends sit on the drawn boundary rather than on a fixed port.
 */
export function boundaryPoint(kind: number, bounds: Bounds, toward: Point, alternativeInput = false): Point {
  const middle = center(bounds);
  let dx = toward.x - middle.x;
  let dy = toward.y - middle.y;
  if (Math.hypot(dx, dy) < 1e-6) {
    dx = 0;
    dy = 1;
  }
  const reach = (bounds.width + bounds.height) / Math.hypot(dx, dy);
  // Intersect in shape-local coordinates so the flattened outline can be shared by every shape of the same size.
  const localMiddle = { x: bounds.width / 2, y: bounds.height / 2 };
  const line = new g.Line(new g.Point(localMiddle.x, localMiddle.y), new g.Point(localMiddle.x + dx * reach, localMiddle.y + dy * reach));
  const hits: g.Point[] = [];
  if (kind !== ShapeKind.TextAnnotation && bounds.width > 0 && bounds.height > 0) {
    for (const polyline of localOutline(kind, bounds.width, bounds.height, alternativeInput)) {
      hits.push(...polyline.intersectionWithLine(line) ?? []);
    }
  }
  if (hits.length === 0) hits.push(...new g.Rect(0, 0, bounds.width, bounds.height).intersectionWithLine(line) ?? []);
  if (hits.length === 0) return { x: round(middle.x), y: round(middle.y) };
  const origin = new g.Point(localMiddle.x, localMiddle.y);
  const best = hits.reduce((far, hit) => hit.squaredDistance(origin) > far.squaredDistance(origin) ? hit : far);
  return { x: round(best.x + bounds.x), y: round(best.y + bounds.y) };
}