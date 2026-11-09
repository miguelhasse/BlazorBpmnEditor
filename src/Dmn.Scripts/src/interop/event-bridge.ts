import type { CanvasEdit, ContextMenuState, ContextualActionsState, DotNetReference, Guard, LabelEditRequest } from './contracts.js';

/** 0 for a shape, 1 for an edge: `DmnDiagramElementKind`. */
export type ElementKind = 0 | 1;

/**
 * Typed calls into `DmnJointDiagramEventBridge`. Fire-and-forget notifications swallow
 * transport failures so a disconnected circuit cannot surface as an unhandled rejection; edits
 * propagate them so the caller can report and roll back.
 */
export class EventBridge {
  readonly #reference: DotNetReference;

  public constructor(reference: DotNetReference) {
    this.#reference = reference;
  }

  public select(key: string, kind: ElementKind, mode: number, guard: Guard): Promise<void> {
    return this.#notify('SelectAsync', key, kind, mode, guard);
  }

  public inspect(key: string, kind: ElementKind, guard: Guard): Promise<void> {
    return this.#notify('InspectAsync', key, kind, guard);
  }

  public rename(key: string, kind: ElementKind, guard: Guard): Promise<void> {
    return this.#notify('RenameAsync', key, kind, guard);
  }

  public labelEditRequested(request: LabelEditRequest, guard: Guard): Promise<void> {
    return this.#notify('LabelEditRequestedAsync', request, guard);
  }

  public delete(key: string, kind: ElementKind, guard: Guard): Promise<void> {
    return this.#notify('DeleteAsync', key, kind, guard);
  }

  public async moveShape(key: string, x: number, y: number, guard: Guard): Promise<boolean> {
    try {
      return await this.#reference.invokeMethodAsync('MoveShapeAsync', key, x, y, guard) === true;
    } catch {
      return false;
    }
  }

  public async edit(edit: CanvasEdit, guard: Guard): Promise<boolean> {
    return await this.#reference.invokeMethodAsync('EditAsync', edit, guard) === true;
  }

  public async selectMany(keys: readonly string[], guard: Guard): Promise<Guard | null> {
    const result = await this.#reference.invokeMethodAsync('SelectManyAsync', keys, guard);
    return result !== null && typeof result === 'object' ? result : null;
  }

  public viewportChanged(zoom: number): Promise<void> {
    return this.#notify('ViewportChangedAsync', zoom);
  }

  public contextualActionsChanged(state: ContextualActionsState | null, guard: Guard): Promise<void> {
    return this.#notify('ContextualActionsChangedAsync', state, guard);
  }

  public contextMenuRequested(state: ContextMenuState): Promise<void> {
    return this.#notify('ContextMenuRequestedAsync', state);
  }

  public drillDown(key: string, guard: Guard): Promise<void> {
    return this.#notify('DrillDownAsync', key, guard);
  }

  async #notify(method: string, ...args: unknown[]): Promise<void> {
    try {
      await this.#reference.invokeMethodAsync(method, ...args);
    } catch {
      // The managed side reports its own failures; a lost circuit has no one left to tell.
    }
  }
}
