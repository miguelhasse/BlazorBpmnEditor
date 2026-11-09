/** The private drag payload a stencil entry carries: the `DmnDiagramShapeKind` to create. */
export const STENCIL_MIME = 'application/x-dmn-stencil';

/**
 * Wires HTML drag and drop from the editor's stencil panel onto the canvas.
 *
 * The canvas owns the payload: a capture-phase `dragstart` inside the closest `[data-dmn-editor]`
 * stamps the kind from `[data-dmn-stencil]`, so neither kit has to know the MIME type. Drops create
 * at the pointer in model coordinates; an armed tool is the fallback payload.
 *
 * The drag preview is the stencil icon alone, not the whole row with its label, matching the BPMN
 * stencil. Its centre follows the pointer, matching the dropped element's anchor.
 * `highlightDropTarget` decides whether the canvas shows its drop-region overlay while a stencil
 * entry is over it.
 */
export function registerStencilDrag(
  host: HTMLElement,
  signal: AbortSignal,
  isReadOnly: () => boolean,
  armedTool: () => number | null,
  create: (kind: number, clientX: number, clientY: number) => void,
  highlightDropTarget: () => boolean = () => true,
): void {
  const scope = host.closest('[data-dmn-editor]') ?? host.parentElement;
  scope?.addEventListener('dragstart', (event) => {
    if (!(event instanceof DragEvent) || isReadOnly() || event.dataTransfer === null) return;
    const entry = event.target instanceof Element ? event.target.closest<HTMLElement>('[data-dmn-stencil]') : null;
    if (entry === null) return;
    event.dataTransfer.setData(STENCIL_MIME, entry.dataset.dmnStencil ?? '');
    event.dataTransfer.effectAllowed = 'copy';
    setIconDragImage(event.dataTransfer, entry);
  }, { capture: true, signal });

  host.addEventListener('dragover', (event) => {
    if (isReadOnly()) return;
    if (armedTool() === null && event.dataTransfer?.types.includes(STENCIL_MIME) !== true) return;
    event.preventDefault();
    if (event.dataTransfer !== null) event.dataTransfer.dropEffect = 'copy';
    host.classList.toggle('dmn-canvas--drop-target', highlightDropTarget());
  }, { signal });

  host.addEventListener('dragleave', () => { host.classList.remove('dmn-canvas--drop-target'); }, { signal });

  host.addEventListener('drop', (event) => {
    host.classList.remove('dmn-canvas--drop-target');
    const payload = event.dataTransfer?.getData(STENCIL_MIME);
    const kind = payload === undefined || payload === '' ? armedTool() : Number(payload);
    if (kind === null || !Number.isInteger(kind) || kind < 1 || kind > 6 || isReadOnly()) return;
    event.preventDefault();
    create(kind, event.clientX, event.clientY);
  }, { signal });
}

/**
 * Replaces the browser's row snapshot with the entry's icon. Guarded because a throw inside
 * `dragstart` cancels the drag, which is worse than a preview that keeps the default image.
 */
function setIconDragImage(transfer: DataTransfer, entry: Element): void {
  try {
    const icon = entry.querySelector('.dmn-stencil__icon');
    if (icon === null) return;
    const box = icon.getBoundingClientRect();
    if (box.width === 0 || box.height === 0) return;
    transfer.setDragImage(icon, box.width / 2, box.height / 2);
  } catch {
    // The browser keeps its default image.
  }
}
