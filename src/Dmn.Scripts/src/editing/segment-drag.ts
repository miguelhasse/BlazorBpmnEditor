import type { CanvasEditPoint, Point } from '../interop/contracts.js';

const AXIS_TOLERANCE = 0.5;

/**
 * The route after dragging segment `index` of `points` by `delta`, as BPMN slides a connector run.
 *
 * The ends stay where they are: they sit on the shape outlines, which a drag of the line must not
 * detach. A horizontal or vertical run moves across itself only, and a run that touches an end
 * gains a short jog from that end, so a right-angled route stays right-angled. A slanted run, the
 * way DMN requirements are usually drawn, bends at the pressed point instead.
 */
export function dragSegment(points: readonly CanvasEditPoint[], index: number, press: Point, delta: Point): CanvasEditPoint[] {
  const from = points[index];
  const to = points[index + 1];
  if (from === undefined || to === undefined || (delta.x === 0 && delta.y === 0)) return [...points];

  const horizontal = Math.abs(from.y - to.y) <= AXIS_TOLERANCE && Math.abs(from.x - to.x) > AXIS_TOLERANCE;
  const vertical = Math.abs(from.x - to.x) <= AXIS_TOLERANCE && Math.abs(from.y - to.y) > AXIS_TOLERANCE;
  if (!horizontal && !vertical) {
    const bend = { x: press.x + delta.x, y: press.y + delta.y };
    return [...points.slice(0, index + 1), bend, ...points.slice(index + 1)];
  }

  const offset = horizontal ? { x: 0, y: delta.y } : { x: delta.x, y: 0 };
  const shift = (point: CanvasEditPoint): CanvasEditPoint => ({ ...point, x: point.x + offset.x, y: point.y + offset.y });
  const jog = (point: CanvasEditPoint): CanvasEditPoint => ({ x: point.x + offset.x, y: point.y + offset.y });
  const last = points.length - 1;
  const head = index === 0 ? [from, jog(from)] : [shift(from)];
  const tail = index + 1 === last ? [jog(to), to] : [shift(to)];
  return [...points.slice(0, index), ...head, ...tail, ...points.slice(index + 2)];
}
