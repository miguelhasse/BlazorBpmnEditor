// @vitest-environment jsdom
import { afterEach, describe, expect, it } from 'vitest';

import { StencilDragImage } from '../../src/editing/stencil-drag.js';

afterEach(() => { document.body.innerHTML = ''; });

function setup(highlight: boolean) {
  document.body.innerHTML = `
    <div class="bpmn-editor">
      <div class="bpmn-stencil__tool" draggable="true"><svg class="bpmn-stencil__icon"></svg></div>
      <div class="bpmn-canvas"><div class="bpmn-canvas__paper"></div></div>
    </div>`;
  const root = document.querySelector('.bpmn-editor')!;
  const canvas = document.querySelector<HTMLElement>('.bpmn-canvas')!;
  const tool = document.querySelector('.bpmn-stencil__tool')!;
  const drag = new StencilDragImage(root, canvas, () => highlight);
  return { canvas, tool, drag };
}

const fire = (target: Element, type: string, init: EventInit & { relatedTarget?: EventTarget | null } = {}): void => {
  // jsdom has no DragEvent; MouseEvent carries the relatedTarget the leave handler reads.
  target.dispatchEvent(new MouseEvent(type, { bubbles: true, ...init }));
};

describe('StencilDragImage drop highlight', () => {
  it('highlights the canvas while a stencil tool is over it and clears on drop', () => {
    const { canvas, tool } = setup(true);
    fire(tool, 'dragstart');
    fire(canvas, 'dragover');
    expect(canvas.classList.contains('bpmn-canvas--drop-target')).toBe(true);
    fire(canvas, 'drop');
    expect(canvas.classList.contains('bpmn-canvas--drop-target')).toBe(false);
  });

  it('keeps the highlight while moving between the canvas children and clears on leaving it', () => {
    const { canvas, tool } = setup(true);
    fire(tool, 'dragstart');
    fire(canvas, 'dragover');
    fire(canvas, 'dragleave', { relatedTarget: canvas.firstElementChild });
    expect(canvas.classList.contains('bpmn-canvas--drop-target')).toBe(true);
    fire(canvas, 'dragleave', { relatedTarget: document.body });
    expect(canvas.classList.contains('bpmn-canvas--drop-target')).toBe(false);
  });

  it('ignores drags that did not start on a stencil tool', () => {
    const { canvas } = setup(true);
    fire(canvas, 'dragover');
    expect(canvas.classList.contains('bpmn-canvas--drop-target')).toBe(false);
  });

  it('does not highlight when the option is off', () => {
    const { canvas, tool } = setup(false);
    fire(tool, 'dragstart');
    fire(canvas, 'dragover');
    expect(canvas.classList.contains('bpmn-canvas--drop-target')).toBe(false);
  });
});
