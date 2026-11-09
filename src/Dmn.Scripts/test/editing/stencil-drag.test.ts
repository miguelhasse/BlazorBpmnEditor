// @vitest-environment jsdom
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest';

import { registerStencilDrag, STENCIL_MIME } from '../../src/editing/stencil-drag.js';
import { defaultShapeSize } from '../../src/shapes/constants.js';

class FakeTransfer {
  readonly #data = new Map<string, string>();
  effectAllowed = 'all';
  dropEffect = 'none';
  readonly setDragImage = vi.fn();
  get types(): string[] { return [...this.#data.keys()]; }
  setData(type: string, value: string): void { this.#data.set(type, value); }
  getData(type: string): string { return this.#data.get(type) ?? ''; }
}

beforeAll(() => {
  // jsdom has no DragEvent; the module only needs `instanceof` and a `dataTransfer`.
  class FakeDragEvent extends MouseEvent {
    readonly dataTransfer: FakeTransfer | null;
    constructor(type: string, init: MouseEventInit & { dataTransfer?: FakeTransfer } = {}) {
      super(type, init);
      this.dataTransfer = init.dataTransfer ?? null;
    }
  }
  vi.stubGlobal('DragEvent', FakeDragEvent);
});

afterEach(() => { document.body.innerHTML = ''; });

function setup(highlight: boolean) {
  document.body.innerHTML = `
    <div data-dmn-editor>
      <button data-dmn-stencil="1" draggable="true"><svg class="dmn-stencil__icon"></svg><span>Decision</span></button>
      <div class="dmn-canvas"></div>
    </div>`;
  const host = document.querySelector<HTMLElement>('.dmn-canvas')!;
  const entry = document.querySelector<HTMLElement>('[data-dmn-stencil]')!;
  const icon = entry.querySelector('.dmn-stencil__icon')!;
  icon.getBoundingClientRect = () => ({ width: 24, height: 24, x: 0, y: 0, top: 0, left: 0, right: 24, bottom: 24, toJSON: () => ({}) });
  const create = vi.fn();
  registerStencilDrag(host, new AbortController().signal, () => false, () => null, create, () => highlight);
  return { host, entry, icon, create };
}

function drag(target: Element, type: string, transfer: FakeTransfer): void {
  target.dispatchEvent(new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer: transfer } as unknown as DragEventInit));
}

describe('registerStencilDrag', () => {
  it('drags the stencil icon alone, centered at the pointer', () => {
    const { entry, icon } = setup(true);
    const transfer = new FakeTransfer();
    drag(entry, 'dragstart', transfer);
    expect(transfer.setDragImage).toHaveBeenCalledWith(icon, 12, 12);
    expect(transfer.getData(STENCIL_MIME)).toBe('1');
  });

  it('highlights the drop region by default and clears it on drop', () => {
    const { entry, host, create } = setup(true);
    const transfer = new FakeTransfer();
    drag(entry, 'dragstart', transfer);
    drag(host, 'dragover', transfer);
    expect(host.classList.contains('dmn-canvas--drop-target')).toBe(true);
    drag(host, 'drop', transfer);
    expect(host.classList.contains('dmn-canvas--drop-target')).toBe(false);
    expect(create).toHaveBeenCalledOnce();
  });

  it('does not highlight when the option is off', () => {
    const { entry, host } = setup(false);
    const transfer = new FakeTransfer();
    drag(entry, 'dragstart', transfer);
    drag(host, 'dragover', transfer);
    expect(host.classList.contains('dmn-canvas--drop-target')).toBe(false);
  });
});

describe('defaultShapeSize', () => {
  it('gives every kind one fixed creation size', () => {
    expect(defaultShapeSize(1)).toEqual({ width: 160, height: 60 });
    expect(defaultShapeSize(2)).toEqual({ width: 160, height: 50 });
    expect(defaultShapeSize(99)).toEqual(defaultShapeSize(1));
  });
});
