import { describe, expect, it } from 'vitest';

import { TableFontMetrics, type LabelFontStyle } from '../../src/labels/font-metrics.js';
import { wrapText } from '../../src/labels/word-wrap.js';

/**
 * Specification section 4.5: wrapping must be deterministic, break only between words, keep an
 * overlong word whole on its own line, honour explicit newlines, and never truncate.
 *
 * The table metrics provider makes every character exactly 6px wide at the 10px font size used
 * here, so expected line breaks are arithmetic rather than dependent on a font rasteriser.
 */
const metrics = new TableFontMetrics(0.6);

const style: LabelFontStyle = {
  fontFamily: 'test',
  fontSize: 10,
  fontWeight: 'normal',
  lineHeight: 1.2,
};

/** One character is 6px, so a width of 60 fits exactly ten characters. */
const TEN_CHARACTERS = 60;

describe('wrapText', () => {
  it('keeps text on one line when it fits', () => {
    expect(wrapText('short', TEN_CHARACTERS, style, metrics)).toEqual(['short']);
  });

  it('breaks at word boundaries rather than mid-word', () => {
    expect(wrapText('check the stock level', TEN_CHARACTERS, style, metrics)).toEqual([
      'check the',
      'stock',
      'level',
    ]);
  });

  it('treats an explicit newline as a mandatory break', () => {
    expect(wrapText('one\ntwo', 600, style, metrics)).toEqual(['one', 'two']);
  });

  it('preserves a blank line between paragraphs', () => {
    expect(wrapText('one\n\ntwo', 600, style, metrics)).toEqual(['one', '', 'two']);
  });

  it('keeps a single word that is wider than the line whole on its own line', () => {
    const lines = wrapText('go abcdefghijklmnopqrstuvwxy now', TEN_CHARACTERS, style, metrics);

    expect(lines).toEqual(['go', 'abcdefghijklmnopqrstuvwxy', 'now']);
  });

  it('does not break a hyphenated word at the hyphen', () => {
    expect(wrapText('risk-category', TEN_CHARACTERS, style, metrics)).toEqual(['risk-category']);
  });

  it('still wraps CJK text, which has no spaces, at word boundaries', () => {
    const lines = wrapText('\u4ed8\u6b3e\u5ba1\u6279\u6d41\u7a0b\u7ba1\u7406\u7cfb\u7edf\u8bbe\u7f6e', 6 * 4, style, metrics);

    expect(lines.length).toBeGreaterThan(1);
    expect(lines.join('')).toBe('\u4ed8\u6b3e\u5ba1\u6279\u6d41\u7a0b\u7ba1\u7406\u7cfb\u7edf\u8bbe\u7f6e');
  });

  it('never truncates: every character survives wrapping', () => {
    const text = 'the quick brown fox jumps over the lazy dog';
    const lines = wrapText(text, TEN_CHARACTERS, style, metrics);

    expect(lines.join(' ')).toBe(text);
  });

  it('emits a single line for an empty string rather than nothing', () => {
    expect(wrapText('', TEN_CHARACTERS, style, metrics)).toEqual(['']);
  });

  it('does not loop forever on a zero-width box', () => {
    expect(wrapText('anything', 0, style, metrics)).toEqual(['anything']);
  });

  it('is deterministic: the same input always wraps identically', () => {
    const first = wrapText('check the stock level', TEN_CHARACTERS, style, metrics);
    const second = wrapText('check the stock level', TEN_CHARACTERS, style, metrics);

    expect(first).toEqual(second);
  });
});
