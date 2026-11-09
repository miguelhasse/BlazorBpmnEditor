// @vitest-environment jsdom
import type { dia } from '@joint/core';
import { describe, expect, it } from 'vitest';

import { editorBox, LABEL_EDIT_LINE_HEIGHT, LabelEditPlacement, shapeLabelRegion } from '../../src/editing/label-edit.js';
import { EdgeKind, ShapeKind, type Bounds } from '../../src/interop/contracts.js';

/** A paper at `scale` whose diagram origin sits at client (10, 20). */
function fakePaper(scale: number, rendered?: { key: string; rect: DOMRect; external?: boolean }): dia.Paper {
  const el = document.createElement('div');
  if (rendered !== undefined) {
    const owner = document.createElement('div');
    owner.setAttribute(rendered.external === true ? 'data-dmn-label-for' : 'data-dmn-key', rendered.key);
    const label = document.createElement('span');
    label.setAttribute('joint-selector', 'label');
    label.getBoundingClientRect = () => rendered.rect;
    owner.append(label);
    el.append(owner);
  }
  return {
    el,
    on: () => undefined,
    off: () => undefined,
    scale: () => ({ sx: scale, sy: scale }),
    localToClientRect: (rect: Bounds) => ({ x: 10 + rect.x * scale, y: 20 + rect.y * scale, width: rect.width * scale, height: rect.height * scale }),
  } as unknown as dia.Paper;
}

function placement(paper: dia.Paper): LabelEditPlacement {
  const parent = document.createElement('div');
  const host = document.createElement('div');
  parent.append(host);
  return new LabelEditPlacement(host, paper, new AbortController().signal);
}

describe('label edit placement', () => {
  it('sizes the editor to the drawn name of a decision, not its shape, at the current zoom', () => {
    const shape = { key: 'd', kind: ShapeKind.Decision, name: 'Decide', bounds: { x: 100, y: 50, width: 180, height: 80 } };
    const paper = fakePaper(2, { key: 'd', rect: new DOMRect(300, 150, 100, 30) });
    const request = placement(paper).request(shape, undefined);
    expect(request).toEqual({
      key: 'd', elementKind: 0, text: 'Decide',
      left: 270, top: 150, width: 160, height: 30,
      fontSize: 12, lineHeight: LABEL_EDIT_LINE_HEIGHT, scale: 2,
      textAlign: 'center',
    });
    const wide = placement(fakePaper(2, { key: 'd', rect: new DOMRect(300, 150, 240, 60) })).request(shape, undefined);
    expect(wide).toMatchObject({ left: 300, top: 150, width: 240, height: 60 });
  });

  it('opens an edge label at its route midpoint when the edge has no label bounds', () => {
    const edge = {
      key: 'e', kind: EdgeKind.Association, sourceShapeKey: 'a', targetShapeKey: 'b', name: 'link',
      waypoints: [{ x: 0, y: 0 }, { x: 200, y: 100 }],
    };
    const request = placement(fakePaper(1)).request(undefined, edge);
    expect(request).not.toBeNull();
    const { elementKind, text, left, top, width, height } = request ?? { elementKind: -1, text: '', left: 0, top: 0, width: 0, height: 0 };
    expect(elementKind).toBe(1);
    expect(text).toBe('link');
    expect(left + width / 2).toBeCloseTo(10 + 100);
    expect(top + height / 2).toBeCloseTo(20 + 50);
  });

  it('edits text annotations left aligned from the top-left of the drawn text', () => {
    const shape = { key: 't', kind: ShapeKind.TextAnnotation, label: 'Note', bounds: { x: 0, y: 0, width: 100, height: 60 } };
    const request = placement(fakePaper(1, { key: 't', rect: new DOMRect(30, 40, 50, 15) })).request(shape, undefined);
    expect(request).toMatchObject({ text: 'Note', textAlign: 'left', left: 30, top: 40, width: 80 });
  });

  it('keeps the editor at least one line high and a minimum width wide', () => {
    const box = editorBox({ region: new DOMRect(0, 0, 20, 4), text: null }, 1.5, false);
    expect(box.width).toBe(120);
    expect(box.height).toBeCloseTo(LABEL_EDIT_LINE_HEIGHT * 1.5);
    expect(box.left + box.width / 2).toBe(10);
  });

  it('edits an expanded decision service name in its top band', () => {
    const region = shapeLabelRegion({ key: 's', kind: ShapeKind.DecisionService, bounds: { x: 0, y: 0, width: 300, height: 200 } });
    expect(region?.height).toBeLessThan(40);
    expect(shapeLabelRegion({ key: 'x', kind: ShapeKind.Decision, labelBounds: { x: 1, y: 2, width: 3, height: 4 } })).toEqual({ x: 1, y: 2, width: 3, height: 4 });
  });

  it('grows a centred label evenly and a text annotation downward as the text wraps', () => {
    const region = new DOMRect(0, 100, 200, 40);
    const centred = editorBox({ region, text: null }, 1, false, 60);
    expect(centred).toEqual({ left: 0, top: 90, width: 200, height: 60 });
    const annotation = editorBox({ region, text: null }, 1, true, 60);
    expect(annotation).toEqual({ left: 0, top: 100, width: 200, height: 60 });
  });

  it('fits the open editor to its wrapped text at a fixed width once it appears', async () => {
    const shape = { key: 'd', kind: ShapeKind.Decision, name: 'Decide', bounds: { x: 0, y: 0, width: 180, height: 80 } };
    const parent = document.createElement('div');
    const host = document.createElement('div');
    parent.append(host);
    const target = new LabelEditPlacement(host, fakePaper(1), new AbortController().signal);
    const request = target.request(shape, undefined);
    const editor = document.createElement('div');
    editor.className = 'dmn-label-editor';
    editor.dataset.dmnLabelEdit = 'd';
    const input = document.createElement('textarea');
    Object.defineProperty(input, 'scrollHeight', { configurable: true, get: () => 50 });
    editor.append(input);
    parent.append(editor);
    await new Promise((resolve) => { window.requestAnimationFrame(resolve); });
    await new Promise((resolve) => { window.requestAnimationFrame(resolve); });
    expect(editor.style.width).toBe(`${String(request?.width)}px`);
    expect(input.style.height).toBe('50px');
    expect(editor.style.height).toBe('50px');
    expect(parseFloat(editor.style.top) + 25).toBeCloseTo(20 + 40);
  });
});
