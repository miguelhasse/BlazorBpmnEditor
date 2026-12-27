// @vitest-environment jsdom
//
// Moving tokens are real SVG nodes, so these assert against a DOM: what is built, when motion is
// allowed at all, and that the token never claims to be part of the diagram.

import { describe, expect, it } from 'vitest';

import {
  buildMovingToken,
  DEFAULT_TOKEN_MILLISECONDS,
  motionAllowed,
  startMovingToken,
  tokenDuration,
} from '../../src/execution/moving-token.js';

function host(animation: string | null): Element {
  const root = document.createElement('section');
  if (animation !== null) root.setAttribute('data-bpmn-animation', animation);
  const paper = document.createElement('div');
  root.append(paper);
  return paper;
}

describe('motionAllowed', () => {
  it('requires the host to have opted in', () => {
    expect(motionAllowed(host(null), () => false)).toBe(false);
  });

  it('allows motion when the host opted in and the reader did not ask for less', () => {
    expect(motionAllowed(host('tokens'), () => false)).toBe(true);
  });

  it('lets the reader\'s reduced-motion preference win over the host', () => {
    expect(motionAllowed(host('tokens'), () => true)).toBe(false);
  });

  it('treats an environment without matchMedia as not asking for reduced motion', () => {
    // jsdom has no matchMedia: the default lookup must not throw.
    expect(motionAllowed(host('tokens'))).toBe(true);
  });
});

describe('tokenDuration', () => {
  it.each([undefined, 0, -5, Number.NaN])('falls back to the default for %s', (requested) => {
    expect(tokenDuration(requested)).toBe(DEFAULT_TOKEN_MILLISECONDS);
  });

  it('keeps a reasonable request', () => {
    expect(tokenDuration(300)).toBe(300);
  });

  it('never draws a crossing so short it reads as a flicker', () => {
    expect(tokenDuration(5)).toBe(80);
  });
});

describe('buildMovingToken', () => {
  it('follows the connector path for the requested time and starts only when asked', () => {
    const token = buildMovingToken('M 0 0 L 100 0', 250);
    const motion = token.querySelector('animateMotion');

    expect(token.getAttribute('class')).toBe('bpmn-exec-moving-token');
    expect(motion?.getAttribute('path')).toBe('M 0 0 L 100 0');
    expect(motion?.getAttribute('dur')).toBe('250ms');
    expect(motion?.getAttribute('begin')).toBe('indefinite');
  });

  it('is hidden from assistive technology and from pointer hits', () => {
    // The step is announced by the editor and drawn statically on the connector; the token is decoration.
    const token = buildMovingToken('M 0 0 L 1 1', 100);

    expect(token.getAttribute('aria-hidden')).toBe('true');
    expect(token.getAttribute('pointer-events')).toBe('none');
  });

  it('can be started where SMIL timing is unavailable without throwing', () => {
    const token = buildMovingToken('M 0 0 L 1 1', 100);
    document.body.append(token);

    expect(() => { startMovingToken(token); }).not.toThrow();
    token.remove();
  });
});
