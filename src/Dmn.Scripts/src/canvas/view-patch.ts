import type { DiagramView, DiagramViewPatch } from '../interop/contracts.js';

interface Keyed {
  readonly key: string;
}

/**
 * Rebuilds the next authoritative view from the previous one. Unchanged items keep their object
 * identity, so projection caches can reuse them without comparing content.
 */
export function applyViewPatch(view: DiagramView, patch: DiagramViewPatch): DiagramView | null {
  const shapes = merge(view.shapes ?? [], patch.shapeOrder, patch.shapes);
  const edges = merge(view.edges ?? [], patch.edgeOrder, patch.edges);
  if (shapes === null || edges === null) return null;
  const { baseRevision: _base, revision: _revision, shapeOrder: _shapeOrder, edgeOrder: _edgeOrder, ...fields } = patch;
  return { ...view, ...fields, shapes, edges };
}

function merge<T extends Keyed>(items: readonly T[], order: readonly string[] | null | undefined, changed: readonly T[]): T[] | null {
  const byKey = new Map<string, T>();
  for (const item of items) byKey.set(item.key, item);
  if (order == null) {
    // Same membership and order: only replace changed items in place.
    const replacements = new Map<string, T>();
    for (const item of changed) {
      if (!byKey.has(item.key)) return null;
      replacements.set(item.key, item);
    }
    return items.map((item) => replacements.get(item.key) ?? item);
  }
  for (const item of changed) byKey.set(item.key, item);
  const merged: T[] = [];
  for (const key of order) {
    const item = byKey.get(key);
    if (item === undefined) return null;
    merged.push(item);
  }
  return merged;
}
