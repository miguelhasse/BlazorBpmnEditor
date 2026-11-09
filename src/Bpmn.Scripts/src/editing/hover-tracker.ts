/** How long the pointer may be off an element before its hover tools go. */
export const HOVER_GRACE_MILLISECONDS = 300;

/** What the pointer is over, as far as hovering is concerned. */
export type HoverTarget =
  /** An element that should show its hover tools. */
  | { readonly kind: 'element'; readonly id: string }
  /** The hover tools themselves: whatever is hovered stays hovered. */
  | { readonly kind: 'tools' }
  /** Anything else. */
  | { readonly kind: 'none' };

/** What a {@link HoverTracker} asks of its owner. */
export interface HoverTrackerCallbacks {
  /** Classifies the node under the pointer. */
  readonly resolve: (target: EventTarget | null) => HoverTarget;

  /** Whether hovering is off for now — an element drag, an open label editor. Clears the hover. */
  readonly suspended: () => boolean;

  /** The hovered element changed; null when nothing is. */
  readonly changed: (id: string | null) => void;
}

/**
 * Tracks which element the pointer rests on, so it can offer a connect handle without being
 * selected first.
 *
 * Entering an element hovers it at once; leaving starts a short grace period, long enough to
 * travel from the element's outline to the handle sitting just off it. Reaching the tools cancels
 * the grace, so the handle stays while it is being aimed at.
 *
 * A pointer with a button down is mid-gesture — a connector drawn from the handle, a pan, a
 * drag — and is ignored, so the tools the gesture started from are never pulled out from under it.
 */
export class HoverTracker {
  readonly #host: HTMLElement;
  readonly #callbacks: HoverTrackerCallbacks;
  #hovered: string | null = null;
  #timer: ReturnType<typeof setTimeout> | null = null;

  public constructor(host: HTMLElement, callbacks: HoverTrackerCallbacks) {
    this.#host = host;
    this.#callbacks = callbacks;
    host.addEventListener('pointermove', this.#handleMove);
    host.addEventListener('pointerleave', this.#handleLeave);
  }

  /** The hovered element, or null. */
  public get hovered(): string | null {
    return this.#hovered;
  }

  /** Drops the hover at once — the element went, or the document was replaced. */
  public clear(): void {
    this.#cancelGrace();
    this.#set(null);
  }

  public dispose(): void {
    this.#host.removeEventListener('pointermove', this.#handleMove);
    this.#host.removeEventListener('pointerleave', this.#handleLeave);
    this.clear();
  }

  readonly #handleMove = (event: PointerEvent): void => {
    if (event.buttons !== 0) return;

    if (this.#callbacks.suspended()) {
      this.clear();
      return;
    }

    const target = this.#callbacks.resolve(event.target);
    switch (target.kind) {
      case 'element':
        this.#cancelGrace();
        this.#set(target.id);
        break;
      case 'tools':
        this.#cancelGrace();
        break;
      case 'none':
        this.#startGrace();
        break;
    }
  };

  readonly #handleLeave = (event: PointerEvent): void => {
    if (event.buttons !== 0) return;
    this.#startGrace();
  };

  #startGrace(): void {
    if (this.#hovered === null || this.#timer !== null) return;

    this.#timer = setTimeout(() => {
      this.#timer = null;
      this.#set(null);
    }, HOVER_GRACE_MILLISECONDS);
  }

  #cancelGrace(): void {
    if (this.#timer === null) return;
    clearTimeout(this.#timer);
    this.#timer = null;
  }

  #set(id: string | null): void {
    if (id === this.#hovered) return;
    this.#hovered = id;
    this.#callbacks.changed(id);
  }
}
