import type { dia } from '@joint/core';

import type { GeometryBounds } from '../interop/contracts.js';
import { edgeLabelBox } from '../labels/default-boxes.js';
import { clampToRoute } from '../labels/edge-label-position.js';
import { drawnRoute } from './link-tools.js';
import { isProvisional } from './provisional.js';

/** What a {@link LabelDragController} tells the host. */
export interface LabelDragCallbacks {
  /** A connector's label was dropped somewhere new; `bounds` is its box in diagram coordinates. */
  readonly moved: (elementId: string, bounds: GeometryBounds) => void;
}

/**
 * Commits a dragged connector label.
 *
 * The drag itself is JointJS's (`labelMove` on the paper), which moves the label along with the
 * pointer as a preview. Only the drop matters to the document: the label's new centre becomes a
 * `BPMNLabel` box of the size it was drawn at, and the host stores it. Nothing else about the
 * connector changes, and the re-render places the label from the stored box the same way a reload
 * would.
 */
export class LabelDragController {
  readonly #callbacks: LabelDragCallbacks;
  #paper: dia.Paper | null = null;
  #gesture: { readonly link: dia.Link; readonly index: number; readonly before: string } | null = null;

  public constructor(callbacks: LabelDragCallbacks) {
    this.#callbacks = callbacks;
  }

  public attach(paper: dia.Paper): this {
    this.#paper = paper;
    paper.on('link:pointerdown', this.#handleDown);
    paper.on('link:pointerup', this.#handleUp);
    return this;
  }

  public dispose(): void {
    this.#paper?.off('link:pointerdown', this.#handleDown);
    this.#paper?.off('link:pointerup', this.#handleUp);
    this.#paper = null;
    this.#gesture = null;
  }

  readonly #handleDown = (view: dia.LinkView, event: dia.Event): void => {
    this.#gesture = null;
    if (isProvisional(view.model)) return;

    const target = event.target as unknown;
    const node = target instanceof Element ? target.closest('[label-idx]') : null;
    if (node === null) return;

    const index = Number(node.getAttribute('label-idx'));
    const label = view.model.label(index) as dia.Link.Label | undefined;
    if (!Number.isInteger(index) || label === undefined) return;

    this.#gesture = { link: view.model, index, before: JSON.stringify(label.position ?? null) };
  };

  readonly #handleUp = (view: dia.LinkView): void => {
    const gesture = this.#gesture;
    this.#gesture = null;
    if (gesture?.link !== view.model) return;

    const label = gesture.link.label(gesture.index) as dia.Link.Label | undefined;
    // A press that never moved the label is a click: it selects the connector and nothing more.
    if (label === undefined || JSON.stringify(label.position ?? null) === gesture.before) return;

    this.#callbacks.moved(String(gesture.link.id), labelBoundsOf(view, label));
  };
}

/**
 * The box a connector label occupies where it is drawn now, in diagram coordinates.
 *
 * Sized as it was laid out — the imported box, or the default for a label that had none — and
 * pulled back within reach of the route if it was dropped further out than a reload would believe.
 */
export function labelBoundsOf(view: dia.LinkView, label: dia.Link.Label): GeometryBounds {
  const position: dia.Link.LabelPosition = typeof label.position === 'number'
    ? { distance: label.position }
    : label.position ?? { distance: 0.5 };
  const drawn = view.getLabelCoordinates(position);
  const route = drawnRoute(view);
  const centre = route === null ? { x: drawn.x, y: drawn.y } : clampToRoute(route, drawn);

  const box = (label as { readonly bpmnBox?: { readonly width: number; readonly height: number } }).bpmnBox
    ?? edgeLabelBox().box;

  return {
    x: round(centre.x - box.width / 2),
    y: round(centre.y - box.height / 2),
    width: box.width,
    height: box.height,
  };
}

/** Two decimals: enough for any zoom, without float noise in the stored document. */
function round(value: number): number {
  return Math.round(value * 100) / 100;
}
