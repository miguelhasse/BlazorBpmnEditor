/** Keyboard details copied into Blazor's custom DMN keyboard events. */
export interface DmnKeyboardEventArgs {
  key: string;
  code: string;
  location: number;
  repeat: boolean;
  ctrlKey: boolean;
  shiftKey: boolean;
  altKey: boolean;
  metaKey: boolean;
  type: string;
}

/** History shortcut details, scoped to the `data-dmn-history-scope` that raised them. */
export interface DmnHistoryEventArgs extends DmnKeyboardEventArgs {
  scopeId: string;
}

/** The part of Blazor's JavaScript API the initializer needs. */
export interface DmnBlazorEventHost {
  registerCustomEventType(
    name: string,
    options: {
      browserEventName: string;
      createEventArgs: (event: Event) => DmnKeyboardEventArgs;
    },
  ): void;
}

const registeredHosts = new WeakSet<DmnBlazorEventHost>();
const navigationKeys = new Set([
  'ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End', ' ', 'Spacebar',
]);

export function keyboardDetails(keyboard: KeyboardEvent): DmnKeyboardEventArgs {
  return {
    key: keyboard.key,
    code: keyboard.code,
    location: keyboard.location,
    repeat: keyboard.repeat,
    ctrlKey: keyboard.ctrlKey,
    shiftKey: keyboard.shiftKey,
    altKey: keyboard.altKey,
    metaKey: keyboard.metaKey,
    type: keyboard.type,
  };
}

function isNavigationTarget(target: EventTarget | null): boolean {
  if (!(target instanceof Element)) return false;
  if (target.matches('[role="button"][data-dmn-type][data-dmn-key]')) {
    return target.closest('.dmn-diagram, .dmn-joint-diagram') !== null;
  }
  return target.matches('[role="option"][data-dmn-stencil]') && target.closest('.dmn-stencil') !== null;
}

/** Prevents scrolling for handled navigation keys on DRD items and stencil options, then copies the key details. */
export function keyboardEventArgs(event: Event): DmnKeyboardEventArgs {
  const keyboard = event as KeyboardEvent;
  if (
    isNavigationTarget(keyboard.target)
    && navigationKeys.has(keyboard.key)
    && !keyboard.ctrlKey
    && !keyboard.metaKey
    && !keyboard.altKey
    && !keyboard.isComposing
  ) {
    keyboard.preventDefault();
  }

  return keyboardDetails(keyboard);
}

/** Registers the DMN custom events once per Blazor instance. */
export function registerKeyboardEvents(blazor: DmnBlazorEventHost): void {
  if (registeredHosts.has(blazor)) {
    return;
  }

  blazor.registerCustomEventType('dmndiagramkeydown', {
    browserEventName: 'keydown',
    createEventArgs: keyboardEventArgs,
  });
  blazor.registerCustomEventType('dmndiagramhistory', {
    browserEventName: 'dmnhistory',
    createEventArgs: (event) => (event as CustomEvent<DmnHistoryEventArgs>).detail,
  });
  registeredHosts.add(blazor);
}
