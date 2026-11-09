import * as constants from '../shapes/constants.js';
import type { FontMetricsProvider, LabelFontStyle } from './font-metrics.js';
import { wrapText } from './word-wrap.js';

export const defaultLabelFont: LabelFontStyle = {
  fontFamily: constants.LABEL_FONT_FAMILY,
  fontSize: constants.LABEL_FONT_SIZE,
  fontWeight: 'normal',
  lineHeight: constants.LABEL_LINE_HEIGHT,
};

/** Explicit lines and their anchor, so the browser never decides where a label breaks. */
export interface LabelLayout {
  readonly text: string;
  readonly lineHeight: number;
  readonly x: number;
  readonly y: number;
  readonly anchor: 'start' | 'middle';
}

/**
 * Wraps `text` into a box of `width` × `height` (relative to the box origin). `align` decides
 * whether the block is centred, as inside a shape, centred along the top, as on an expanded
 * decision service whose body holds other shapes, or starts at the top-left, as inside a text
 * annotation.
 */
export function layoutLabel(
  text: string,
  width: number,
  height: number,
  metrics: FontMetricsProvider,
  align: 'center' | 'top' | 'top-left' = 'center',
  style: LabelFontStyle = defaultLabelFont,
): LabelLayout {
  const inner = Math.max(0, width - constants.LABEL_PADDING_X * 2);
  const lines = text === '' ? [] : wrapText(text, inner, style, metrics);
  const lineHeight = metrics.lineHeight(style);
  if (align === 'top-left') {
    return {
      text: lines.join('\n'),
      lineHeight,
      x: constants.LABEL_PADDING_X + 4,
      y: constants.LABEL_PADDING_Y + lineHeight / 2 + 2,
      anchor: 'start',
    };
  }

  const blockHeight = lines.length * lineHeight;
  if (align === 'top') {
    return {
      text: lines.join('\n'),
      lineHeight,
      x: width / 2,
      y: constants.LABEL_PADDING_Y + lineHeight / 2 + 2,
      anchor: 'middle',
    };
  }

  return {
    text: lines.join('\n'),
    lineHeight,
    x: width / 2,
    y: (height - blockHeight) / 2 + lineHeight / 2,
    anchor: 'middle',
  };
}

/** JointJS text attributes for a computed layout. */
export function toLabelAttrs(layout: LabelLayout): Record<string, unknown> {
  return {
    text: layout.text,
    x: layout.x,
    y: layout.y,
    textAnchor: layout.anchor,
    textVerticalAnchor: 'middle',
    lineHeight: layout.lineHeight,
    fontSize: constants.LABEL_FONT_SIZE,
    fontFamily: constants.LABEL_FONT_FAMILY,
    fill: constants.LABEL_COLOR,
  };
}
