import type { dia } from '@joint/core';
import type { DiagramView } from '../interop/contracts.js';
import { visibleEdges, visibleShapes } from '../graph/projection.js';
import { format, type CanvasText } from './accessible-name.js';

/**
 * Roving focus over the drawn DRD items.
 *
 * Left/Right and Home/End reach every shape and relationship in document order. Up/Down follow
 * incoming/outgoing requirements, through the connector itself; disconnected items fall back to
 * document order. An empty canvas keeps its host focusable.
 */
export class CanvasAccessibility {
  readonly #paper: dia.Paper;
  readonly #host: HTMLElement;
  readonly #summary: HTMLParagraphElement;
  #view: DiagramView = {};
  #order: string[] = [];
  #current: string | null = null;
  #tabbed: string | null = null;
  /** Keys whose cells were added since the last pass and so carry no tab stop yet. */
  readonly #added = new Set<string>();

  public constructor(paper: dia.Paper, host: HTMLElement, label: string) {
    this.#paper = paper;
    this.#host = host;
    this.#summary = document.createElement('p');
    this.#summary.className = 'dmn-canvas-summary';
    this.#summary.setAttribute('aria-live', 'polite');
    this.#summary.setAttribute('aria-atomic', 'true');
    host.append(this.#summary);
    paper.model.on('add', (cell: dia.Cell) => {
      const key = cell.get('dmnKey') as string | undefined;
      if (key !== undefined) this.#added.add(key);
    });
    host.setAttribute('aria-roledescription', label);
    if (!host.hasAttribute('aria-label')) host.setAttribute('aria-label', label);
  }

  public get current(): string | null {
    return this.#current;
  }

  public get order(): readonly string[] {
    return this.#order;
  }

  /** Describes authoritative content only, never pointer previews. */
  public describe(view: DiagramView, text: CanvasText): void {
    const shapes = visibleShapes(view).length;
    const edges = visibleEdges(view).length;
    const diagramName = view.name?.trim() ?? '';
    const name = diagramName.length > 0 ? diagramName : text('Canvas.Diagram', 'Diagram');
    const summary = format(text('Canvas.Summary', '{0}: {1}, {2}.'), name,
      format(text(shapes === 1 ? 'Canvas.ShapeOne' : 'Canvas.ShapeMany', shapes === 1 ? '{0} shape' : '{0} shapes'), shapes),
      format(text(edges === 1 ? 'Canvas.ConnectorOne' : 'Canvas.ConnectorMany', edges === 1 ? '{0} connector' : '{0} connectors'), edges));
    if (this.#summary.textContent !== summary) this.#summary.textContent = summary;
  }

  /** Uses the displayed topology for keyboard navigation. Cells own their accessible names. */
  public setView(view: DiagramView): void {
    this.#view = view;
  }

  public destroy(): void {
    this.#summary.remove();
  }

  /** Re-applies tab stops after a render; keeps the current key when it still exists. */
  public sync(order: readonly string[], preferred?: string | null): void {
    const previousIndex = this.#current === null ? 0 : Math.max(0, this.#order.indexOf(this.#current));
    const reordered = !sameOrder(this.#order, order);
    if (reordered) this.#order = [...order];
    const present = reordered ? new Set(order) : null;
    const has = (key: string): boolean => present === null ? this.#order.includes(key) : present.has(key);
    if (preferred !== undefined && preferred !== null && has(preferred)) this.#current = preferred;
    if (this.#current === null || !has(this.#current)) this.#current = order[Math.min(previousIndex, order.length - 1)] ?? null;
    // Only a changed order touches every item; otherwise just the old and new tab stops and new cells.
    const keys = reordered ? order : [...this.#added, ...(this.#tabbed === null ? [] : [this.#tabbed]), ...(this.#current === null ? [] : [this.#current])];
    for (const key of keys) {
      const element = this.element(key);
      const tabIndex = key === this.#current ? '0' : '-1';
      if (element !== null && element.getAttribute('tabindex') !== tabIndex) element.setAttribute('tabindex', tabIndex);
    }
    this.#added.clear();
    this.#tabbed = this.#current;
    // Empty canvases remain reachable; populated canvases have one roving document tab stop.
    this.#host.tabIndex = order.length === 0 ? 0 : -1;
  }

  public element(key: string): SVGElement | null {
    const cell = this.#cell(key);
    if (cell === null) return null;
    const view = this.#paper.findViewByModel(cell) as dia.CellView | undefined;
    return view?.el ?? null;
  }

  public focus(key: string | null = this.#current): boolean {
    if (key === null) return false;
    this.sync(this.#order, key);
    // A culled item is mounted before it takes focus; being the tab stop then keeps it mounted.
    const cell = this.#cell(key);
    if (cell !== null) this.#paper.requireView(cell);
    const element = this.element(key);
    if (element === null) return false;
    element.setAttribute('tabindex', '0');
    element.focus({ preventScroll: true });
    return true;
  }

  /** Moves roving focus; returns the newly focused key. */
  public move(from: string, key: 'ArrowLeft' | 'ArrowRight' | 'ArrowUp' | 'ArrowDown' | 'Home' | 'End'): string | null {
    if (this.#order.length === 0) return null;
    const index = Math.max(0, this.#order.indexOf(from));
    if (key === 'ArrowUp' || key === 'ArrowDown') {
      const edge = this.#view.edges?.find((item) => item.key === from);
      const endpoint = key === 'ArrowUp' ? edge?.sourceShapeKey : edge?.targetShapeKey;
      const incident = this.#view.edges?.find((item) => this.#order.includes(item.key)
        && (key === 'ArrowUp' ? item.targetShapeKey : item.sourceShapeKey) === from);
      const target = endpoint != null && this.#order.includes(endpoint) ? endpoint : incident?.key;
      if (target !== undefined) {
        this.focus(target);
        return target;
      }
    }
    const next = key === 'Home' ? 0
      : key === 'End' ? this.#order.length - 1
        : (index + (key === 'ArrowLeft' || key === 'ArrowUp' ? -1 : 1) + this.#order.length) % this.#order.length;
    const target = this.#order[next] ?? null;
    this.focus(target);
    return target;
  }

  #cell(key: string): dia.Cell | null {
    const model = this.#paper.model;
    for (const id of [`shape:${encodeURIComponent(key)}`, `edge:${encodeURIComponent(key)}`]) {
      const cell = model.getCell(id) as dia.Cell | undefined;
      if (cell !== undefined) return cell;
    }
    return null;
  }
}

function sameOrder(left: readonly string[], right: readonly string[]): boolean {
  if (left.length !== right.length) return false;
  for (let index = 0; index < left.length; index++) if (left[index] !== right[index]) return false;
  return true;
}
