import { describe, expect, it } from 'vitest';

import { snapMove, unionBounds } from '../../src/snapping/alignment.js';

describe('snapMove', () => {
  it('snaps the moved origin to the grid', () => {
    const result = snapMove({ x: 0, y: 0, width: 50, height: 50 }, { x: 13, y: 26 }, [], 10, 5);
    expect(result.delta).toEqual({ x: 10, y: 30 });
    expect(result.guides).toHaveLength(0);
  });

  it('prefers alignment with a peer over the grid and reports a guide', () => {
    const peer = { x: 203, y: 300, width: 50, height: 50 };
    const result = snapMove({ x: 0, y: 0, width: 50, height: 50 }, { x: 201, y: 100 }, [peer], 10, 5);
    expect(result.delta.x).toBe(203);
    expect(result.guides.some((guide) => guide.orientation === 'vertical' && guide.position === 203)).toBe(true);
  });
});

describe('unionBounds', () => {
  it('covers all boxes', () => {
    expect(unionBounds([{ x: 0, y: 0, width: 10, height: 10 }, { x: 20, y: 5, width: 10, height: 20 }]))
      .toEqual({ x: 0, y: 0, width: 30, height: 25 });
    expect(unionBounds([])).toBeNull();
  });
});
