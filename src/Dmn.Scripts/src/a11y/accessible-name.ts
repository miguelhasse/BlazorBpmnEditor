import { ShapeKind, type DiagramEdge, type DiagramShape } from '../interop/contracts.js';

export type CanvasText = (key: string, fallback: string) => string;

const shapeKinds = ['Element', 'Decision', 'InputData', 'BusinessKnowledgeModel', 'KnowledgeSource', 'DecisionService', 'TextAnnotation'];
const edgeKinds = ['Relationship', 'InformationRequirement', 'KnowledgeRequirement', 'AuthorityRequirement', 'Association'];

export function accessibleName(item: DiagramShape | DiagramEdge, edge: boolean, text: CanvasText): string {
  const kind = (edge ? edgeKinds : shapeKinds)[item.kind] ?? (edge ? 'Relationship' : 'Element');
  const readable = text(`Diagram.${kind}`, kind.replace(/([a-z])([A-Z])/g, '$1 $2'));
  const name = (item.label ?? item.name ?? '').replace(/\s+/g, ' ').trim();
  const label = name.length === 0 ? readable : format(text('Canvas.ElementName', '{0}: {1}'), readable, name);
  return 'outputDecisionKeys' in item && item.kind === ShapeKind.DecisionService && item.isCollapsed !== true
    ? format(text('Canvas.ServiceCompartments', '{0}; {1} output decisions, {2} internal decisions.'),
      label, item.outputDecisionKeys.length, item.internalDecisionKeys?.length ?? 0)
    : label;
}

export function format(template: string, ...args: readonly (string | number)[]): string {
  return template.replace(/\{(\d+)\}/g, (match: string, index: string) => String(args[Number(index)] ?? match));
}
