import { dia, util } from '@joint/core';

import type { CellSpec } from './projection.js';

/**
 * `set` replaces `attrs` wholesale, which would drop the type defaults (such as a link's
 * `connection: true`) that `addCell` merged in; layer the spec over those defaults again.
 */
function withDefaultAttrs(cell: dia.Cell, props: Readonly<Record<string, unknown>>): Record<string, unknown> {
  if (props.attrs === undefined) return { ...props };
  const defaults = util.result(cell, 'defaults') as { attrs?: Record<string, unknown> } | undefined;
  return { ...props, attrs: util.merge({}, defaults?.attrs ?? {}, props.attrs) };
}

/** What one reconciliation pass did; tests and diagnostics read it. */
export interface RenderStats {
  readonly added: number;
  readonly updated: number;
  readonly removed: number;
  readonly unchanged: number;
}

/**
 * Applies cell specifications to the graph by key.
 *
 * A cell whose signature is unchanged is not touched at all, so its SVG nodes, focus and
 * highlighters survive an authoritative update that equals the preview. Changed cells are updated
 * in place; only a type change replaces a cell. Every pass runs in one graph batch.
 */
export class DocumentRenderer {
  readonly #graph: dia.Graph;
  readonly #signatures = new Map<string, string>();

  public constructor(graph: dia.Graph) {
    this.#graph = graph;
  }

  public render(specs: readonly CellSpec[]): RenderStats {
    let added = 0;
    let updated = 0;
    let removed = 0;
    let unchanged = 0;
    const wanted = new Set(specs.map((spec) => spec.id));
    this.#graph.startBatch('dmn-render');
    try {
      for (const cell of this.#graph.getCells()) {
        const id = String(cell.id);
        if (!wanted.has(id)) {
          cell.remove();
          this.#signatures.delete(id);
          removed++;
        }
      }
      for (const spec of specs) {
        const existing = this.#graph.getCell(spec.id) as dia.Cell | undefined;
        if (existing?.get('type') === spec.type) {
          if (this.#signatures.get(spec.id) === spec.signature) {
            unchanged++;
            continue;
          }
          existing.set(withDefaultAttrs(existing, spec.props));
          updated++;
        } else {
          existing?.remove();
          this.#graph.addCell({ id: spec.id, type: spec.type, ...spec.props });
          added++;
        }
        this.#signatures.set(spec.id, spec.signature);
      }
    } finally {
      this.#graph.stopBatch('dmn-render');
    }
    return { added, updated, removed, unchanged };
  }

  public clear(): void {
    this.#signatures.clear();
    this.#graph.resetCells([]);
  }
}
