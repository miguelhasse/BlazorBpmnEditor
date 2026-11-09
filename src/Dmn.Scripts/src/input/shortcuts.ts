/**
 * Declarative keyboard bindings, in the shape BPMN's shortcut controller uses.
 *
 * A binding names the key and the modifiers it needs; `primary` means Ctrl on Windows/Linux and
 * Cmd on macOS, accepting either so a test harness and a real keyboard agree.
 */
export interface ShortcutBinding<TAction extends string> {
  readonly key: string;
  readonly action: TAction;
  readonly primary?: boolean;
  readonly shift?: boolean;
  /** When true the binding matches whether or not Shift is held. */
  readonly anyShift?: boolean;
}

const textEntrySelector =
  'input, textarea, select, [role="textbox"], [role="combobox"], [data-dmn-text-entry], '
  + '[contenteditable]:not([contenteditable="false"])';

/** Whether a keystroke targets a text entry and must keep its native editing behaviour. */
export function isTextEntry(target: EventTarget | null): boolean {
  return target instanceof Element
    && (target.closest(textEntrySelector) !== null || (target instanceof HTMLElement && target.isContentEditable));
}

/** Like {@link isTextEntry}, but checks the whole composed path up to a scope boundary. */
export function isTextEntryPath(event: Event, scope: Element): boolean {
  for (const candidate of event.composedPath()) {
    if (candidate === scope) {
      break;
    }

    if (isTextEntry(candidate)) {
      return true;
    }
  }

  return false;
}

/** Whether the event matches a binding exactly; Alt and IME composition never match. */
export function matches<TAction extends string>(event: KeyboardEvent, binding: ShortcutBinding<TAction>): boolean {
  if (event.altKey || event.isComposing) {
    return false;
  }

  const primary = event.ctrlKey || event.metaKey;
  if ((binding.primary ?? false) !== primary) {
    return false;
  }

  if (binding.anyShift !== true && (binding.shift ?? false) !== event.shiftKey) {
    return false;
  }

  return event.key.toLowerCase() === binding.key.toLowerCase();
}

export function findBinding<TAction extends string>(
  event: KeyboardEvent,
  bindings: readonly ShortcutBinding<TAction>[],
): ShortcutBinding<TAction> | undefined {
  return bindings.find((binding) => matches(event, binding));
}
