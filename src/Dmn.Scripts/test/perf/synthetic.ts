import { EdgeKind, LogicKind, ShapeKind, type DiagramEdge, type DiagramShape, type DiagramView, type Point } from '../../src/interop/contracts.js';

const kinds = [ShapeKind.Decision, ShapeKind.InputData, ShapeKind.BusinessKnowledgeModel, ShapeKind.KnowledgeSource];

/** A grid DRD with `count` shapes and requirements between horizontal and vertical neighbours. */
export function syntheticView(count: number): DiagramView {
  const columns = Math.ceil(Math.sqrt(count));
  const shapes: DiagramShape[] = [];
  for (let index = 0; index < count; index++) {
    const kind = kinds[index % kinds.length] ?? ShapeKind.Decision;
    shapes.push({
      key: `s${String(index)}`,
      kind,
      name: `Element number ${String(index)} with a longer wrapped name`,
      bounds: { x: (index % columns) * 220, y: Math.floor(index / columns) * 140, width: 160, height: 80 },
      logicKind: kind === ShapeKind.Decision ? LogicKind.DecisionTable : LogicKind.None,
    });
  }
  const middle = (shape: DiagramShape): Point => ({ x: (shape.bounds?.x ?? 0) + 80, y: (shape.bounds?.y ?? 0) + 40 });
  const edges: DiagramEdge[] = [];
  for (let index = 0; index < count; index++) {
    const source = shapes[index] as DiagramShape;
    for (const next of [index + 1, index + columns]) {
      if (next >= count || (next === index + 1 && next % columns === 0)) continue;
      const target = shapes[next] as DiagramShape;
      edges.push({
        key: `e${String(index)}-${String(next)}`,
        kind: EdgeKind.InformationRequirement,
        sourceShapeKey: source.key,
        targetShapeKey: target.key,
        waypoints: [middle(source), middle(target)],
      });
    }
  }
  return { shapes, edges };
}
