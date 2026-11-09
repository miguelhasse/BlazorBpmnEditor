// @vitest-environment jsdom
import type { dia } from '@joint/core';
import { describe, expect, it } from 'vitest';

import { CanvasAccessibility } from '../../src/a11y/canvas-accessibility.js';
import type { DiagramView } from '../../src/interop/contracts.js';

function fixture() {
  const host = document.createElement('div');
  document.body.append(host);
  const order = ['a', 'b', 'c', 'isolated', 'ab', 'ac', 'broken'];
  const elements = new Map(order.map((key) => {
    const element = document.createElementNS('http://www.w3.org/2000/svg', 'g');
    element.setAttribute('data-dmn-key', key);
    host.append(element);
    return [key, element] as const;
  }));
  const paper = {
    on: () => undefined,
    off: () => undefined,
    model: {
      on: () => undefined,
      getCell: (id: string) => {
        const key = id.split(':')[1] ?? '';
        return elements.has(key) ? { key } : undefined;
      },
    },
    findViewByModel: (cell: { key: string }) => ({ el: elements.get(cell.key) }),
    requireView: () => undefined,
  } as unknown as dia.Paper;
  const a11y = new CanvasAccessibility(paper, host, 'DRD');
  const view: DiagramView = {
    name: 'Loan',
    shapes: ['a', 'b', 'c', 'isolated'].map((key) => ({
      key, kind: 1, name: key, bounds: { x: 0, y: 0, width: 160, height: 60 },
    })),
    edges: [
      { key: 'ab', kind: 1, sourceShapeKey: 'a', targetShapeKey: 'b', waypoints: [{ x: 0, y: 0 }, { x: 1, y: 1 }] },
      { key: 'ac', kind: 1, sourceShapeKey: 'a', targetShapeKey: 'c', waypoints: [{ x: 0, y: 0 }, { x: 1, y: 1 }] },
      { key: 'broken', kind: 1, sourceShapeKey: 'missing', waypoints: [{ x: 0, y: 0 }, { x: 1, y: 1 }] },
    ],
  };
  a11y.setView(view);
  a11y.sync(order);
  return { a11y, host, view };
}

describe('canvas accessibility', () => {
  it('traverses endpoints and connectors deterministically at branches and missing endpoints', () => {
    const { a11y, host } = fixture();
    expect(a11y.move('a', 'ArrowDown')).toBe('ab');
    expect(a11y.move('ab', 'ArrowDown')).toBe('b');
    expect(a11y.move('b', 'ArrowUp')).toBe('ab');
    expect(a11y.move('ab', 'ArrowUp')).toBe('a');
    expect(a11y.move('ab', 'ArrowRight')).toBe('ac');
    expect(a11y.move('ac', 'ArrowDown')).toBe('c');
    expect(a11y.move('isolated', 'ArrowDown')).toBe('ab');
    expect(a11y.move('broken', 'ArrowUp')).toBe('ac');
    expect(a11y.move('a', 'End')).toBe('broken');
    expect(a11y.move('broken', 'Home')).toBe('a');
    expect(host.querySelectorAll('[tabindex="0"]')).toHaveLength(1);
    expect(host.tabIndex).toBe(-1);
    host.remove();
  });

  it('recovers the nearest roving position after deletion and keeps empty diagrams reachable', () => {
    const { a11y, host } = fixture();
    a11y.sync(['a', 'b', 'c'], 'b');
    a11y.sync(['a', 'c']);
    expect(a11y.current).toBe('c');
    a11y.sync([]);
    expect(a11y.current).toBeNull();
    expect(host.tabIndex).toBe(0);
    host.remove();
  });

  it('announces a localized, polite authoritative summary', () => {
    const { a11y, host, view } = fixture();
    const values: Record<string, string> = { 'Canvas.Summary': '{0} — {1}; {2}' };
    const text = (key: string, fallback: string) => values[key] ?? fallback;
    a11y.describe(view, text);
    expect(host.querySelector('[aria-live="polite"]')?.textContent).toBe('Loan — 4 shapes; 3 connectors');
    a11y.destroy();
    expect(host.querySelector('.dmn-canvas-summary')).toBeNull();
    host.remove();
  });
});
