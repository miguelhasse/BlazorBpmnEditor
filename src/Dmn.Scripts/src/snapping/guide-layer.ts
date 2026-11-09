import type { Guide } from './alignment.js';

const SVG = 'http://www.w3.org/2000/svg';

/** Draws alignment guides into the canvas tool layer, in model coordinates. */
export class GuideLayer {
  readonly #group: SVGGElement;

  public constructor(parent: SVGElement) {
    this.#group = document.createElementNS(SVG, 'g');
    this.#group.setAttribute('class', 'dmn-snaplines');
    this.#group.setAttribute('aria-hidden', 'true');
    parent.append(this.#group);
  }

  public show(guides: readonly Guide[]): void {
    this.#group.replaceChildren(...guides.map((guide) => {
      const line = document.createElementNS(SVG, 'line');
      line.setAttribute('class', 'dmn-snapline');
      const vertical = guide.orientation === 'vertical';
      line.setAttribute('x1', String(vertical ? guide.position : guide.from));
      line.setAttribute('x2', String(vertical ? guide.position : guide.to));
      line.setAttribute('y1', String(vertical ? guide.from : guide.position));
      line.setAttribute('y2', String(vertical ? guide.to : guide.position));
      return line;
    }));
  }

  public clear(): void {
    this.#group.replaceChildren();
  }

  public destroy(): void {
    this.#group.remove();
  }
}
