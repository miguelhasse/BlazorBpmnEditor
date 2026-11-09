/**
 * Visual constants shared by every DRD shape, chosen to match the BPMN canvas so a DMN diagram
 * and a BPMN diagram on the same page carry the same visual weight.
 */
export const STROKE_THIN = 1.5;
export const STROKE_THICK = 3;
export const LABEL_FONT_FAMILY = 'var(--dmn-font-family)';
export const LABEL_FONT_SIZE = 12;
export const LABEL_LINE_HEIGHT = 1.2;
export const LABEL_PADDING_X = 4;
export const LABEL_PADDING_Y = 2;
export const GRID_SIZE = 10;

/** Grid drawing and snapping, shaped like the BPMN canvas's grid options. */
export interface GridOptions {
  readonly size: number;
  readonly isVisible: boolean;
  readonly snapEnabled: boolean;
}

/** BPMN's `GridOptions.Default`: a 10-unit dot grid is drawn, moves are not snapped to it (alignment guides still apply). */
export const DEFAULT_GRID: GridOptions = Object.freeze({ size: GRID_SIZE, isVisible: true, snapEnabled: false });
export const MIN_SHAPE_SIZE = 20;

const DECISION_SIZE = Object.freeze({ width: 160, height: 60 });

/**
 * The size a new element of each `DmnDiagramShapeKind` is created at, keyed by the numeric kind.
 * Canonical editor sizes, so elements of the same type always start the same size. Mirrors
 * `DmnDiagramShapeDefaults` in C#; an architecture test keeps the two in step.
 */
export const DEFAULT_SHAPE_SIZES: Readonly<Record<number, { readonly width: number; readonly height: number }>> = Object.freeze({
  1: DECISION_SIZE,
  2: Object.freeze({ width: 160, height: 50 }),
  3: Object.freeze({ width: 160, height: 60 }),
  4: Object.freeze({ width: 160, height: 60 }),
  5: Object.freeze({ width: 520, height: 300 }),
  6: Object.freeze({ width: 160, height: 50 }),
});

/** The creation size of a shape kind, falling back to a Decision's. */
export function defaultShapeSize(kind: number): { readonly width: number; readonly height: number } {
  return DEFAULT_SHAPE_SIZES[kind] ?? DECISION_SIZE;
}
export const NUDGE_STEP = 10;
export const GLYPH_SIZE = 14;
export const GLYPH_INSET = 4;
export const DRILL_SIZE = 16;
export const ALIGN_TOLERANCE = 5;

/** CSS custom properties the shapes paint with; the theme defines them. */
export const STROKE = 'var(--dmn-stroke)';
export const FILL = 'var(--dmn-fill)';
export const LABEL_COLOR = 'var(--dmn-label-color)';
export const SELECTION_COLOR = 'var(--dmn-selection-color)';
