import type { CanvasOptions, DiagramView, DiagramViewPatch, DotNetReference, Guard, ViewportCommand } from '../interop/contracts.js';
import { DmnCanvasInstance } from './instance.js';
import { applyViewPatch } from './view-patch.js';

const instances = new WeakMap<HTMLElement, DmnCanvasInstance>();

/**
 * Mounts a DRD canvas on a Blazor-rendered host. Without `options` the canvas offers navigation,
 * selection and inspection requests only; with them it is the full editing canvas.
 */
export function mountDmnJointDiagram(
  host: HTMLElement,
  view: DiagramView,
  guard: Guard,
  readOnly: boolean,
  reference: DotNetReference,
  options?: CanvasOptions | null,
  revision = 0,
): void {
  if (instances.has(host)) throw new Error('The DMN canvas is already mounted on this element.');
  const instance = new DmnCanvasInstance(host, view, guard, readOnly, reference, options ?? undefined);
  instance.viewRevision = revision;
  instances.set(host, instance);
}

/** Applies Blazor's authoritative view; unchanged cells are left untouched. */
export function updateDmnJointDiagram(
  host: HTMLElement,
  view: DiagramView,
  guard: Guard,
  readOnly: boolean,
  options?: CanvasOptions | null,
  revision = 0,
): void {
  const instance = instances.get(host);
  if (instance === undefined) return;
  instance.viewRevision = revision;
  instance.update(view, guard, readOnly, options ?? undefined);
}

/**
 * Applies only the items Blazor changed since the view at `patch.baseRevision`. Returns false,
 * leaving the canvas untouched, when this canvas holds another view; Blazor then sends the full view.
 */
export function patchDmnJointDiagram(
  host: HTMLElement,
  patch: DiagramViewPatch,
  guard: Guard,
  readOnly: boolean,
  options?: CanvasOptions | null,
): boolean {
  const instance = instances.get(host);
  if (instance?.viewRevision !== patch.baseRevision) return false;
  const view = applyViewPatch(instance.view, patch);
  if (view === null) return false;
  instance.viewRevision = patch.revision;
  instance.update(view, guard, readOnly, options ?? undefined, true);
  return true;
}

/** Moves focus to the current canvas item, or to the canvas itself when it is empty. */
export function focusDmnJointDiagram(host: HTMLElement): boolean {
  return instances.get(host)?.focus() ?? false;
}

/** Runs a viewport command — zoom in or out, reset, fit — issued by the editor chrome. */
export function executeDmnViewportCommand(host: HTMLElement, command: ViewportCommand): void {
  instances.get(host)?.execute(command);
}

/** Dispatches a guarded append through the existing canvas placement and edit pipeline. */
export function executeDmnAppendAction(host: HTMLElement, key: string, kind: number, guard: Guard): boolean {
  return instances.get(host)?.append(key, kind, guard) ?? false;
}

/** Dispatches an offered menu action against the exact rendered session state. */
export function executeDmnMenuAction(host: HTMLElement, key: string | null, command: string, guard: Guard): boolean {
  return instances.get(host)?.action(key, command, guard) ?? false;
}

export function disposeDmnJointDiagram(host: HTMLElement): void {
  instances.get(host)?.dispose();
  instances.delete(host);
}
