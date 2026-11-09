import { describe, expect, it } from 'vitest';

import { TableFontMetrics } from '../../src/labels/font-metrics.js';
import { defaultLabelFont } from '../../src/labels/label-layout.js';
import { wrapText } from '../../src/labels/word-wrap.js';

const metrics = new TableFontMetrics();

describe('wrapText', () => {
  it('keeps explicit newlines and never truncates', () => {
    const lines = wrapText('Approve\nloan application quickly', 80, defaultLabelFont, metrics);
    expect(lines[0]).toBe('Approve');
    expect(lines.join(' ').replace(/\s+/g, ' ')).toBe('Approve loan application quickly');
    expect(lines.length).toBeGreaterThan(2);
  });

  it('keeps an overlong word whole on its own line', () => {
    expect(wrapText('A Supercalifragilistic B', 40, defaultLabelFont, metrics))
      .toEqual(['A', 'Supercalifragilistic', 'B']);
  });

  it('does not break a hyphenated word at the hyphen', () => {
    expect(wrapText('Risk-category', 30, defaultLabelFont, metrics)).toEqual(['Risk-category']);
  });
});
