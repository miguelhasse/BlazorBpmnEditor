/**
 * Opens a Blazor-rendered confirmation as a native modal dialog.
 *
 * `showModal` gives focus containment and inertness for free; Escape is routed through the
 * dialog's own `[data-dmn-cancel]` button so the managed side sees one cancellation path.
 */
export function showDmnCanvasConfirmation(dialog: HTMLDialogElement | null): void {
  if (dialog === null || dialog.open) {
    return;
  }

  dialog.addEventListener('cancel', (event) => {
    event.preventDefault();
    dialog.querySelector<HTMLElement>('[data-dmn-cancel]')?.click();
  }, { once: true });
  dialog.showModal();
  dialog.querySelector<HTMLElement>('[data-dmn-cancel]')?.focus();
}
