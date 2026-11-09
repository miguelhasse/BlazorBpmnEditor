// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { HOVER_GRACE_MILLISECONDS, HoverTracker, type HoverTarget } from '../../src/editing/hover-tracker.js';

describe('HoverTracker', () => {
  let host: HTMLElement;
  let shape: HTMLElement;
  let tools: HTMLElement;
  let blank: HTMLElement;
  let suspended: boolean;
  let changed: (string | null)[];
  let tracker: HoverTracker;

  beforeEach(() => {
    vi.useFakeTimers();
    host = document.createElement('div');
    shape = document.createElement('div');
    tools = document.createElement('div');
    blank = document.createElement('div');
    host.append(shape, tools, blank);
    document.body.append(host);
    suspended = false;
    changed = [];
    tracker = new HoverTracker(host, {
      resolve: (target): HoverTarget => target === shape
        ? { kind: 'element', id: 'Task_1' }
        : target === tools ? { kind: 'tools' } : { kind: 'none' },
      suspended: () => suspended,
      changed: (id) => { changed.push(id); },
    });
  });

  afterEach(() => {
    tracker.dispose();
    host.remove();
    vi.useRealTimers();
  });

  // MouseEvent supplies the PointerEvent fields the tracker reads in jsdom.
  const move = (target: HTMLElement, buttons = 0): void => {
    target.dispatchEvent(new MouseEvent('pointermove', { bubbles: true, buttons }));
  };

  it('hovers an element as soon as the pointer is on it', () => {
    move(shape);

    expect(tracker.hovered).toBe('Task_1');
    expect(changed).toEqual(['Task_1']);
  });

  it('keeps the hover through the grace period after leaving, then drops it', () => {
    move(shape);
    move(blank);

    vi.advanceTimersByTime(HOVER_GRACE_MILLISECONDS - 1);
    expect(tracker.hovered).toBe('Task_1');

    vi.advanceTimersByTime(1);
    expect(tracker.hovered).toBeNull();
    expect(changed).toEqual(['Task_1', null]);
  });

  it('keeps the hover while the pointer is on the tools', () => {
    move(shape);
    move(blank);
    move(tools);

    vi.advanceTimersByTime(HOVER_GRACE_MILLISECONDS * 2);
    expect(tracker.hovered).toBe('Task_1');
  });

  it('drops the hover after the grace period once the pointer leaves the canvas', () => {
    move(shape);
    host.dispatchEvent(new MouseEvent('pointerleave', { buttons: 0 }));

    vi.advanceTimersByTime(HOVER_GRACE_MILLISECONDS);
    expect(tracker.hovered).toBeNull();
  });

  it('ignores a pointer with a button down, so a gesture keeps the tools it started from', () => {
    move(shape);
    move(blank, 1);

    vi.advanceTimersByTime(HOVER_GRACE_MILLISECONDS * 2);
    expect(tracker.hovered).toBe('Task_1');
  });

  it('drops the hover while suspended and does not take a new one', () => {
    move(shape);
    suspended = true;
    move(shape);

    expect(tracker.hovered).toBeNull();
    expect(changed).toEqual(['Task_1', null]);
  });

  it('stops listening once disposed', () => {
    tracker.dispose();
    move(shape);

    expect(tracker.hovered).toBeNull();
    expect(changed).toEqual([]);
  });
});
