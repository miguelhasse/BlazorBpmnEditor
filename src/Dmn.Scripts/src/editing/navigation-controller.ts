import type { CanvasContext, CanvasController } from '../canvas/context.js';
import type { Bounds, Point } from '../interop/contracts.js';
import type { ElementKind } from '../interop/event-bridge.js';
import { moveView } from './preview.js';
import { resolveCanvasShortcut } from '../input/editing-shortcuts.js';

interface Drag {
  readonly key: string;
  readonly kind: ElementKind;
  readonly pointerId: number;
  readonly start: Point;
  readonly origin: Bounds | null;
  readonly mode: number;
  last: Point;
  moved: boolean;
}

const roving = new Set(['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End']);

/** 0 replaces, 1 toggles (Ctrl/Cmd), 2 extends (Shift): `DmnDiagramSelectionMode`. */
export function selectionMode(event: MouseEvent | KeyboardEvent): number {
  return event.shiftKey ? 2 : event.ctrlKey || event.metaKey ? 1 : 0;
}

/**
 * The navigation canvas mounted without editor options: selection, inspection and keyboard
 * requests go to Blazor as they happen, and an editable canvas offers one guarded gesture — moving a
 * shape to an absolute position.
 */
export class NavigationController implements CanvasController {
  readonly #context: CanvasContext;
  #drag: Drag | null = null;
  #pending = false;

  public constructor(context: CanvasContext) {
    this.#context = context;
    const signal = context.signal;
    context.host.addEventListener('pointerdown', this.#pointerDown, { signal });
    context.host.addEventListener('pointermove', this.#pointerMove, { signal });
    const view = context.host.ownerDocument.defaultView ?? window;
    view.addEventListener('pointerup', this.#pointerUp, { capture: true, signal });
    view.addEventListener('pointercancel', this.#pointerCancel, { capture: true, signal });
    view.addEventListener('blur', this.#pointerCancel, { signal });
    context.host.addEventListener('lostpointercapture', this.#pointerCancel, { signal });
    context.host.addEventListener('dblclick', this.#doubleClick, { signal });
    context.host.addEventListener('keydown', this.#keyDown, { signal });
  }

  public get busy(): boolean {
    return this.#drag?.moved === true || this.#pending;
  }

  public cancel(): void {
    this.#drag = null;
  }

  public synchronize(): void {
    const view = this.#context.view;
    this.#context.selected = new Set([...view.shapes ?? [], ...view.edges ?? []]
      .filter((item) => item.isSelected === true).map((item) => item.key));
  }

  public dispose(): void {
    this.#drag = null;
  }

  readonly #pointerDown = (event: PointerEvent): void => {
    if (event.button !== 0) return;
    const item = event.target instanceof Element ? event.target.closest<SVGElement>('[data-dmn-key]') : null;
    const key = item?.getAttribute('data-dmn-key') ?? null;
    if (item === null || key === null) return;
    const kind: ElementKind = item.getAttribute('data-dmn-element-kind') === '1' ? 1 : 0;
    const origin = kind === 0 ? this.#context.view.shapes?.find((shape) => shape.key === key)?.bounds ?? null : null;
    const start = this.#context.toLocal(event.clientX, event.clientY);
    this.#drag = { key, kind, pointerId: event.pointerId, start, last: start, origin, mode: selectionMode(event), moved: false };
    this.#context.a11y.sync(this.#context.a11y.order, key);
    try {
      this.#context.host.setPointerCapture(event.pointerId);
    } catch {
      // Synthetic pointers cannot be captured; the drag still works while the pointer stays inside.
    }
  };

  readonly #pointerMove = (event: PointerEvent): void => {
    const drag = this.#drag;
    if (drag?.pointerId !== event.pointerId) return;
    if (event.pointerType === 'mouse' && event.buttons === 0) {
      this.#pointerCancel();
      return;
    }
    drag.last = this.#context.toLocal(event.clientX, event.clientY);
    const dx = drag.last.x - drag.start.x;
    const dy = drag.last.y - drag.start.y;
    if (!drag.moved && Math.hypot(dx, dy) < 3) return;
    if (this.#context.readOnly || drag.origin === null) return;
    drag.moved = true;
    this.#context.preview(moveView(this.#context.view, new Set([drag.key]), dx, dy));
  };

  readonly #pointerUp = (event: PointerEvent): void => {
    const drag = this.#drag;
    if (drag?.pointerId !== event.pointerId) return;
    this.#drag = null;
    if (this.#context.host.hasPointerCapture(event.pointerId)) this.#context.host.releasePointerCapture(event.pointerId);
    if (!drag.moved || drag.origin === null) {
      void this.#context.bridge.select(drag.key, drag.kind, drag.mode, this.#context.guard);
      if (drag.moved) this.#context.restore();
      return;
    }
    const x = drag.origin.x + drag.last.x - drag.start.x;
    const y = drag.origin.y + drag.last.y - drag.start.y;
    void this.#move(drag.key, x, y);
  };

  readonly #pointerCancel = (event?: Event): void => {
    const drag = this.#drag;
    if (drag === null || (event instanceof PointerEvent && event.pointerId !== drag.pointerId)) return;
    this.#drag = null;
    if (this.#context.host.hasPointerCapture(drag.pointerId)) this.#context.host.releasePointerCapture(drag.pointerId);
    this.#context.restore();
  };

  async #move(key: string, x: number, y: number): Promise<void> {
    this.#pending = true;
    this.#context.beginEdit();
    let accepted = false;
    try {
      accepted = await this.#context.bridge.moveShape(key, x, y, this.#context.guard);
    } finally {
      this.#pending = false;
      this.#context.settle(accepted);
    }
  }

  readonly #doubleClick = (event: MouseEvent): void => {
    const item = event.target instanceof Element ? event.target.closest<SVGElement>('[data-dmn-key]') : null;
    const key = item?.getAttribute('data-dmn-key');
    if (item === null || key === null || key === undefined) return;
    void this.#context.bridge.inspect(key, item.getAttribute('data-dmn-element-kind') === '1' ? 1 : 0, this.#context.guard);
  };

  readonly #keyDown = (event: KeyboardEvent): void => {
    const target = event.target instanceof Element ? event.target : null;
    const shortcut = resolveCanvasShortcut(event, this.#context.host, this.#context.options?.editing?.keyboard, this.#context.readOnly);
    if (shortcut === null) return;
    const key = shortcut.event.key;
    if (shortcut.blocked) {
      event.preventDefault();
      return;
    }
    const a11y = this.#context.a11y;
    const focused = target?.closest('[data-dmn-key]')?.getAttribute('data-dmn-key') ?? a11y.current;
    if (focused === null) return;
    const element = a11y.element(focused);
    const kind: ElementKind = element?.getAttribute('data-dmn-element-kind') === '1' ? 1 : 0;
    const guard = this.#context.guard;
    if (shortcut.command === 'inspect') {
      void this.#context.bridge.inspect(focused, kind, guard);
    } else if (shortcut.command === 'rename') {
      void this.#context.bridge.rename(focused, kind, guard);
    } else if (shortcut.command === 'delete') {
      void this.#context.bridge.delete(focused, kind, guard);
    } else if (shortcut.command === 'select' || shortcut.command === 'extendSelection') {
      void this.#context.bridge.select(focused, kind, selectionMode(shortcut.event), guard);
    } else if (roving.has(key) && !shortcut.event.shiftKey) {
      a11y.move(focused, key as 'ArrowLeft');
    } else {
      return;
    }
    event.preventDefault();
  };
}
