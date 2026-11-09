import { describe, expect, it } from 'vitest';

import { dragSegment } from '../../src/editing/segment-drag.js';

describe('dragSegment', () => {
  it('slides an inner orthogonal run across itself and keeps the route right-angled', () => {
    const points = [{ x: 0, y: 0, originalIndex: 0 }, { x: 0, y: 50, originalIndex: 1 }, { x: 100, y: 50, originalIndex: 2 }, { x: 100, y: 100, originalIndex: 3 }];
    expect(dragSegment(points, 1, { x: 50, y: 50 }, { x: 30, y: 20 })).toEqual([
      { x: 0, y: 0, originalIndex: 0 }, { x: 0, y: 70, originalIndex: 1 }, { x: 100, y: 70, originalIndex: 2 }, { x: 100, y: 100, originalIndex: 3 }]);
  });

  it('keeps both ends on their shapes by adding jogs to an end run', () => {
    const points = [{ x: 0, y: 0, originalIndex: 0 }, { x: 100, y: 0, originalIndex: 1 }];
    expect(dragSegment(points, 0, { x: 50, y: 0 }, { x: 5, y: 40 })).toEqual([
      { x: 0, y: 0, originalIndex: 0 }, { x: 0, y: 40 }, { x: 100, y: 40 }, { x: 100, y: 0, originalIndex: 1 }]);
  });

  it('bends a slanted requirement at the pressed point', () => {
    const points = [{ x: 0, y: 0, originalIndex: 0 }, { x: 100, y: 100, originalIndex: 1 }];
    expect(dragSegment(points, 0, { x: 50, y: 50 }, { x: 10, y: -10 })).toEqual([
      { x: 0, y: 0, originalIndex: 0 }, { x: 60, y: 40 }, { x: 100, y: 100, originalIndex: 1 }]);
    expect(dragSegment(points, 0, { x: 50, y: 50 }, { x: 0, y: 0 })).toEqual(points);
  });
});
