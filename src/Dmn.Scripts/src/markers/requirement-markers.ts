import { EdgeKind } from '../interop/contracts.js';
import { STROKE } from '../shapes/constants.js';

/** A JointJS marker definition. */
export type MarkerAttrs = Readonly<Record<string, string | number>>;

const NONE: MarkerAttrs = { type: 'path', d: 'M 0 0', fill: 'none' };
const FILLED_ARROW: MarkerAttrs = { type: 'path', d: 'M 10 -5 0 0 10 5 z', fill: STROKE, stroke: STROKE, 'stroke-width': 1 };
const OPEN_ARROW: MarkerAttrs = { type: 'path', d: 'M 10 -5 0 0 10 5', fill: 'none', stroke: STROKE, 'stroke-width': 1.2 };
const FILLED_CIRCLE: MarkerAttrs = { type: 'circle', r: 4, cx: 4, fill: STROKE, stroke: STROKE };

export interface RequirementStyle {
  readonly sourceMarker: MarkerAttrs;
  readonly targetMarker: MarkerAttrs;
  readonly strokeDasharray: string | null;
  readonly strokeLinecap: 'butt' | 'round';
}

/**
 * DMN 1.6 notation: information requirements are solid with a filled arrow, knowledge
 * requirements dashed with an open arrow, authority requirements dashed ending in a filled
 * circle, and associations dotted with optional open arrows.
 */
export function requirementStyle(kind: number, associationDirection = 0): RequirementStyle {
  switch (kind) {
    case EdgeKind.InformationRequirement:
      return { sourceMarker: NONE, targetMarker: FILLED_ARROW, strokeDasharray: null, strokeLinecap: 'butt' };
    case EdgeKind.KnowledgeRequirement:
      return { sourceMarker: NONE, targetMarker: OPEN_ARROW, strokeDasharray: '5 4', strokeLinecap: 'butt' };
    case EdgeKind.AuthorityRequirement:
      return { sourceMarker: NONE, targetMarker: FILLED_CIRCLE, strokeDasharray: '5 4', strokeLinecap: 'butt' };
    case EdgeKind.Association:
      return {
        sourceMarker: associationDirection === 2 ? OPEN_ARROW : NONE,
        targetMarker: associationDirection > 0 ? OPEN_ARROW : NONE,
        strokeDasharray: '1 4',
        strokeLinecap: 'round',
      };
    default:
      return { sourceMarker: NONE, targetMarker: NONE, strokeDasharray: '5 4', strokeLinecap: 'butt' };
  }
}
