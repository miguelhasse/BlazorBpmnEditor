import { keyboardDetails, type DmnHistoryEventArgs } from './blazor-events.js';
import { isTextEntryPath } from './shortcuts.js';

const historyScopes = new WeakMap<Element, EventListener>();

function isHistoryShortcut(keyboard: KeyboardEvent): boolean {
  if (keyboard.altKey || keyboard.ctrlKey === keyboard.metaKey) {
    return false;
  }

  const key = keyboard.key.toLowerCase();
  return key === 'z' || (key === 'y' && keyboard.ctrlKey && !keyboard.shiftKey);
}

/** Binds only this scope; matching native shortcuts never reach surrounding editors. */
export function setDmnHistoryShortcutScope(scope: Element, enabled: boolean): void {
  const previous = historyScopes.get(scope);
  if (!enabled) {
    if (previous !== undefined) {
      scope.removeEventListener('keydown', previous);
      historyScopes.delete(scope);
      scope.removeAttribute('data-dmn-history-active');
    }
    return;
  }

  if (previous !== undefined) {
    return;
  }

  const listener: EventListener = (event) => {
    if (!(event instanceof KeyboardEvent) || !isHistoryShortcut(event)) {
      return;
    }

    if (isTextEntryPath(event, scope)) {
      event.stopPropagation();
      return;
    }

    if (event.isComposing) {
      return;
    }

    event.preventDefault();
    event.stopPropagation();
    scope.dispatchEvent(new CustomEvent<DmnHistoryEventArgs>('dmnhistory', {
      bubbles: true,
      composed: true,
      detail: { ...keyboardDetails(event), scopeId: scope.getAttribute('data-dmn-history-scope') ?? '' },
    }));
  };
  scope.addEventListener('keydown', listener);
  historyScopes.set(scope, listener);
  scope.setAttribute('data-dmn-history-active', '');
}
