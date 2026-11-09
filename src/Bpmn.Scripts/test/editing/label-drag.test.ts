// @vitest-environment jsdom
import { describe, expect, it, vi } from 'vitest';
import { dia } from '@joint/core';

import { LabelDragController, labelBoundsOf } from '../../src/editing/label-drag.js';
import { PROVISIONAL_FLAG } from '../../src/editing/provisional.js';
import { edgeLabelBox } from '../../src/labels/default-boxes.js';

type Handler = (...args: unknown[]) => void;

/** A connector drawn straight along y = 0 from x = 0 to x = 200, with one label. */
function fixture(label: Record<string, unknown> = { bpmnBox: { width: 60, height: 20 }, position: { distance: 0.5 } }): {
  readonly link: dia.Link;
  readonly view: dia.LinkView;
  readonly paper: dia.Paper;
  readonly fire: (name: string, ...args: unknown[]) => void;
  readonly labelNode: Element;
} {
  const link = new dia.Link({ id: 'Flow_1', labels: [label] });
  const view = {
    model: link,
    sourcePoint: { x: 0, y: 0 },
    route: [],
    targetPoint: { x: 200, y: 0 },
    getLabelCoordinates: (position: dia.Link.LabelPosition) => {
      const distance = position.distance ?? 0.5;
      const along = distance <= 1 ? distance * 200 : distance;
      const offset = typeof position.offset === 'object' ? position.offset : { x: 0, y: 0 };
      return { x: along + offset.x, y: offset.y };
    },
  } as unknown as dia.LinkView;

  const handlers = new Map<string, Handler>();
  const paper = {
    on: (name: string, handler: Handler) => { handlers.set(name, handler); },
    off: (name: string) => { handlers.delete(name); },
  } as unknown as dia.Paper;

  const group = document.createElementNS('http://www.w3.org/2000/svg', 'g');
  group.setAttribute('label-idx', '0');
  const labelNode = document.createElementNS('http://www.w3.org/2000/svg', 'text');
  group.append(labelNode);

  return { link, view, paper, labelNode, fire: (name, ...args) => handlers.get(name)?.(...args) };
}

describe('LabelDragController', () => {
  it('commits the dropped label as bounds of the size it was drawn at', () => {
    const { link, view, paper, fire, labelNode } = fixture();
    const moved = vi.fn();
    new LabelDragController({ moved }).attach(paper);

    fire('link:pointerdown', view, { target: labelNode });
    link.label(0, { position: { distance: 60, offset: { x: 0, y: -30 }, args: { absoluteDistance: true } } });
    fire('link:pointerup', view);

    expect(moved).toHaveBeenCalledWith('Flow_1', { x: 30, y: -40, width: 60, height: 20 });
  });

  it('treats a press that never moved the label as a click', () => {
    const { view, paper, fire, labelNode } = fixture();
    const moved = vi.fn();
    new LabelDragController({ moved }).attach(paper);

    fire('link:pointerdown', view, { target: labelNode });
    fire('link:pointerup', view);

    expect(moved).not.toHaveBeenCalled();
  });

  it('ignores a gesture that did not start on a label', () => {
    const { link, view, paper, fire } = fixture();
    const moved = vi.fn();
    new LabelDragController({ moved }).attach(paper);

    fire('link:pointerdown', view, { target: document.createElementNS('http://www.w3.org/2000/svg', 'path') });
    link.label(0, { position: { distance: 60 } });
    fire('link:pointerup', view);

    expect(moved).not.toHaveBeenCalled();
  });

  it('ignores the connector a gesture is still drawing', () => {
    const { link, view, paper, fire, labelNode } = fixture();
    link.set(PROVISIONAL_FLAG, true);
    const moved = vi.fn();
    new LabelDragController({ moved }).attach(paper);

    fire('link:pointerdown', view, { target: labelNode });
    link.label(0, { position: { distance: 60 } });
    fire('link:pointerup', view);

    expect(moved).not.toHaveBeenCalled();
  });

  it('stops committing once disposed', () => {
    const { link, view, paper, fire, labelNode } = fixture();
    const moved = vi.fn();
    new LabelDragController({ moved }).attach(paper).dispose();

    fire('link:pointerdown', view, { target: labelNode });
    link.label(0, { position: { distance: 60 } });
    fire('link:pointerup', view);

    expect(moved).not.toHaveBeenCalled();
  });
});

describe('labelBoundsOf', () => {
  it('uses the default box for a label laid out without one', () => {
    const { link, view } = fixture({ position: { distance: 0.5 } });
    const { width, height } = edgeLabelBox().box;

    const bounds = labelBoundsOf(view, link.label(0));

    expect(bounds.width).toBe(width);
    expect(bounds.height).toBe(height);
    expect(bounds.x).toBeCloseTo(100 - width / 2, 2);
    expect(bounds.y).toBeCloseTo(-height / 2, 2);
  });

  it('pulls a label dropped far from its connector back within reach', () => {
    const { link, view } = fixture({ bpmnBox: { width: 60, height: 20 }, position: { distance: 100, offset: { x: 0, y: -1000 } } });

    const bounds = labelBoundsOf(view, link.label(0));

    expect(bounds.y + bounds.height / 2).toBeGreaterThan(-100);
    expect(bounds.y + bounds.height / 2).toBeLessThan(0);
  });
});
