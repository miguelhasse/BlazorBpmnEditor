import type { Bounds, Point } from '../interop/contracts.js';

/** A guide drawn while a dragged box lines up with a peer. */
export interface Guide {
  readonly orientation: 'vertical' | 'horizontal';
  readonly position: number;
  readonly from: number;
  readonly to: number;
}

export interface SnapResult {
  readonly delta: Point;
  readonly guides: readonly Guide[];
}

function snapToGrid(value: number, grid: number): number {
  return grid <= 1 ? value : Math.round(value / grid) * grid;
}

function edges(box: Bounds, axis: 'x' | 'y'): number[] {
  return axis === 'x'
    ? [box.x, box.x + box.width / 2, box.x + box.width]
    : [box.y, box.y + box.height / 2, box.y + box.height];
}

/**
 * Snaps a drag delta: first the moved box's origin to the grid, then any edge or centre of the
 * moved box to the closest matching edge or centre of a peer within `tolerance`. Alignment wins
 * over the grid, as on the BPMN canvas.
 */
export function snapMove(moved: Bounds, delta: Point, peers: readonly Bounds[], grid: number, tolerance: number): SnapResult {
  const snapped = {
    x: snapToGrid(moved.x + delta.x, grid) - moved.x,
    y: snapToGrid(moved.y + delta.y, grid) - moved.y,
  };
  const guides: Guide[] = [];
  const raw = { x: moved.x + delta.x, y: moved.y + delta.y, width: moved.width, height: moved.height };
  for (const axis of ['x', 'y'] as const) {
    let best: { offset: number; position: number; peer: Bounds } | null = null;
    for (const peer of peers) {
      for (const mine of edges(raw, axis)) {
        for (const theirs of edges(peer, axis)) {
          const offset = theirs - mine;
          if (Math.abs(offset) <= tolerance && (best === null || Math.abs(offset) < Math.abs(best.offset))) {
            best = { offset, position: theirs, peer };
          }
        }
      }
    }
    if (best === null) continue;
    snapped[axis] = delta[axis] + best.offset;
    const final = { ...raw, [axis]: raw[axis] + best.offset };
    guides.push(axis === 'x'
      ? {
        orientation: 'vertical',
        position: best.position,
        from: Math.min(final.y, best.peer.y),
        to: Math.max(final.y + final.height, best.peer.y + best.peer.height),
      }
      : {
        orientation: 'horizontal',
        position: best.position,
        from: Math.min(final.x, best.peer.x),
        to: Math.max(final.x + final.width, best.peer.x + best.peer.width),
      });
  }
  return { delta: snapped, guides };
}

/** The union of several boxes. */
export function unionBounds(boxes: readonly Bounds[]): Bounds | null {
  if (boxes.length === 0) return null;
  const left = Math.min(...boxes.map((box) => box.x));
  const top = Math.min(...boxes.map((box) => box.y));
  const right = Math.max(...boxes.map((box) => box.x + box.width));
  const bottom = Math.max(...boxes.map((box) => box.y + box.height));
  return { x: left, y: top, width: right - left, height: bottom - top };
}
