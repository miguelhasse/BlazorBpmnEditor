import type { dia } from '@joint/core';

import { ShapeKind, type Bounds, type DiagramEdge, type DiagramShape, type LabelEditRequest } from '../interop/contracts.js';
import { edgeLabelBox } from '../graph/edge-label.js';
import * as constants from '../shapes/constants.js';

/** The rendered text box when there is one, otherwise the line a label would start on. */
interface Measured {
  readonly region: DOMRect;
  readonly text: DOMRect | null;
}

const MINIMUM_WIDTH = 80;

/** The unscaled line height every DMN label is drawn with. */
export const LABEL_EDIT_LINE_HEIGHT = constants.LABEL_FONT_SIZE * constants.LABEL_LINE_HEIGHT;

/** Where on a shape its own label is drawn, in diagram coordinates. */
export function shapeLabelRegion(shape: DiagramShape): Bounds | undefined {
  if (shape.labelBounds != null) return shape.labelBounds;
  const bounds = shape.bounds;
  if (bounds == null) return undefined;
  if (shape.kind === ShapeKind.DecisionService && shape.isCollapsed !== true) {
    return { x: bounds.x, y: bounds.y, width: bounds.width, height: LABEL_EDIT_LINE_HEIGHT + constants.LABEL_PADDING_Y * 2 + 4 };
  }
  if (shape.kind === ShapeKind.TextAnnotation) {
    const inset = constants.LABEL_PADDING_X + 4;
    return { x: bounds.x + inset, y: bounds.y + constants.LABEL_PADDING_Y + 2, width: Math.max(0, bounds.width - inset * 2), height: bounds.height };
  }
  return bounds;
}

/**
 * The client box the inline editor covers, as BPMN measures it: anchored on the drawn text (or the
 * label's region while nothing is drawn), as wide as that text and never narrower than a minimum
 * width or shorter than one line at the current zoom. `contentHeight` is the wrapped text's height
 * once the editor has measured it; the box grows evenly around a centred label and downward and to
 * the right from a top-left aligned one.
 */
export function editorBox(
  measured: Measured, scale: number, topLeft: boolean, contentHeight?: number,
): { left: number; top: number; width: number; height: number } {
  const anchor = measured.text ?? measured.region;
  const lineHeight = LABEL_EDIT_LINE_HEIGHT * scale;
  const width = Math.max(anchor.width, MINIMUM_WIDTH * scale);
  const height = Math.max(contentHeight ?? measured.text?.height ?? 0, lineHeight);
  if (topLeft) return { left: anchor.left, top: anchor.top, width, height };
  return {
    left: anchor.left + (anchor.width - width) / 2,
    top: anchor.top + (anchor.height - height) / 2,
    width,
    height,
  };
}

/**
 * Measures a label for the Blazor inline editor and keeps the open editor over it, as BPMN does:
 * once per frame after it appears, as the text changes and as the viewport moves, the editor keeps
 * the label's width so the text wraps, and its height follows the wrapped text.
 */
export class LabelEditPlacement {
  readonly #host: HTMLElement;
  readonly #paper: dia.Paper;
  #open: { key: string; shape: DiagramShape | undefined; edge: DiagramEdge | undefined } | null = null;
  #frame = 0;

  public constructor(host: HTMLElement, paper: dia.Paper, signal: AbortSignal) {
    this.#host = host;
    this.#paper = paper;
    const schedule = (): void => { this.#schedule(); };
    paper.on('scale translate resize', schedule);
    const view = host.ownerDocument.defaultView ?? window;
    view.addEventListener('resize', schedule, { signal });
    view.addEventListener('scroll', schedule, { capture: true, passive: true, signal });
    const parent = host.parentElement;
    parent?.addEventListener('input', this.#input, { signal });
    // The editor is rendered by Blazor after the request; lay it out as soon as it appears.
    let observer: MutationObserver | null = null;
    if (parent !== null) {
      observer = new MutationObserver(schedule);
      observer.observe(parent, { childList: true });
    }
    signal.addEventListener('abort', () => {
      paper.off('scale translate resize', schedule);
      observer?.disconnect();
      window.cancelAnimationFrame(this.#frame);
    }, { once: true });
  }

  /** What the inline editor needs to open over `shape` or `edge`, in client pixels. */
  public request(shape: DiagramShape | undefined, edge: DiagramEdge | undefined): LabelEditRequest | null {
    const key = shape?.key ?? edge?.key;
    if (key === undefined) return null;
    const box = this.#box(shape, edge);
    if (box === null) return null;
    this.#open = { key, shape, edge };
    return {
      key,
      elementKind: shape === undefined ? 1 : 0,
      text: shape?.label ?? shape?.name ?? edge?.label ?? edge?.name ?? '',
      ...box,
      fontSize: constants.LABEL_FONT_SIZE,
      lineHeight: LABEL_EDIT_LINE_HEIGHT,
      scale: this.#paper.scale().sx,
      textAlign: shape?.kind === ShapeKind.TextAnnotation ? 'left' : 'center',
    };
  }

  #box(shape: DiagramShape | undefined, edge: DiagramEdge | undefined, contentHeight?: number): { left: number; top: number; width: number; height: number } | null {
    const key = shape?.key ?? edge?.key ?? '';
    const region = shape === undefined ? edge === undefined ? undefined : edgeLabelBox(edge) : shapeLabelRegion(shape);
    if (region == null) return null;
    const external = shape === undefined || shape.labelBounds != null;
    const owner = external
      ? this.#paper.el.querySelector(`[data-dmn-label-for="${CSS.escape(key)}"]`)
      : this.#paper.el.querySelector(`[data-dmn-key="${CSS.escape(key)}"]`);
    const node = owner?.querySelector('[joint-selector="label"]');
    const rendered = node?.getBoundingClientRect();
    const client = this.#paper.localToClientRect(region);
    return editorBox({
      region: new DOMRect(client.x, client.y, client.width, client.height),
      text: rendered === undefined || rendered.width === 0 || rendered.height === 0 ? null : rendered,
    }, this.#paper.scale().sx, shape?.kind === ShapeKind.TextAnnotation, contentHeight);
  }

  /** The editor that belongs to this canvas: a sibling of the host, rendered by DmnJointDiagram. */
  #editor(): HTMLElement | null {
    const open = this.#open;
    if (open === null) return null;
    const editor = this.#host.parentElement?.querySelector<HTMLElement>(`:scope > .dmn-label-editor[data-dmn-label-edit="${CSS.escape(open.key)}"]`) ?? null;
    if (editor === null) this.#open = null;
    return editor;
  }

  readonly #input = (event: Event): void => {
    const open = this.#open;
    const editor = open === null ? null : this.#host.parentElement?.querySelector(`:scope > .dmn-label-editor[data-dmn-label-edit="${CSS.escape(open.key)}"]`);
    if (editor == null || !(event.target instanceof Node) || !editor.contains(event.target)) return;
    this.#schedule();
  };

  #schedule(): void {
    if (this.#frame !== 0 || this.#open === null) return;
    this.#frame = window.requestAnimationFrame(() => {
      this.#frame = 0;
      this.layout();
    });
  }

  /** Fits the open editor to its wrapped text over the label it replaces. */
  public layout(): void {
    const open = this.#open;
    const editor = this.#editor();
    const input = editor?.querySelector<HTMLTextAreaElement>('textarea');
    if (open === null || editor == null || input == null) return;
    const scale = this.#paper.scale().sx;
    const lineHeight = LABEL_EDIT_LINE_HEIGHT * scale;
    const seed = this.#box(open.shape, open.edge);
    if (seed === null) return;
    // Measure at the final width so the text wraps where it will be shown.
    editor.style.width = `${String(seed.width)}px`;
    input.style.fontSize = `${String(constants.LABEL_FONT_SIZE * scale)}px`;
    input.style.lineHeight = `${String(lineHeight)}px`;
    input.style.height = '0px';
    const height = Math.max(lineHeight, input.scrollHeight);
    input.style.height = `${String(height)}px`;
    const box = this.#box(open.shape, open.edge, height) ?? seed;
    editor.style.left = `${String(box.left)}px`;
    editor.style.top = `${String(box.top)}px`;
    editor.style.height = `${String(box.height)}px`;
  }
}
