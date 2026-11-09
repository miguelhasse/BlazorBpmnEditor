import { describe, expect, it } from 'vitest';

import { TableFontMetrics } from '../../src/labels/font-metrics.js';
import { layoutLabel } from '../../src/labels/label-layout.js';

const metrics = new TableFontMetrics();

describe('layoutLabel', () => {
  it('centres a top-aligned label horizontally above the shape body', () => {
    const centred = layoutLabel('Loan decision service', 400, 300, metrics);
    const top = layoutLabel('Loan decision service', 400, 300, metrics, 'top');

    expect(top.x).toBe(200);
    expect(top.anchor).toBe('middle');
    expect(top.text).toBe(centred.text);
    expect(top.y).toBeLessThan(centred.y);
    expect(top.y).toBeLessThan(top.lineHeight * 2);
  });
});
