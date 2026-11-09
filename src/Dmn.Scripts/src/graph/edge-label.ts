import type { Bounds, DiagramEdge } from '../interop/contracts.js';

/** The size of the box an edge label occupies when the document gives it no bounds. */
export const DEFAULT_EDGE_LABEL_WIDTH = 120;
export const DEFAULT_EDGE_LABEL_HEIGHT = 30;

/** The text an edge shows on the canvas: its label or name, never an identifier or kind. */
export function edgeLabelText(edge: DiagramEdge): string {
  const text = edge.label ?? edge.name ?? '';
  return text.trim().length === 0 ? '' : text;
}

/**
 * Where an edge's label is drawn: its own bounds, or a view-only box centred on the route's
 * midpoint. The default box is never written back unless the user moves the label.
 */
export function edgeLabelBox(edge: DiagramEdge): Bounds | undefined {
  if (edge.labelBounds != null) return edge.labelBounds;
  const points = edge.waypoints ?? [];
  const first = points[0];
  const last = points.at(-1);
  if (first === undefined || last === undefined) return undefined;
  return {
    x: (first.x + last.x) / 2 - DEFAULT_EDGE_LABEL_WIDTH / 2,
    y: (first.y + last.y) / 2 - DEFAULT_EDGE_LABEL_HEIGHT / 2,
    width: DEFAULT_EDGE_LABEL_WIDTH,
    height: DEFAULT_EDGE_LABEL_HEIGHT,
  };
}
