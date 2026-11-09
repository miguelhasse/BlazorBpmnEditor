import manifest from '../../../../icons/dmn-icons.json' with { type: 'json' };

/** One glyph from `icons/dmn-icons.json`, drawn in a 24×24 box. */
export interface DmnIcon {
  readonly iconId: string;
  readonly upstreamName: string | null;
  readonly isInnerSymbol: boolean;
  readonly codePoint: string | null;
  readonly pathData: string;
  readonly viewBox: string;
  readonly baseline: number;
  readonly alignment: string;
  readonly accessibilityLabel: string;
}

export type IconAssignmentKind = 'shape' | 'edge' | 'logic';

/** The manifest's own coordinate box edge; glyphs are scaled from it. */
export const ICON_BOX = 24;

const icons = new Map<string, DmnIcon>(manifest.icons.map((icon) => [icon.iconId, icon]));
const assignments = new Map(manifest.assignments.map((entry) => [`${entry.kind}:${entry.type}`, entry.iconId]));

export function iconById(iconId: string): DmnIcon | undefined {
  return icons.get(iconId);
}

/** The glyph assigned to a C# enum member name, such as `('logic', 'DecisionTable')`. */
export function iconFor(kind: IconAssignmentKind, type: string): DmnIcon | undefined {
  const iconId = assignments.get(`${kind}:${type}`);
  return iconId === undefined ? undefined : icons.get(iconId);
}

/** `transform` that draws a manifest glyph into a square of `size` at (`x`, `y`). */
export function iconTransform(x: number, y: number, size: number): string {
  const scale = size / ICON_BOX;
  return `translate(${String(x)},${String(y)}) scale(${String(scale)})`;
}
