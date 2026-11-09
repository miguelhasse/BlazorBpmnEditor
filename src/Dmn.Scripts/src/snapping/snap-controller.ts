import type { Bounds, Point } from '../interop/contracts.js';
import { ALIGN_TOLERANCE, DEFAULT_GRID } from '../shapes/constants.js';
import { snapMove, unionBounds } from './alignment.js';
import { GuideLayer } from './guide-layer.js';

/** Snaps move gestures to peers (and to the grid when grid snapping is on), and shows the guides it used. */
export class SnapController {
  readonly #guides: GuideLayer;

  public constructor(layer: SVGElement, private readonly grid = DEFAULT_GRID.snapEnabled ? DEFAULT_GRID.size : 1, private readonly tolerance = ALIGN_TOLERANCE) {
    this.#guides = new GuideLayer(layer);
  }

  /** The snapped delta for moving `moved` boxes by `delta`; `disabled` (Alt held) skips snapping. */
  public move(moved: readonly Bounds[], peers: readonly Bounds[], delta: Point, disabled: boolean): Point {
    const union = unionBounds(moved);
    if (union === null || disabled) {
      this.#guides.clear();
      return delta;
    }
    const result = snapMove(union, delta, peers, this.grid, this.tolerance);
    this.#guides.show(result.guides);
    return result.delta;
  }

  public snap(value: number): number {
    return Math.round(value / this.grid) * this.grid;
  }

  public clear(): void {
    this.#guides.clear();
  }

  public destroy(): void {
    this.#guides.destroy();
  }
}
