import { dia, g } from '@joint/core';

import { DEFAULT_GRID } from '../shapes/constants.js';
import { dmnCellNamespace } from '../shapes/registry.js';

/**
 * The JointJS graph and paper behind one canvas.
 *
 * The paper is mounted on an element of its own inside the Blazor-rendered host, so removing it
 * never detaches the host. JointJS's own interactivity stays off: every gesture is interpreted by
 * the interaction controller, which previews locally and commits through Blazor.
 *
 * The paper updates asynchronously so JointJS can virtualize large diagrams, but every render is
 * flushed synchronously: callers always see the DOM of the view they just rendered.
 */
export class PaperHost {
  public readonly graph: dia.Graph;
  public readonly paper: dia.Paper;
  public readonly element: HTMLDivElement;
  readonly #pinned: (key: string) => boolean;
  #culling = false;

  /** @param pinned Keys that must stay mounted while culling (selection, focus, hover). */
  public constructor(host: HTMLElement, pinned: (key: string) => boolean = () => false) {
    this.#pinned = pinned;
    this.element = document.createElement('div');
    this.element.className = 'dmn-joint-paper';
    host.prepend(this.element);
    this.graph = new dia.Graph({}, { cellNamespace: dmnCellNamespace });
    this.paper = new dia.Paper({
      el: this.element,
      model: this.graph,
      cellViewNamespace: dmnCellNamespace,
      width: '100%',
      height: '100%',
      gridSize: DEFAULT_GRID.snapEnabled ? DEFAULT_GRID.size : 1,
      drawGridSize: DEFAULT_GRID.size,
      drawGrid: DEFAULT_GRID.isVisible ? { name: 'dot', args: [{ color: 'var(--dmn-grid-color)' }] } : false,
      background: { color: 'var(--dmn-canvas-background)' },
      interactive: false,
      async: true,
      sorting: dia.Paper.sorting.APPROX,
      /*
       * Only large diagrams are culled. The drawn cells are the accessible representation here, so a
       * culled item would also be missing for assistive technology; ordinary DRDs stay fully mounted,
       * and big ones always keep the selection, the roving tab stop and the hovered item mounted.
       */
      viewport: (view, isMounted) => this.#isVisible(view as { readonly model?: unknown }, isMounted),
      preventDefaultBlankAction: false,
      preventDefaultViewAction: false,
      defaultConnectionPoint: { name: 'anchor' },
      defaultAnchor: { name: 'center' },
    });
    this.paper.svg.setAttribute('role', 'presentation');
  }

  /**
   * Applies pending view updates now and turns culling on or off for the diagram's size, so the
   * DOM reflects the last render before anything reads it.
   */
  public flush(shapeCount: number): void {
    const culling = shapeCount > CULL_THRESHOLD;
    const toggled = culling !== this.#culling;
    this.#culling = culling;
    if (culling || toggled) this.paper.updateCellsVisibility();
    else this.paper.updateViews();
  }

  /** The `<g>` above every cell, in model coordinates, for handles and guides. */
  public get toolLayer(): SVGGElement {
    return this.paper.getLayerView('tools').el as unknown as SVGGElement;
  }

  public destroy(): void {
    this.paper.off();
    this.graph.off();
    this.paper.remove();
    this.graph.clear();
    this.element.remove();
  }

  #isVisible(view: { readonly model?: unknown }, isMounted: boolean): boolean {
    const cell = view.model;
    if (!(cell instanceof dia.Cell)) return true;
    // A removed cell keeps its state: mounting it would cancel the pending removal of its view.
    if (cell.graph !== this.graph) return isMounted;
    if (!this.#culling) return true;
    const key = cell.get('dmnKey') as string | undefined;
    if (key !== undefined && this.#pinned(key)) return true;
    const area = visibleMargin(this.paper);
    if (cell.isElement()) return area.intersect(cell.getBBox()) !== null;
    // Relationships carry explicit end points, so their box comes from the model, not a route.
    const link = cell as dia.Link;
    const points = [link.source(), link.target(), ...link.vertices()]
      .filter((point): point is { x: number; y: number } => typeof point.x === 'number' && typeof point.y === 'number');
    if (points.length === 0) return true;
    const xs = points.map((point) => point.x);
    const ys = points.map((point) => point.y);
    const box = new g.Rect(Math.min(...xs), Math.min(...ys), Math.max(...xs) - Math.min(...xs), Math.max(...ys) - Math.min(...ys));
    return area.intersect(box.inflate(LINK_CLEARANCE, LINK_CLEARANCE)) !== null;
  }
}

/** Diagrams up to this many drawn shapes are never culled. */
export const CULL_THRESHOLD = 300;

const LINK_CLEARANCE = 20;

let visibleMarginCache: { readonly paper: dia.Paper; readonly key: string; readonly margin: g.Rect } | null = null;

/**
 * The visible area plus a screen's worth of margin each way, computed once per task: `getArea()`
 * forces a style recalculation and the culling pass asks about every cell.
 */
function visibleMargin(paper: dia.Paper): g.Rect {
  const { a, d, e, f } = paper.matrix();
  const key = [a, d, e, f].join();
  if (visibleMarginCache?.paper === paper && visibleMarginCache.key === key) return visibleMarginCache.margin;
  const area = paper.getArea();
  const margin = area.inflate(area.width, area.height);
  const entry = { paper, key, margin };
  visibleMarginCache = entry;
  queueMicrotask(() => {
    if (visibleMarginCache === entry) visibleMarginCache = null;
  });
  return margin;
}
