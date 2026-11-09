import type { dia } from '@joint/core';

import type { ViewportCommand } from '../interop/contracts.js';
import { GestureTracker } from './gestures.js';

/** Viewport limits; the defaults match the BPMN canvas so both editors feel the same. */
export interface ViewportSettings {
  readonly minZoom: number;
  readonly maxZoom: number;
  readonly zoomStep: number;
  readonly fitPadding: number;
  readonly wheelPanSpeed: number;
}

export const DEFAULT_VIEWPORT: ViewportSettings = {
  minZoom: 0.2,
  maxZoom: 4,
  zoomStep: 1.2,
  fitPadding: 20,
  wheelPanSpeed: 1,
};

export interface ViewportState {
  readonly zoom: number;
  readonly translateX: number;
  readonly translateY: number;
}

/**
 * Zoom, pan and fit on `dia.Paper`'s own transform API.
 *
 * Wheel, drag and touch input never round-trips through interop; changes are coalesced per
 * animation frame and the resulting zoom is reported afterwards.
 */
export class ViewportController {
  readonly #paper: dia.Paper;
  readonly #settings: ViewportSettings;
  readonly #isReadOnly: () => boolean;
  readonly #onChanged: (state: ViewportState) => void;
  readonly #abort = new AbortController();
  readonly #gestures = new GestureTracker();
  #panning = false;
  #pendingDx = 0;
  #pendingDy = 0;
  #pendingFactor = 1;
  #pendingFocus: { x: number; y: number } | null = null;
  #frame = 0;
  #destroyed = false;
  #rect: DOMRect | null = null;

  public constructor(
    paper: dia.Paper,
    isReadOnly: () => boolean,
    onChanged: (state: ViewportState) => void,
    settings: ViewportSettings = DEFAULT_VIEWPORT,
  ) {
    this.#paper = paper;
    this.#isReadOnly = isReadOnly;
    this.#onChanged = onChanged;
    this.#settings = settings;
    const signal = this.#abort.signal;
    paper.el.addEventListener('wheel', this.#handleWheel, { passive: false, signal });
    paper.el.addEventListener('pointerdown', this.#handlePointerDown, { signal });
    // Move and release are observed on the window: an ancestor (the editing host) may take pointer
    // capture after the pan starts, and a release outside the canvas must still end the pan.
    const view = paper.el.ownerDocument.defaultView ?? window;
    view.addEventListener('pointermove', this.#handlePointerMove, { capture: true, signal });
    view.addEventListener('pointerup', this.#handlePointerUp, { capture: true, signal });
    view.addEventListener('pointercancel', this.#handlePointerUp, { capture: true, signal });
    view.addEventListener('blur', this.#endPan, { signal });
    paper.el.addEventListener('lostpointercapture', this.#handleLostCapture, { signal });
    paper.el.style.touchAction = 'none';
  }

  public get isPanning(): boolean {
    return this.#panning;
  }

  public get state(): ViewportState {
    this.#flushNow();
    const { sx } = this.#paper.scale();
    const { tx, ty } = this.#paper.translate();
    return { zoom: sx, translateX: tx, translateY: ty };
  }

  public execute(command: ViewportCommand): void {
    this.#flushNow();
    switch (command) {
      case 'zoomIn':
        this.#zoomBy(this.#settings.zoomStep, this.#center());
        break;
      case 'zoomOut':
        this.#zoomBy(1 / this.#settings.zoomStep, this.#center());
        break;
      case 'reset':
        this.#paper.scale(1, 1);
        this.#paper.translate(0, 0);
        this.#report();
        break;
      case 'fitToContent':
        this.fit(this.#settings.maxZoom);
        break;
    }
  }

  /** Keyboard panning uses the same coalesced screen-space translation as pointer input. */
  public panBy(dx: number, dy: number): void {
    if (Number.isFinite(dx) && Number.isFinite(dy)) this.#queuePan(dx, dy);
  }

  /** Fits the drawn content; `maxScale` lets the initial view avoid magnifying a small diagram. */
  public fit(maxScale: number): void {
    this.#flushNow();
    if (this.#paper.model.getCells().length === 0) {
      this.#paper.scale(1, 1);
      this.#paper.translate(0, 0);
    } else {
      this.#paper.transformToFitContent({
        padding: this.#settings.fitPadding,
        minScale: this.#settings.minZoom,
        maxScale,
        useModelGeometry: true,
        horizontalAlign: 'middle',
        verticalAlign: 'middle',
      });
    }
    this.#report();
  }

  /** Shows a model-space rectangle, as a DMNDI viewport asks, centred and never magnified. */
  public show(area: { x: number; y: number; width: number; height: number }): void {
    this.#flushNow();
    const { width, height } = this.#paper.getComputedSize();
    if (width <= 0 || height <= 0) {
      this.#paper.scale(1, 1);
      this.#paper.translate(-area.x, -area.y);
      this.#report();
      return;
    }
    const scale = Math.min(1, width / Math.max(1, area.width), height / Math.max(1, area.height));
    const zoom = Math.min(this.#settings.maxZoom, Math.max(this.#settings.minZoom, scale));
    this.#paper.scale(zoom, zoom);
    this.#paper.translate(
      (width - area.width * zoom) / 2 - area.x * zoom,
      (height - area.height * zoom) / 2 - area.y * zoom,
    );
    this.#report();
  }

  /** Pans just far enough to bring a model-space box inside the visible area. */
  public reveal(box: { x: number; y: number; width: number; height: number }): void {
    const area = this.#paper.getArea();
    const margin = 40 / this.#paper.scale().sx;
    const wanted = { x: box.x - margin, y: box.y - margin, width: box.width + margin * 2, height: box.height + margin * 2 };
    const dx = wanted.x < area.x ? area.x - wanted.x
      : wanted.x + wanted.width > area.x + area.width ? area.x + area.width - (wanted.x + wanted.width) : 0;
    const dy = wanted.y < area.y ? area.y - wanted.y
      : wanted.y + wanted.height > area.y + area.height ? area.y + area.height - (wanted.y + wanted.height) : 0;
    if (dx === 0 && dy === 0) return;
    const { sx, sy } = this.#paper.scale();
    const { tx, ty } = this.#paper.translate();
    this.#paper.translate(tx + dx * sx, ty + dy * sy);
    this.#report();
  }

  public destroy(): void {
    this.#flushNow();
    this.#destroyed = true;
    this.#cancelFrame();
    this.#abort.abort();
    this.#gestures.clear();
    this.#paper.el.classList.remove('dmn-canvas--panning');
  }

  #center(): { x: number; y: number } {
    const { width, height } = this.#paper.getComputedSize();
    return { x: width / 2, y: height / 2 };
  }

  #queuePan(dx: number, dy: number): void {
    if (dx === 0 && dy === 0) return;
    this.#pendingDx += dx;
    this.#pendingDy += dy;
    this.#schedule();
  }

  #queueZoom(factor: number, focus: { x: number; y: number } | null): void {
    this.#pendingFactor *= factor;
    if (focus !== null) this.#pendingFocus = focus;
    this.#schedule();
  }

  #schedule(): void {
    if (this.#frame === 0 && !this.#destroyed) this.#frame = requestAnimationFrame(this.#flushFrame);
  }

  #cancelFrame(): void {
    if (this.#frame === 0) return;
    cancelAnimationFrame(this.#frame);
    this.#frame = 0;
  }

  #flushNow(): void {
    if (this.#frame === 0) return;
    this.#cancelFrame();
    this.#applyPending();
  }

  readonly #flushFrame = (): void => {
    this.#frame = 0;
    this.#applyPending();
  };

  #applyPending(): void {
    const dx = this.#pendingDx;
    const dy = this.#pendingDy;
    const factor = this.#pendingFactor;
    const focus = this.#pendingFocus;
    this.#pendingDx = 0;
    this.#pendingDy = 0;
    this.#pendingFactor = 1;
    this.#pendingFocus = null;
    this.#rect = null;
    if (this.#destroyed) return;

    let changed = false;
    if (dx !== 0 || dy !== 0) {
      const { tx, ty } = this.#paper.translate();
      this.#paper.translate(tx + dx, ty + dy);
      changed = true;
    }

    if (factor !== 1 && this.#applyZoom(this.#paper.scale().sx * factor, focus)) changed = true;
    if (changed) this.#report();
  }

  /** An unmodified wheel pans; Ctrl or Cmd zooms about the pointer. */
  readonly #handleWheel = (event: WheelEvent): void => {
    event.preventDefault();
    if (event.ctrlKey || event.metaKey) {
      const direction = event.deltaY < 0 ? this.#settings.zoomStep : 1 / this.#settings.zoomStep;
      this.#queueZoom(direction, this.#elementPoint(event.clientX, event.clientY));
      return;
    }

    const factor = event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? 400 : 1;
    const x = event.deltaX * factor;
    const y = event.deltaY * factor;
    const speed = this.#settings.wheelPanSpeed;
    this.#queuePan((event.shiftKey ? -y : -x) * speed, (event.shiftKey ? 0 : -y) * speed);
  };

  readonly #handlePointerDown = (event: PointerEvent): void => {
    const touch = event.pointerType !== 'mouse';
    if (!touch && event.button !== 0) return;
    if (event.target instanceof Element && event.target.closest(NO_PAN_FROM) !== null) return;
    // Shift on blank paper belongs to rubber-band selection whenever the canvas is editable.
    if (event.shiftKey && !this.#isReadOnly()) return;

    if (!touch) {
      event.preventDefault();
      this.#paper.el.closest<HTMLElement>('[tabindex]')?.focus({ preventScroll: true });
    }

    this.#rect = null;
    this.#gestures.start({ id: event.pointerId, ...this.#elementPoint(event.clientX, event.clientY) });
    this.#panning = true;
    try {
      this.#paper.el.setPointerCapture(event.pointerId);
    } catch {
      // A cancelled or synthetic pointer cannot be captured; the pan still works inside the element.
    }
    this.#paper.el.classList.add('dmn-canvas--panning');
  };

  readonly #handlePointerMove = (event: PointerEvent): void => {
    if (!this.#panning || !this.#gestures.has(event.pointerId)) return;
    if (event.pointerType === 'mouse' && event.buttons === 0) {
      // The release happened where no event reached us (another window, a native dialog).
      this.#endPan();
      return;
    }
    const intent = this.#gestures.move({ id: event.pointerId, ...this.#elementPoint(event.clientX, event.clientY) });
    if (intent.kind === 'pan') {
      this.#queuePan(intent.dx, intent.dy);
    } else if (intent.kind === 'pinch') {
      this.#queuePan(intent.dx, intent.dy);
      this.#queueZoom(intent.scale, { x: intent.centerX, y: intent.centerY });
    }
  };

  readonly #handlePointerUp = (event: PointerEvent): void => {
    if (!this.#gestures.has(event.pointerId)) return;
    this.#gestures.end(event.pointerId);
    try {
      if (this.#paper.el.hasPointerCapture(event.pointerId)) this.#paper.el.releasePointerCapture(event.pointerId);
    } catch {
      // Releasing a pointer that is already gone is not worth ending the gesture over.
    }

    if (this.#gestures.count > 0) return;
    this.#endPan();
  };

  /** Capture moving to an ancestor is expected; capture vanishing with no buttons held ends the pan. */
  readonly #handleLostCapture = (event: PointerEvent): void => {
    if (!this.#gestures.has(event.pointerId) || event.pointerType !== 'mouse' || event.buttons !== 0) return;
    this.#endPan();
  };

  readonly #endPan = (): void => {
    this.#gestures.clear();
    this.#panning = false;
    this.#paper.el.classList.remove('dmn-canvas--panning');
  };

  #elementPoint(clientX: number, clientY: number): { x: number; y: number } {
    const rect = (this.#rect ??= this.#paper.el.getBoundingClientRect());
    return { x: clientX - rect.left, y: clientY - rect.top };
  }

  #zoomBy(factor: number, focus: { x: number; y: number } | null): void {
    if (this.#applyZoom(this.#paper.scale().sx * factor, focus)) this.#report();
  }

  #applyZoom(requested: number, focus: { x: number; y: number } | null): boolean {
    const next = Math.min(this.#settings.maxZoom, Math.max(this.#settings.minZoom, requested));
    const current = this.#paper.scale().sx;
    if (next === current) return false;

    if (focus !== null) {
      const { tx, ty } = this.#paper.translate();
      const ratio = next / current;
      this.#paper.translate(focus.x - (focus.x - tx) * ratio, focus.y - (focus.y - ty) * ratio);
    }

    this.#paper.scale(next, next);
    return true;
  }

  #report(): void {
    const { sx } = this.#paper.scale();
    const { tx, ty } = this.#paper.translate();
    this.#onChanged({ zoom: sx, translateX: tx, translateY: ty });
  }
}

/** A pan never starts on a cell, a tool, a selection outline or a canvas handle. */
const NO_PAN_FROM = '.joint-cell, .joint-tools, .joint-highlight-mask, .dmn-canvas-tools, [data-dmn-handle]';
