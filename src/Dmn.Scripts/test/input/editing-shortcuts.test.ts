// @vitest-environment jsdom
import { describe, expect, it } from 'vitest';

import { resolveCanvasShortcut } from '../../src/input/editing-shortcuts.js';
import type { KeyboardOptions } from '../../src/interop/contracts.js';

function resolve(key: string, init: KeyboardEventInit = {}, options?: KeyboardOptions, markup = '<svg><g id="item"></g></svg>', readOnly = false) {
  const host = document.createElement('div');
  host.innerHTML = markup;
  document.body.append(host);
  let result: ReturnType<typeof resolveCanvasShortcut> = null;
  host.addEventListener('keydown', (event) => { result = resolveCanvasShortcut(event, host, options, readOnly); });
  host.querySelector('#item')?.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, composed: true, ...init }));
  host.remove();
  return result as ReturnType<typeof resolveCanvasShortcut>;
}

describe('canvas shortcuts', () => {
  it('preserves Ctrl/Cmd defaults, exact modifiers and IME exclusions', () => {
    expect(resolve('c', { ctrlKey: true })?.command).toBe('copy');
    expect(resolve('c', { metaKey: true })?.command).toBe('copy');
    expect(resolve('z', { metaKey: true, shiftKey: true })?.command).toBe('redo');
    expect(resolve('c', { ctrlKey: true, shiftKey: true })).toBeNull();
    expect(resolve('c', { ctrlKey: true, altKey: true })).toBeNull();
    expect(resolve('c', { ctrlKey: true, isComposing: true })).toBeNull();
    expect(resolve('c', { ctrlKey: true, metaKey: true })).toBeNull();
  });

  it('uses only supplied bindings and latest step sizes', () => {
    const options: KeyboardOptions = { enabled: true, moveStep: 7, panStep: 23, bindings: [
      { command: 'moveRight', key: 'm' }, { command: 'panLeft', key: 'p' }, { command: 'copy', key: 'k' },
    ] };
    expect(resolve('c', { ctrlKey: true }, options)).toBeNull();
    expect(resolve('k', {}, options)?.event.key).toBe('c');
    expect(resolve('m', {}, options)?.delta).toEqual({ x: 7, y: 0 });
    expect(resolve('p', {}, options)?.delta).toEqual({ x: -23, y: 0 });
    expect(resolve('k', {}, { ...options, enabled: false })).toBeNull();
    expect(resolve('k', {}, { ...options, bindings: [] })).toBeNull();
  });

  it('leaves nested text entry, custom editors, buttons and handle-local controls alone', () => {
    for (const markup of [
      '<input id="item">', '<div contenteditable="true"><span id="item"></span></div>',
      '<div role="textbox"><span id="item"></span></div>',
      '<div data-dmn-text-entry><span id="item"></span></div>',
      '<button id="item"></button>', '<svg><g data-dmn-handle="resize" id="item"></g></svg>',
    ]) expect(resolve('Delete', {}, undefined, markup)).toBeNull();
  });

  it('never remaps host-reserved browser keys and blocks read-only mutations', () => {
    const options: KeyboardOptions = { enabled: true, moveStep: 10, panStep: 40, bindings: [
      { command: 'delete', key: 'l', primary: true }, { command: 'copy', key: 'k' },
    ] };
    expect(resolve('l', { ctrlKey: true }, options)).toBeNull();
    expect(resolve('Delete', {}, undefined, undefined, true)?.blocked).toBe(true);
    expect(resolve('c', { ctrlKey: true }, undefined, undefined, true)?.blocked).toBe(false);
    expect(resolve('ArrowDown', {}, undefined, undefined, true)?.blocked).toBe(false);
  });
});
