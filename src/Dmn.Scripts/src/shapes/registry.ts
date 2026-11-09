import { dia, shapes } from '@joint/core';

import { FILL, LABEL_COLOR, STROKE, STROKE_THIN } from './constants.js';

/**
 * The DRD cell types. Each node draws its whole notation from one markup — outline, decorations,
 * logic glyph, drill-down affordance and label — so an update changes attributes on existing SVG
 * nodes instead of replacing cells.
 */
export const DmnNode = dia.Element.define('dmn.Node', {
  attrs: {
    // Full-box hit target; enabled only for text annotations, whose open bracket outline leaves the box unpainted.
    hit: { width: 'calc(w)', height: 'calc(h)', fill: 'transparent', stroke: 'none', pointerEvents: 'none' },
    body: { fill: FILL, stroke: STROKE, strokeWidth: STROKE_THIN, strokeLinejoin: 'round' },
    decor: { fill: 'none', stroke: STROKE, strokeWidth: STROKE_THIN, pointerEvents: 'none' },
    arrow: { fill: STROKE, stroke: 'none', pointerEvents: 'none' },
    logic: { fill: STROKE, stroke: 'none', pointerEvents: 'none' },
    label: { fill: LABEL_COLOR, pointerEvents: 'none' },
    listed: { fill: LABEL_COLOR, pointerEvents: 'none' },
    drillHit: { fill: 'transparent', stroke: 'none' },
    drillIcon: { fill: 'none', stroke: STROKE, strokeWidth: 1.5, pointerEvents: 'none' },
  },
}, {
  markup: [
    { tagName: 'rect', selector: 'hit', className: 'dmn-shape__hit' },
    { tagName: 'path', selector: 'body', className: 'dmn-shape__body' },
    { tagName: 'path', selector: 'decor', className: 'dmn-shape__decor' },
    { tagName: 'path', selector: 'arrow', className: 'dmn-shape__arrow' },
    { tagName: 'path', selector: 'logic', className: 'dmn-shape__logic' },
    { tagName: 'text', selector: 'label', className: 'dmn-shape__label' },
    { tagName: 'text', selector: 'listed', className: 'dmn-shape__listed' },
    {
      tagName: 'g',
      selector: 'drill',
      className: 'dmn-drill-down',
      children: [
        { tagName: 'rect', selector: 'drillHit', className: 'dmn-drill-down__hit' },
        { tagName: 'path', selector: 'drillIcon', className: 'dmn-drill-down__icon' },
      ],
    },
  ],
});

/** An external label: a DMNLabel with its own bounds. */
export const DmnLabel = dia.Element.define('dmn.Label', {
  attrs: {
    root: { pointerEvents: 'none' },
    // Only connector labels take the pointer (see DmnCanvas.css), so they can be dragged as in BPMN.
    hit: { width: 'calc(w)', height: 'calc(h)', fill: 'transparent', stroke: 'none' },
    label: { fill: LABEL_COLOR },
  },
}, {
  markup: [
    { tagName: 'rect', selector: 'hit', className: 'dmn-label__hit' },
    { tagName: 'text', selector: 'label', className: 'dmn-shape__label' },
  ],
});

/** A requirement or association; the wrapper is the wide transparent hit target. */
export const DmnRequirement = dia.Link.define('dmn.Requirement', {
  attrs: {
    wrapper: { connection: true, fill: 'none', stroke: 'transparent', strokeWidth: 10, strokeLinejoin: 'round', pointerEvents: 'stroke' },
    line: { connection: true, fill: 'none', stroke: STROKE, strokeWidth: STROKE_THIN, strokeLinejoin: 'round' },
  },
}, {
  markup: [
    { tagName: 'path', selector: 'wrapper', className: 'dmn-edge__hit' },
    { tagName: 'path', selector: 'line', className: 'dmn-edge__line' },
  ],
});

/** Cell namespace for the graph and paper: standard shapes plus the DMN ones. */
export const dmnCellNamespace = {
  ...shapes,
  dmn: { Node: DmnNode, Label: DmnLabel, Requirement: DmnRequirement },
};
