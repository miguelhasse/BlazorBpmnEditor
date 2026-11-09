import type { dia } from '@joint/core';

import type { CanvasAccessibility } from '../a11y/canvas-accessibility.js';
import type { HandleLayer } from '../editing/handles.js';
import type { RubberBand } from '../editing/rubber-band.js';
import type { CanvasOptions, DiagramView, Guard, Point } from '../interop/contracts.js';
import type { EventBridge } from '../interop/event-bridge.js';
import type { SnapController } from '../snapping/snap-controller.js';
import type { ViewportController } from '../viewport/viewport.js';

/**
 * What a controller may see and do on one canvas instance.
 *
 * Controllers interpret input; the instance owns the document view, rendering and lifetime. The
 * authoritative `view` only changes when Blazor calls update; controllers show provisional geometry
 * through `preview` and hand the outcome of every commit to `settle`.
 */
export interface CanvasContext {
  readonly host: HTMLElement;
  readonly paper: dia.Paper;
  readonly bridge: EventBridge;
  readonly handles: HandleLayer;
  readonly snap: SnapController;
  readonly rubberBand: RubberBand;
  readonly a11y: CanvasAccessibility;
  readonly viewport: ViewportController;
  readonly signal: AbortSignal;
  /** The last authoritative view from Blazor. */
  readonly view: DiagramView;
  /** The view currently drawn: the authoritative view or a preview. */
  readonly displayed: DiagramView;
  readonly readOnly: boolean;
  readonly options: CanvasOptions | undefined;
  /** Increments whenever document, source or access changes invalidate in-flight gestures. */
  readonly generation: number;
  guard: Guard;
  selected: ReadonlySet<string>;
  hovered: string | null;

  /** Draws a provisional view through the same projection and renderer as updates. */
  preview(view: DiagramView): void;
  /** Draws the authoritative view again. */
  restore(): void;
  /** Escape: invalidates in-flight gestures and edits, then draws the authoritative view. */
  cancel(): void;
  /** Re-applies selection, handles and tab stops without re-projecting. */
  decorate(): void;
  /** Called right before an edit is sent, to learn whether Blazor answered with an update. */
  beginEdit(): void;
  /** Ends an edit: keeps an accepted preview until Blazor's update arrives, otherwise restores. */
  settle(accepted: boolean): void;
  status(text: string): void;
  text(key: string, fallback: string): string;
  toLocal(clientX: number, clientY: number): Point;
}

/** Input interpretation for one canvas mode. */
export interface CanvasController {
  /** True while a gesture or edit is in flight; authoritative renders wait until it ends. */
  readonly busy: boolean;
  /** Drops any in-flight gesture after document, source or access changes. */
  cancel(): void;
  /** Synchronises selection state after an authoritative update. */
  synchronize(): void;
  /** Invokes an append shortcut from host-rendered editor chrome. */
  append?(key: string, kind: number): boolean;
  action?(key: string | null, command: string): boolean;
  dispose(): void;
}
