import type { KeyboardOptions, Point } from '../interop/contracts.js';
import { findBinding, isTextEntryPath, type ShortcutBinding } from './shortcuts.js';

const canonical: Readonly<Record<string, readonly [string, boolean?, boolean?]>> = {
  cancel: ['Escape'], contextMenu: ['F10', false, true], copy: ['c', true], cut: ['x', true],
  paste: ['v', true], duplicate: ['d', true], undo: ['z', true], redo: ['z', true, true],
  selectAll: ['a', true], drillDown: ['Enter', true], rename: ['F2'], delete: ['Delete'],
  inspect: ['Enter'], select: [' '], extendSelection: [' ', false, true], connect: ['c'],
  moveLeft: ['ArrowLeft', false, true], moveRight: ['ArrowRight', false, true],
  moveUp: ['ArrowUp', false, true], moveDown: ['ArrowDown', false, true],
  previous: ['ArrowLeft'], next: ['ArrowRight'], upstream: ['ArrowUp'], downstream: ['ArrowDown'],
  first: ['Home'], last: ['End'],
};

const defaults: readonly ShortcutBinding<string>[] = [
  ...Object.entries(canonical).map(([action, [key, primary = false, shift = false]]) => ({ action, key, primary, shift })),
  { action: 'contextMenu', key: 'ContextMenu' }, { action: 'redo', key: 'y', primary: true },
  { action: 'delete', key: 'Backspace' },
];

const mutations = new Set(['cut', 'paste', 'duplicate', 'undo', 'redo', 'rename', 'delete', 'connect',
  'moveLeft', 'moveRight', 'moveUp', 'moveDown', 'appendDecision', 'appendInputData', 'appendKnowledgeSource']);

export interface CanvasShortcut {
  readonly command: string;
  /** Existing command handlers can consume this event, retaining their original target separately. */
  readonly event: KeyboardEvent;
  readonly delta?: Point;
  /** Consume disabled mutations without letting a browser edit/history action escape the canvas. */
  readonly blocked: boolean;
}

/** Resolves the latest options on every event: remapping never installs stale document listeners. */
export function resolveCanvasShortcut(event: KeyboardEvent, host: HTMLElement,
  options?: KeyboardOptions, readOnly = false): CanvasShortcut | null {
  if (event.defaultPrevented || options?.enabled === false || event.isComposing || event.altKey
    || isTextEntryPath(event, host) || reserved(event)) return null;
  const target = event.target instanceof Element ? event.target : null;
  if (target?.closest('button,[data-dmn-handle],.dmn-canvas-context-menu') != null) return null;
  const bindings = options === undefined ? defaults : options.bindings.map((binding) => ({ ...binding, action: binding.command }));
  const binding = findBinding(event, bindings);
  if (binding === undefined) return null;
  const command = binding.action;
  const mapped = canonical[command];
  if (mapped === undefined && !/^(?:pan(?:Left|Right|Up|Down)|zoomIn|zoomOut|fit|reset|appendDecision|appendInputData|appendKnowledgeSource)$/.test(command)) return null;
  const [key, primary = false, shift = false] = mapped ?? ['Unidentified'];
  const transformed = new KeyboardEvent(event.type, { key, ctrlKey: primary, shiftKey: shift, repeat: event.repeat });
  const step = command.startsWith('pan') ? options?.panStep ?? 40 : options?.moveStep ?? 10;
  const delta = /^(?:move|pan)/.test(command) ? {
    x: command.endsWith('Left') ? -step : command.endsWith('Right') ? step : 0,
    y: command.endsWith('Up') ? -step : command.endsWith('Down') ? step : 0,
  } : undefined;
  return { command, event: transformed, ...(delta === undefined ? {} : { delta }), blocked: readOnly && mutations.has(command) };
}

/** Browser/host-owned keys are never captured, even if an untrusted JSON contract binds them. */
function reserved(event: KeyboardEvent): boolean {
  if (event.ctrlKey && event.metaKey) return true;
  if (!event.ctrlKey && !event.metaKey) return false;
  return ['l', 't', 'n', 'w', 'r', 'q', 'p', 's', 'f', 'h', 'j',
    'arrowleft', 'arrowright', 'home', 'end'].includes(event.key.toLowerCase());
}
