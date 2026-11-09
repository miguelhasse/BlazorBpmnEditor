// @vitest-environment jsdom
import { beforeAll, describe, expect, it } from 'vitest';

import { afterStarted, afterWebStarted, setDmnHistoryShortcutScope } from '../../src/index.js';
import type { DmnBlazorEventHost, DmnKeyboardEventArgs } from '../../src/input/blazor-events.js';

interface Options {
  browserEventName: string;
  createEventArgs: (event: Event) => DmnKeyboardEventArgs;
}

function registration(): { host: DmnBlazorEventHost; calls: { name: string; options: Options }[] } {
  const calls: { name: string; options: Options }[] = [];
  return { host: { registerCustomEventType: (name, options) => calls.push({ name, options }) }, calls };
}

function byId(id: string): HTMLElement {
  const element = document.getElementById(id);
  if (element === null) throw new Error(id);
  return element;
}

function dispatch(options: Options, id: string, key: string, modifiers: KeyboardEventInit = {}, handlerId = id) {
  let args: DmnKeyboardEventArgs | undefined;
  byId(handlerId).addEventListener('keydown', (event) => { args = options.createEventArgs(event); }, { once: true });
  const event = new KeyboardEvent('keydown', { key, code: 'KeyA', repeat: true, bubbles: true, cancelable: true, ...modifiers });
  const accepted = byId(id).dispatchEvent(event);
  if (args === undefined) throw new Error('handler did not run');
  return { event, args, accepted };
}

beforeAll(() => {
  document.body.innerHTML = `
    <div class="dmn-joint-diagram">
      <svg><g id="svg-item" role="button" data-dmn-type="shape" data-dmn-key="svg"></g></svg>
      <div id="list-item" role="button" data-dmn-type="edge" data-dmn-key="list"></div>
      <div id="parent-item" role="button" data-dmn-type="shape" data-dmn-key="parent"><input id="nested-input"></div>
    </div>
    <div id="outside" role="button" data-dmn-type="shape" data-dmn-key="outside"></div>
    <div class="dmn-stencil" role="listbox"><div id="stencil-option" role="option" data-dmn-stencil="0"></div></div>
    <div id="stray-option" role="option" data-dmn-stencil="0"></div>
    <div id="bpmn-parent">
      <div id="history-scope" data-dmn-history-scope="test-scope">
        <button id="surface">Diagram toolbar</button>
        <input id="text-input">
        <textarea id="text-area"></textarea>
        <select id="select"><option>One</option></select>
        <div contenteditable="true"><span id="editable-child">Editable</span></div>
        <div data-dmn-text-entry><span id="marked-control">Text entry</span></div>
      </div>
    </div>`;
});

describe('Blazor keyboard events', () => {
  it('registers each DMN custom key event exactly once per Blazor host', () => {
    const { host, calls } = registration();
    afterStarted(host);
    afterWebStarted(host);
    expect(calls.map((call) => [call.name, call.options.browserEventName])).toEqual([
      ['dmndiagramkeydown', 'keydown'],
      ['dmndiagramhistory', 'dmnhistory'],
    ]);
  });

  it('keeps history shortcuts inside their DMN scope and dispatches typed details', () => {
    const { host, calls } = registration();
    afterStarted(host);
    const options = calls[1]!.options;
    const scope = byId('history-scope');
    const parent = byId('bpmn-parent');
    const surface = byId('surface');
    const requests: DmnKeyboardEventArgs[] = [];
    let reachedParent = 0;
    const onHistory = (event: Event): void => { requests.push(options.createEventArgs(event)); };
    const onParent = (): void => { reachedParent++; };
    scope.addEventListener('dmnhistory', onHistory);
    parent.addEventListener('keydown', onParent);
    setDmnHistoryShortcutScope(scope, true);
    setDmnHistoryShortcutScope(scope, true);

    const handled: [string, KeyboardEventInit][] = [
      ['z', { ctrlKey: true }], ['Z', { ctrlKey: true, shiftKey: true }], ['z', { metaKey: true }],
      ['Z', { metaKey: true, shiftKey: true }], ['y', { ctrlKey: true }],
    ];
    for (const [key, modifiers] of handled) {
      const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...modifiers });
      surface.dispatchEvent(event);
      expect(event.defaultPrevented, key).toBe(true);
    }
    expect(reachedParent).toBe(0);
    expect(requests).toHaveLength(5);
    expect((requests[0] as unknown as { scopeId: string }).scopeId).toBe('test-scope');
    expect(requests[1]!.shiftKey).toBe(true);
    expect(requests[3]!.metaKey).toBe(true);

    const ignored: [string, KeyboardEventInit][] = [
      ['y', { metaKey: true }], ['Y', { ctrlKey: true, shiftKey: true }], ['z', { ctrlKey: true, altKey: true }],
      ['z', { ctrlKey: true, metaKey: true }], ['z', { ctrlKey: true, isComposing: true }], ['a', { ctrlKey: true }],
    ];
    for (const [key, modifiers] of ignored) {
      const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...modifiers });
      surface.dispatchEvent(event);
      expect(event.defaultPrevented, key).toBe(false);
    }
    expect(reachedParent).toBe(6);

    for (const id of ['text-input', 'text-area', 'select', 'editable-child', 'marked-control']) {
      const event = new KeyboardEvent('keydown', { key: 'z', ctrlKey: true, bubbles: true, cancelable: true });
      byId(id).dispatchEvent(event);
      expect(event.defaultPrevented, id).toBe(false);
    }
    expect(requests).toHaveLength(5);
    expect(reachedParent, 'editable history must not reach a surrounding editor').toBe(6);

    setDmnHistoryShortcutScope(scope, false);
    const disabled = new KeyboardEvent('keydown', { key: 'z', ctrlKey: true, bubbles: true, cancelable: true });
    surface.dispatchEvent(disabled);
    expect(disabled.defaultPrevented).toBe(false);
    scope.removeEventListener('dmnhistory', onHistory);
    parent.removeEventListener('keydown', onParent);
  });

  it('prevents scrolling for unmodified and Shift navigation keys on DRD items', () => {
    const { host, calls } = registration();
    afterWebStarted(host);
    const options = calls[0]!.options;
    for (const id of ['svg-item', 'list-item', 'stencil-option']) {
      for (const key of ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End', ' ', 'Spacebar']) {
        for (const shiftKey of [false, true]) {
          const { event, args, accepted } = dispatch(options, id, key, { shiftKey });
          expect(event.defaultPrevented, `${id}: ${key}`).toBe(true);
          expect(accepted).toBe(false);
          expect(args).toMatchObject({ key, code: 'KeyA', repeat: true, shiftKey });
        }
      }
    }
  });

  it('keeps browser defaults for modified, unrelated, composing and outside keystrokes', () => {
    const { host, calls } = registration();
    afterStarted(host);
    const options = calls[0]!.options;
    for (const modifier of ['ctrlKey', 'metaKey', 'altKey', 'isComposing']) {
      const { event, accepted } = dispatch(options, 'svg-item', 'ArrowDown', { [modifier]: true, shiftKey: true });
      expect(event.defaultPrevented, modifier).toBe(false);
      expect(accepted).toBe(true);
    }
    for (const key of ['Tab', 'Enter', 'Delete', 'F2', 'a']) {
      expect(dispatch(options, 'list-item', key).event.defaultPrevented, key).toBe(false);
    }
    expect(dispatch(options, 'outside', 'ArrowDown').event.defaultPrevented).toBe(false);
    expect(dispatch(options, 'stray-option', 'ArrowDown').event.defaultPrevented).toBe(false);
    for (const key of ['Tab', 'Enter', 'Escape']) {
      expect(dispatch(options, 'stencil-option', key).event.defaultPrevented, key).toBe(false);
    }
    expect(dispatch(options, 'nested-input', ' ', {}, 'parent-item').event.defaultPrevented).toBe(false);
  });
});
