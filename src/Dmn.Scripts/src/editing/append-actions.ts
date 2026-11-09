import { ShapeKind } from '../interop/contracts.js';

const decisionActions: readonly number[] = [ShapeKind.Decision, ShapeKind.InputData, ShapeKind.KnowledgeSource];
const otherActions: readonly number[] = [ShapeKind.Decision];
const noActions: readonly number[] = [];

/** Existing append choices, shared by canvas shortcuts, context menus and host toolbars. */
export function appendKinds(kind: number): readonly number[] {
  if (kind === ShapeKind.Decision) return decisionActions;
  switch (kind) {
    case ShapeKind.InputData:
    case ShapeKind.BusinessKnowledgeModel:
    case ShapeKind.KnowledgeSource:
    case ShapeKind.DecisionService:
      return otherActions;
    default:
      return noActions;
  }
}
