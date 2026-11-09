import type { DotNetReference } from '../interop/contracts.js';

const mounted = new WeakMap<HTMLElement, { controller: AbortController; sequence: number }>();
const dismissed = new WeakMap<HTMLElement, number>();

/** Positions and wires a Blazor-owned menu without taking ownership of its contents. */
export function positionDmnContextMenu(
  host: HTMLElement, menu: HTMLElement, x: number, y: number, reference: DotNetReference, sequence: number,
): void {
  const surface = menu.offsetParent instanceof HTMLElement ? menu.offsetParent : host;
  const bounds = surface.getBoundingClientRect();
  menu.style.left = `${String(Math.max(4, Math.min(x, bounds.width - menu.offsetWidth - 4)))}px`;
  menu.style.top = `${String(Math.max(4, Math.min(y, bounds.height - menu.offsetHeight - 4)))}px`;
  const existing = mounted.get(menu);
  if (existing !== undefined) {
    existing.sequence = sequence;
    return;
  }
  // A dismissed request may still re-render before .NET processes the dismissal; never re-wire or refocus it.
  if (dismissed.get(menu) === sequence) return;
  const controller = new AbortController();
  const { signal } = controller;
  const state = { controller, sequence };
  mounted.set(menu, state);
  const dismiss = (requested: number, restoreFocus = false): void => {
    if (signal.aborted || !menu.isConnected || requested !== state.sequence) return;
    controller.abort();
    dismissed.set(menu, requested);
    void reference.invokeMethodAsync('ContextMenuDismissedAsync', requested, restoreFocus);
  };
  const dismissLater = (): void => {
    const requested = state.sequence;
    window.setTimeout(() => { dismiss(requested); }, 0);
  };
  document.addEventListener('pointerdown', (event) => {
    if (event.target instanceof Node && !menu.contains(event.target)) dismissLater();
  }, { capture: true, signal });
  menu.addEventListener('keydown', (event) => {
    event.stopPropagation();
    if (event.key === 'Escape') {
      event.preventDefault();
      dismiss(state.sequence, true);
      return;
    }
    if (event.composedPath().some(target =>
      target instanceof Element && target.matches('input,textarea,select,[contenteditable="true"]'))) return;
    if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) return;
    const buttons = [...menu.querySelectorAll<HTMLElement>('[role="menuitem"]:not(:disabled):not([aria-disabled="true"])')];
    const index = buttons.findIndex((button) => button === document.activeElement || button.contains(document.activeElement));
    const next = event.key === 'Home' ? 0 : event.key === 'End' ? buttons.length - 1
      : (index + (event.key === 'ArrowUp' ? -1 : 1) + buttons.length) % buttons.length;
    event.preventDefault();
    buttons[next]?.focus();
  }, { signal });
  menu.addEventListener('focusout', (event) => {
    if (event.relatedTarget instanceof Node) {
      if (!menu.contains(event.relatedTarget)) dismissLater();
      return;
    }
    const requested = state.sequence;
    window.setTimeout(() => {
      if (!signal.aborted && !menu.contains(document.activeElement)) dismiss(requested);
    }, 0);
  }, { signal });
  const observer = new MutationObserver(() => {
    if (!menu.isConnected) controller.abort();
  });
  observer.observe(document, { childList: true, subtree: true });
  signal.addEventListener('abort', () => { observer.disconnect(); mounted.delete(menu); }, { once: true });
  menu.focus({ preventScroll: true });
}