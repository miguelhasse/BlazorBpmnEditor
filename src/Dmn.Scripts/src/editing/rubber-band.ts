import type { Bounds, Point } from '../interop/contracts.js';

const SVG = 'http://www.w3.org/2000/svg';

/** The rectangle normalised from two corners. */
export function boxFrom(start: Point, end: Point): Bounds {
  return {
    x: Math.min(start.x, end.x),
    y: Math.min(start.y, end.y),
    width: Math.abs(end.x - start.x),
    height: Math.abs(end.y - start.y),
  };
}

/** Whether `inner` lies entirely inside `outer`, the BPMN lasso's containment rule. */
export function contains(outer: Bounds, inner: Bounds): boolean {
  return inner.x >= outer.x && inner.y >= outer.y
    && inner.x + inner.width <= outer.x + outer.width
    && inner.y + inner.height <= outer.y + outer.height;
}

/** The Shift-drag selection rectangle, drawn in model coordinates in the tool layer. */
export class RubberBand {
  readonly #rect: SVGRectElement;

  public constructor(parent: SVGElement) {
    this.#rect = document.createElementNS(SVG, 'rect');
    this.#rect.setAttribute('class', 'dmn-rubber-band');
    this.#rect.setAttribute('aria-hidden', 'true');
    this.#rect.style.display = 'none';
    parent.append(this.#rect);
  }

  public show(box: Bounds): void {
    this.#rect.style.display = '';
    this.#rect.setAttribute('x', String(box.x));
    this.#rect.setAttribute('y', String(box.y));
    this.#rect.setAttribute('width', String(box.width));
    this.#rect.setAttribute('height', String(box.height));
  }

  public clear(): void {
    this.#rect.style.display = 'none';
  }

  public destroy(): void {
    this.#rect.remove();
  }
}
