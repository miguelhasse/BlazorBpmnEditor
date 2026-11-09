/** One command on the canvas context menu. */
export interface ContextCommand {
  readonly command: string;
  readonly label: string;
  readonly disabled: boolean;
}

/**
 * The canvas context menu, the DMN counterpart of the BPMN context pad's overflow menu.
 *
 * A WAI-ARIA menu of buttons: arrows, Home and End move between enabled items; Escape and Tab
 * close it and return focus to the item it was opened for.
 */
export class ContextMenu {
  readonly #host: HTMLElement;
  #menu: HTMLDivElement | null = null;

  public constructor(host: HTMLElement) {
    this.#host = host;
  }

  public get isOpen(): boolean {
    return this.#menu !== null;
  }

  public open(
    clientX: number,
    clientY: number,
    label: string,
    commands: readonly ContextCommand[],
    invoke: (command: string) => void,
    returnFocus: Element | null,
    emptyLabel = 'Nothing to do here',
  ): void {
    this.close();
    const menu = document.createElement('div');
    menu.className = 'dmn-canvas-context-menu';
    menu.setAttribute('role', 'menu');
    menu.setAttribute('aria-label', label);
    menu.tabIndex = -1;
    const bounds = this.#host.getBoundingClientRect();
    menu.style.left = `${String(Math.max(0, clientX - bounds.left))}px`;
    menu.style.top = `${String(Math.max(0, clientY - bounds.top))}px`;
    for (const entry of commands) {
      const button = document.createElement('button');
      button.type = 'button';
      button.setAttribute('role', 'menuitem');
      button.dataset.dmnCommand = entry.command;
      button.textContent = entry.label;
      button.disabled = entry.disabled;
      button.addEventListener('click', () => {
        this.close();
        invoke(entry.command);
      });
      menu.append(button);
    }
    if (commands.length === 0) {
      // As BPMN: an empty menu is indistinguishable from a broken one, so it says so.
      const empty = document.createElement('p');
      empty.className = 'dmn-canvas-context-menu__empty';
      empty.setAttribute('role', 'menuitem');
      empty.setAttribute('aria-disabled', 'true');
      empty.textContent = emptyLabel;
      menu.append(empty);
    }

    menu.addEventListener('keydown', (event) => {
      const buttons = [...menu.querySelectorAll<HTMLButtonElement>('button:not(:disabled)')];
      const index = buttons.findIndex((button) => button === document.activeElement);
      if (event.key === 'Escape' || event.key === 'Tab') {
        event.preventDefault();
        event.stopPropagation();
        this.close();
        if (returnFocus instanceof HTMLElement || returnFocus instanceof SVGElement) returnFocus.focus({ preventScroll: true });
      } else if (['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) {
        event.preventDefault();
        event.stopPropagation();
        const next = event.key === 'Home' ? 0
          : event.key === 'End' ? buttons.length - 1
            : (index + (event.key === 'ArrowUp' ? -1 : 1) + buttons.length) % buttons.length;
        buttons[next]?.focus();
      }
    });
    menu.addEventListener('pointerdown', (event) => { event.stopPropagation(); });
    this.#menu = menu;
    this.#host.append(menu);
    (menu.querySelector<HTMLButtonElement>('button:not(:disabled)') ?? menu).focus();
  }

  public close(): void {
    this.#menu?.remove();
    this.#menu = null;
  }
}
