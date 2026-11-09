import { registerKeyboardEvents, type DmnBlazorEventHost } from './input/blazor-events.js';

/** Blazor JS initializer: registers the editor's custom keyboard events. */
export function afterStarted(blazor: DmnBlazorEventHost): void {
  registerKeyboardEvents(blazor);
}

/** Blazor Web JS initializer. */
export function afterWebStarted(blazor: DmnBlazorEventHost): void {
  registerKeyboardEvents(blazor);
}

export { setDmnHistoryShortcutScope } from './input/history-scope.js';
export { validateDmnRelationship } from './rules/dmn-relationship-rules.js';
export { showDmnCanvasConfirmation } from './interop/dialog.js';
export { positionDmnContextMenu } from './editing/host-menu.js';
export {
  disposeDmnJointDiagram,
  executeDmnViewportCommand,
  executeDmnAppendAction,
  executeDmnMenuAction,
  focusDmnJointDiagram,
  mountDmnJointDiagram,
  patchDmnJointDiagram,
  updateDmnJointDiagram,
} from './canvas/handle.js';
