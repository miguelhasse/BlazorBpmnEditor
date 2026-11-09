import { describe, expect, it } from 'vitest';

import { applyViewPatch } from '../../src/canvas/view-patch.js';
import { EdgeKind, ShapeKind, type DiagramShape, type DiagramView } from '../../src/interop/contracts.js';

const shape = (key: string, x = 0): DiagramShape => ({
  key,
  kind: ShapeKind.Decision,
  name: key,
  bounds: { x, y: 0, width: 120, height: 60 },
});

const view: DiagramView = {
  shapes: [shape('a'), shape('b'), shape('c')],
  edges: [{ key: 'e', kind: EdgeKind.InformationRequirement, sourceShapeKey: 'a', targetShapeKey: 'b', waypoints: [] }],
};

describe('applyViewPatch', () => {
  it('replaces changed items in place and keeps unchanged item identity', () => {
    const moved = shape('b', 50);
    const next = applyViewPatch(view, { baseRevision: 1, revision: 2, shapes: [moved], edges: [] });

    expect(next?.shapes?.map((item) => item.key)).toEqual(['a', 'b', 'c']);
    expect(next?.shapes?.[0]).toBe(view.shapes?.[0]);
    expect(next?.shapes?.[1]).toBe(moved);
    expect(next?.edges?.[0]).toBe(view.edges?.[0]);
    expect(next).not.toHaveProperty('revision');
  });

  it('uses the order to add, remove and reorder items', () => {
    const added = shape('d');
    const next = applyViewPatch(view, { baseRevision: 1, revision: 2, shapeOrder: ['c', 'd', 'a'], shapes: [added], edgeOrder: [], edges: [] });

    expect(next?.shapes?.map((item) => item.key)).toEqual(['c', 'd', 'a']);
    expect(next?.shapes?.[0]).toBe(view.shapes?.[2]);
    expect(next?.edges).toEqual([]);
  });

  it('refuses a patch that references items the canvas does not hold', () => {
    expect(applyViewPatch(view, { baseRevision: 1, revision: 2, shapes: [shape('x')], edges: [] })).toBeNull();
    expect(applyViewPatch(view, { baseRevision: 1, revision: 2, shapeOrder: ['a', 'x'], shapes: [], edges: [] })).toBeNull();
  });
});
