import { dia, highlighters } from '@joint/core';

import { ShapeKind } from '../interop/contracts.js';
import { SELECTION_COLOR } from '../shapes/constants.js';

const SELECTED = 'dmn-selected';

/**
 * Paints selection the way the BPMN canvas does: a mask highlighter around the outline, plus a
 * class and `aria-pressed` on the cell root so styles and assistive technology agree.
 *
 * State lives on the views, never in cell attributes, so selection changes do not alter cell
 * signatures and never cause a re-render. Only cells whose selection changed, or which were added
 * or updated since the last pass, are visited, so a drag frame does not walk the whole diagram.
 */
export class SelectionView {
  readonly #paper: dia.Paper;
  readonly #cellsByKey = new Map<string, Set<string>>();
  readonly #dirty = new Set<string>();
  #shown = new Set<string>();

  public constructor(paper: dia.Paper) {
    this.#paper = paper;
    const graph = paper.model;
    for (const cell of graph.getCells()) this.#track(cell);
    graph.on('add', (cell: dia.Cell) => { this.#track(cell); });
    graph.on('change', (cell: dia.Cell) => { this.#dirty.add(String(cell.id)); });
    graph.on('remove', (cell: dia.Cell) => { this.#untrack(cell); });
    graph.on('reset', () => {
      this.#cellsByKey.clear();
      this.#dirty.clear();
      for (const cell of graph.getCells()) this.#track(cell);
    });
  }

  public sync(selected: ReadonlySet<string>): void {
    const ids = this.#dirty;
    for (const key of this.#shown) if (!selected.has(key)) this.#cellsByKey.get(key)?.forEach((id) => ids.add(id));
    for (const key of selected) if (!this.#shown.has(key)) this.#cellsByKey.get(key)?.forEach((id) => ids.add(id));
    const pending: string[] = [];
    for (const id of ids) {
      const cell = this.#paper.model.getCell(id) as dia.Cell | undefined;
      if (cell === undefined) continue;
      if (!this.#apply(cell, selected)) pending.push(id);
    }
    ids.clear();
    // Views that do not exist yet are painted on a later pass.
    for (const id of pending) ids.add(id);
    this.#shown = new Set(selected);
  }

  public get shown(): ReadonlySet<string> {
    return this.#shown;
  }

  #track(cell: dia.Cell): void {
    const key = cell.get('dmnKey') as string | undefined;
    const id = String(cell.id);
    this.#dirty.add(id);
    if (key === undefined) return;
    let ids = this.#cellsByKey.get(key);
    if (ids === undefined) {
      ids = new Set();
      this.#cellsByKey.set(key, ids);
    }
    ids.add(id);
  }

  #untrack(cell: dia.Cell): void {
    const key = cell.get('dmnKey') as string | undefined;
    const id = String(cell.id);
    this.#dirty.delete(id);
    if (key === undefined) return;
    const ids = this.#cellsByKey.get(key);
    ids?.delete(id);
    if (ids?.size === 0) this.#cellsByKey.delete(key);
  }

  #apply(cell: dia.Cell, selected: ReadonlySet<string>): boolean {
    const key = cell.get('dmnKey') as string | undefined;
    if (key === undefined) return true;
    const view = this.#paper.findViewByModel(cell) as dia.CellView | undefined;
    if (view === undefined) return false;
    const isSelected = selected.has(key);
    const classes = cell.get('dmnClass') as string | undefined;
    const missing = classes?.split(' ').filter((name) => name !== '' && !view.el.classList.contains(name)) ?? [];
    if (missing.length > 0) view.el.classList.add(...missing);
    if (view.el.classList.contains('dmn-is-selected') !== isSelected) view.el.classList.toggle('dmn-is-selected', isSelected);
    if (view.el.getAttribute('aria-pressed') !== String(isSelected)) view.el.setAttribute('aria-pressed', String(isSelected));
    const stroke = singleStroke(cell);
    const highlighted = dia.HighlighterView.get(view, SELECTED) !== null;
    if (isSelected && !highlighted) {
      const attrs = {
        stroke: SELECTION_COLOR, 'stroke-width': 2, 'stroke-linejoin': 'round', 'stroke-linecap': 'round', fill: 'none',
      };
      if (stroke) {
        // Stroke padding grows the whole width and height, so 8 keeps the 4-unit halo of the mask.
        highlighters.stroke.add(view, 'body', SELECTED, { padding: 8, useFirstSubpath: true, layer: dia.Paper.Layers.FRONT, attrs });
      } else if (cell.isLink()) {
        // As BPMN: a closed rounded contour 4 units out from the line, drawn with the connector
        // rather than on the back layer, so its ends are not lost under the shapes it joins.
        highlighters.mask.add(view, 'line', SELECTED, { padding: 4, attrs });
      } else if (cell.get('dmnShapeKind') === ShapeKind.TextAnnotation) {
        // As BPMN: an unfilled open bracket traced in the cell's own layer, so the halo is one closed
        // contour hugging the bracket stroke rather than the region its ends enclose.
        highlighters.mask.add(view, 'body', SELECTED, { padding: 4, attrs });
      } else {
        highlighters.mask.add(view, 'body', SELECTED, { padding: 4, layer: dia.Paper.Layers.BACK, attrs });
      }
    } else if (!isSelected && highlighted) {
      dia.HighlighterView.remove(view, SELECTED);
    }
    return true;
  }
}

/**
 * A decision service is selected by its outer outline only. A mask traces the whole rendered
 * silhouette, divider included, so containers get one stroke around the body, as BPMN does for
 * lanes and groups.
 */
export function singleStroke(cell: dia.Cell): boolean {
  return cell.isElement() && cell.get('dmnShapeKind') === ShapeKind.DecisionService;
}