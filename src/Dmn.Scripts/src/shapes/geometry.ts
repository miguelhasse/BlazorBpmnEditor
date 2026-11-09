import { ShapeKind, type Point } from '../interop/contracts.js';

function path(...segments: (string | number)[]): string {
  return segments.join(' ');
}

/** The outline of a DRD node in its own coordinate box, following DMN 1.6 notation. */
export function outlinePath(kind: number, width: number, height: number, alternativeInput: boolean): string {
  switch (kind) {
    case ShapeKind.InputData:
      if (alternativeInput) {
        const fold = Math.min(width, height) * 0.2;
        return path('M', 0, 0, 'H', width - fold, 'L', width, fold, 'V', height, 'H', 0, 'Z',
          'M', width - fold, 0, 'V', fold, 'H', width);
      }
      {
        const radius = Math.min(height / 2, width / 2);
        return path('M', radius, 0, 'H', width - radius, 'A', radius, height / 2, 0, 0, 1, width - radius, height,
          'H', radius, 'A', radius, height / 2, 0, 0, 1, radius, 0, 'Z');
      }
    case ShapeKind.BusinessKnowledgeModel: {
      const insetX = Math.min(width * 0.11, 15);
      const insetY = Math.min(height * 0.3, 15);
      return path('M', 0, insetY, 'L', insetX, 0, 'H', width, 'V', height - insetY, 'L', width - insetX, height, 'H', 0, 'Z');
    }
    case ShapeKind.KnowledgeSource:
      return path('M', 0, 0, 'H', width, 'V', height * 0.88,
        'C', width * 0.8, height * 0.7, width * 0.68, height * 0.82, width * 0.5, height * 0.88,
        'C', width * 0.3, height * 0.94, width * 0.15, height, 0, height * 0.88, 'Z');
    case ShapeKind.DecisionService: {
      const radius = Math.min(10, width / 4, height / 4);
      return path('M', radius, 0, 'H', width - radius, 'A', radius, radius, 0, 0, 1, width, radius,
        'V', height - radius, 'A', radius, radius, 0, 0, 1, width - radius, height,
        'H', radius, 'A', radius, radius, 0, 0, 1, 0, height - radius,
        'V', radius, 'A', radius, radius, 0, 0, 1, radius, 0, 'Z');
    }
    case ShapeKind.TextAnnotation: {
      const cap = Math.min(10, width);
      return path('M', cap, 0, 'H', 0, 'V', height, 'H', cap);
    }
    default:
      return path('M', 0, 0, 'H', width, 'V', height, 'H', 0, 'Z');
  }
}

/** The decision-service divider, translated from diagram space into the shape's box. */
export function dividerPath(points: readonly Point[], origin: Point): string {
  if (points.length < 2) return '';
  return points.map((point, index) => `${index === 0 ? 'M' : 'L'} ${String(point.x - origin.x)} ${String(point.y - origin.y)}`).join(' ');
}

/** The ⊞ mark a collapsed decision service carries at its bottom centre. */
export function collapsedMarkPath(width: number, height: number): string {
  const size = Math.min(12, Math.min(width, height) * 0.25);
  const left = width / 2 - size / 2;
  const top = height - size * 1.25;
  return path('M', left, top, 'h', size, 'v', size, 'h', -size, 'Z',
    'M', left + size * 0.2, top + size * 0.5, 'h', size * 0.6,
    'M', left + size * 0.5, top + size * 0.2, 'v', size * 0.6);
}

/** The arrow drawn inside the alternative (document-style) input data shape. */
export function inputArrowPath(width: number, height: number): string {
  const x = width * 0.08;
  const y = height * 0.08;
  const w = width * 0.2;
  const h = height * 0.16;
  return path('M', x, y + h * 0.3, 'H', x + w * 0.55, 'V', y, 'L', x + w, y + h * 0.5,
    'L', x + w * 0.55, y + h, 'V', y + h * 0.7, 'H', x, 'Z');
}

/** Moves every point that belongs to a moved shape; shared by previews and commits. */
export function scalePoint(point: Point, from: { x: number; y: number; width: number; height: number },
  to: { x: number; y: number; width: number; height: number }): Point {
  return {
    x: to.x + (point.x - from.x) * (from.width === 0 ? 1 : to.width / from.width),
    y: to.y + (point.y - from.y) * (from.height === 0 ? 1 : to.height / from.height),
  };
}
