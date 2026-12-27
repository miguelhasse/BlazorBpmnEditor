import type { dia } from '@joint/core';
import { highlighters } from '@joint/core';

import { findCell, findView } from '../graph/cells.js';
import type { CanvasStringsContract, ElementExecutionContract, ExecutionStateContract, FlowExecutionContract } from '../interop/contracts.js';
import { outlineSelectorOf } from '../shapes/elements.js';
import { buildBadges, type DrawnStatus } from './badges.js';
import { buildMovingToken, motionAllowed, startMovingToken } from './moving-token.js';

/**
 * Draws an engine's view of a running instance over the diagram (implementation plan M6.5).
 *
 * Nothing here touches the model. An execution state is an observation about an engine, not a fact
 * about the document, so it is drawn on top and thrown away — it never enters history, never makes
 * the editor dirty, and never reaches the XML. That is also why the whole thing works in read-only:
 * watching a process run is the case that mode exists for.
 *
 * The overlay is re-applied after every render rather than being assumed to survive one, which is
 * what lets it outlive a switch to another plane and back. Elements not on the active plane simply
 * are not found; when that plane is shown again they are, and the same resident state draws itself
 * over them.
 */
/**
 * The two calls this module makes on `highlighters.addClass`, named locally.
 *
 * The library's own `add` is inherited as `static add<T>(this: { new(): T }, ...)`, and
 * `addClass`'s constructor takes an options object whose `className` is optional — which under
 * `exactOptionalPropertyTypes` makes the two `HighlighterView` instantiations mutually
 * unassignable and the call uncompilable. The behaviour is correct; only the signature is not, so
 * the whole disagreement is confined to this one declaration rather than spread over a cast at
 * every call site (implementation plan risk R2).
 */
interface ClassHighlighter {
  add(cellView: dia.CellView, selector: string, id: string, options: { className: string }): void;
  removeAll(paper: dia.Paper, id: string): void;
}

const classHighlighter = highlighters.addClass as unknown as ClassHighlighter;

export class ExecutionOverlay {
  /** One highlighter id per concern, so re-applying replaces rather than stacks. */
  static readonly #StatusId = 'bpmn-exec-status';
  static readonly #FlowId = 'bpmn-exec-flow';
  static readonly #RecentId = 'bpmn-exec-recent';
  static readonly #DecisionId = 'bpmn-exec-decision';

  readonly #paper: dia.Paper;
  readonly #strings: CanvasStringsContract;

  #state: ExecutionStateContract | null = null;

  /** The badge groups this overlay put into cell views, so it can take them out again. */
  #badges: SVGGElement[] = [];

  /** The moving tokens currently in flight, removed on the next draw if their motion has not ended. */
  #tokens: SVGCircleElement[] = [];

  /**
   * @param paper The paper to draw on.
   */
  public constructor(paper: dia.Paper, strings: CanvasStringsContract) {
    this.#paper = paper;
    this.#strings = strings;
  }

  /** The state currently drawn, or null when none is. */
  public get state(): ExecutionStateContract | null {
    return this.#state;
  }

  /**
   * Replaces the drawn state with a whole new one.
   *
   * Only a new state moves tokens. A redraw after the cell views were replaced shows the same step
   * statically, so re-rendering the diagram never replays a movement the reader has already seen.
   */
  public set(state: ExecutionStateContract): void {
    this.#state = state;
    this.#render(true);
  }

  /** Removes every overlay and forgets the state. */
  public clear(): void {
    this.#state = null;
    this.#erase();
  }

  /** Draws the resident state again, after something replaced the cell views. */
  public draw(): void {
    this.#render(false);
  }

  #render(animate: boolean): void {
    this.#erase();

    const state = this.#state;
    if (state === null) return;

    /*
     * The paper is asynchronous, so a document rendered a moment ago may have no views yet and
     * every lookup below would quietly find nothing. Flushing first is what `reroute.ts` does for
     * the same reason, and an overlay that silently drew nothing would be indistinguishable from
     * an engine that reported nothing.
     */
    this.#paper.updateViews();

    for (const element of state.elements) this.#drawElement(element);

    const moving = animate && motionAllowed(this.#paper.el);
    for (const flow of state.flows) this.#drawFlow(flow, moving, state.tokenAnimationMilliseconds ?? 0);
  }

  /** Drops the overlay. */
  public destroy(): void {
    this.clear();
  }

  #drawElement(state: ElementExecutionContract): void {
    const cell = findCell(this.#paper.model, state.elementId);
    if (cell === undefined) return;

    const view = findView(this.#paper, cell);
    if (view === undefined) return;

    if (state.status !== 'None') {
      classHighlighter.add(view, outlineSelectorOf(cell), ExecutionOverlay.#StatusId, {
        className: statusClassOf(state.status),
      });
    }

    const badges = cell.isElement() ? buildBadges(state, cell.size().width, this.#strings) : null;
    if (badges !== null) {
      view.el.append(badges);
      this.#badges.push(badges);
    }
  }

  #drawFlow(flow: FlowExecutionContract, moving: boolean, milliseconds: number): void {
    if (!flow.traversed && flow.isRecent !== true && flow.isDecision !== true) return;

    const cell = findCell(this.#paper.model, flow.flowId);
    if (cell === undefined) return;

    const view = findView(this.#paper, cell);
    if (view === undefined) return;

    const selector = outlineSelectorOf(cell);
    if (flow.traversed) classHighlighter.add(view, selector, ExecutionOverlay.#FlowId, { className: 'bpmn-exec-flow--traversed' });
    if (flow.isDecision === true) classHighlighter.add(view, selector, ExecutionOverlay.#DecisionId, { className: 'bpmn-exec-flow--decision' });
    if (flow.isRecent !== true) return;

    classHighlighter.add(view, selector, ExecutionOverlay.#RecentId, { className: 'bpmn-exec-flow--recent' });
    if (!moving || !cell.isLink()) return;

    const path = (view as dia.LinkView).getSerializedConnection();
    if (path === '') return;

    const token = buildMovingToken(path, milliseconds);
    view.el.append(token);
    this.#tokens.push(token);
    startMovingToken(token);
  }

  #erase(): void {
    classHighlighter.removeAll(this.#paper, ExecutionOverlay.#StatusId);
    classHighlighter.removeAll(this.#paper, ExecutionOverlay.#FlowId);
    classHighlighter.removeAll(this.#paper, ExecutionOverlay.#RecentId);
    classHighlighter.removeAll(this.#paper, ExecutionOverlay.#DecisionId);

    for (const badge of this.#badges) badge.remove();
    this.#badges = [];

    for (const token of this.#tokens) token.remove();
    this.#tokens = [];
  }
}

/**
 * The class a status draws with.
 *
 * Exhaustive on purpose: a status added to the contract without a class here is a compile error
 * rather than an element that silently draws like every other one.
 */
export function statusClassOf(status: DrawnStatus): string {
  switch (status) {
    case 'Active':
      return 'bpmn-exec--active';
    case 'Completed':
      return 'bpmn-exec--completed';
    case 'Failed':
      return 'bpmn-exec--failed';
    case 'Canceled':
      return 'bpmn-exec--canceled';
    case 'Waiting':
      return 'bpmn-exec--waiting';
    case 'Ready':
      return 'bpmn-exec--ready';
  }
}
