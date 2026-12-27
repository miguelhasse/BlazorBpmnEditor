/**
 * The token drawn travelling along a connector a simulation has just crossed.
 *
 * Purely visual. It is built from the connector's own rendered path, appended to the link view and
 * removed when its motion ends; nothing on the model or the link's attributes changes, so a moving
 * token can never be serialized, undone or mistaken for notation.
 *
 * Motion is opt-in twice over, exactly like the traversal dash animation: the host must have asked
 * for it with `data-bpmn-animation="tokens"`, and the reader must not have asked their system for
 * reduced motion. When either says no, the same step is shown as a static emphasis on the connector
 * instead, so nothing is lost by turning motion off.
 */

const SVG_NS = 'http://www.w3.org/2000/svg';

/** The default crossing time, when the state does not name one. */
export const DEFAULT_TOKEN_MILLISECONDS = 600;

/** The shortest crossing ever drawn: anything faster reads as a flicker rather than a movement. */
const MINIMUM_TOKEN_MILLISECONDS = 80;

const TOKEN_RADIUS = 6;

/**
 * Whether the reader has asked their system for reduced motion.
 *
 * Read through an optional lookup because a test DOM has no `matchMedia`, whatever the typings say.
 */
export function prefersReducedMotion(): boolean {
  const media = (globalThis as { matchMedia?: (query: string) => MediaQueryList }).matchMedia;
  return media?.call(globalThis, '(prefers-reduced-motion: reduce)').matches === true;
}

/** Whether moving tokens may be drawn inside the given element. */
export function motionAllowed(element: Element, reducedMotion: () => boolean = prefersReducedMotion): boolean {
  if (element.closest('[data-bpmn-animation="tokens"]') === null) return false;
  return !reducedMotion();
}
/** The crossing time actually used for a requested one. */
export function tokenDuration(requested: number | undefined): number {
  if (requested === undefined || !Number.isFinite(requested) || requested <= 0) return DEFAULT_TOKEN_MILLISECONDS;
  return Math.max(MINIMUM_TOKEN_MILLISECONDS, Math.round(requested));
}

/**
 * Builds one moving token, detached, following the given path.
 *
 * @param path The connector's rendered path data, in the link view's own coordinates.
 * @param milliseconds How long the crossing takes.
 * @returns A `<circle>` carrying its `<animateMotion>`; the caller appends it and starts it.
 */
export function buildMovingToken(path: string, milliseconds: number): SVGCircleElement {
  const token = document.createElementNS(SVG_NS, 'circle');
  token.setAttribute('class', 'bpmn-exec-moving-token');
  token.setAttribute('r', String(TOKEN_RADIUS));
  token.setAttribute('pointer-events', 'none');
  token.setAttribute('aria-hidden', 'true');

  const motion = document.createElementNS(SVG_NS, 'animateMotion');
  motion.setAttribute('path', path);
  motion.setAttribute('dur', `${String(tokenDuration(milliseconds))}ms`);
  motion.setAttribute('begin', 'indefinite');
  motion.setAttribute('fill', 'freeze');
  motion.setAttribute('repeatCount', '1');
  token.append(motion);

  return token;
}

/**
 * Starts a token's motion and removes it once the motion ends.
 *
 * Environments without SMIL timing (a test DOM, say) leave the token where it is; it is removed with
 * the rest of the overlay on the next draw.
 */
export function startMovingToken(token: SVGCircleElement): void {
  const motion = token.firstElementChild as (SVGElement & { beginElement?: () => void }) | null;
  if (motion === null || typeof motion.beginElement !== 'function') return;

  motion.addEventListener('endEvent', () => { token.remove(); }, { once: true });
  motion.beginElement();
}
