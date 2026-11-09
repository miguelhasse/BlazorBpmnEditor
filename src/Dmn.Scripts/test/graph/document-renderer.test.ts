import { dia } from '@joint/core';
import { describe, expect, it } from 'vitest';

import { DocumentRenderer } from '../../src/graph/document-renderer.js';
import { canDrillDown, cellId, contentBounds, projectView, ViewProjector } from '../../src/graph/projection.js';
import { moveView } from '../../src/editing/preview.js';
import { EdgeKind, LogicKind, ShapeKind, type DiagramView } from '../../src/interop/contracts.js';
import { TableFontMetrics } from '../../src/labels/font-metrics.js';
import { dmnCellNamespace } from '../../src/shapes/registry.js';

const options = { metrics: new TableFontMetrics(), drillDown: true };

const view: DiagramView = {
  shapes: [
    { key: 'd', kind: ShapeKind.Decision, name: 'Decide', bounds: { x: 100, y: 0, width: 120, height: 60 }, logicKind: LogicKind.DecisionTable },
    { key: 'i', kind: ShapeKind.InputData, name: 'Input', bounds: { x: 100, y: 200, width: 120, height: 45 } },
    { key: 'k', kind: ShapeKind.KnowledgeSource, name: 'Source', bounds: { x: 400, y: 0, width: 100, height: 60 } },
  ],
  edges: [
    {
      key: 'e', kind: EdgeKind.InformationRequirement, sourceShapeKey: 'i', targetShapeKey: 'd',
      waypoints: [{ x: 160, y: 200 }, { x: 160, y: 60 }],
    },
  ],
};

function render(renderer: DocumentRenderer, source: DiagramView) {
  return renderer.render(projectView(source, options));
}

describe('projectView', () => {
  it('is deterministic so equal views produce equal signatures', () => {
    const first = projectView(view, options).map((spec) => spec.signature);
    const second = projectView(structuredClone(view), options).map((spec) => spec.signature);
    expect(second).toEqual(first);
  });

  it('offers drill-down only for decisions with logic', () => {
    expect(canDrillDown(view.shapes?.[0])).toBe(true);
    expect(canDrillDown({ key: 'x', kind: ShapeKind.Decision })).toBe(false);
    expect(canDrillDown(view.shapes?.[1])).toBe(false);
  });

  it('measures the drawn content', () => {
    expect(contentBounds(view)).toEqual({ x: 100, y: 0, width: 400, height: 245 });
    expect(contentBounds({})).toBeNull();
  });

  it('draws an edge label on first render even when the document gives it no label bounds', () => {
    const labelled: DiagramView = { ...view, edges: (view.edges ?? []).map((edge) => ({ ...edge, name: 'uses' })) };
    const label = projectView(labelled, options).find((spec) => spec.id === cellId('edge', 'e', 'label'));
    expect(label?.type).toBe('dmn.Label');
    expect(label?.props).toMatchObject({ position: { x: 100, y: 115 }, size: { width: 120, height: 30 } });
    expect(projectView(view, options).some((spec) => spec.id === cellId('edge', 'e', 'label'))).toBe(false);
  });

  it('makes the whole text annotation box, text included, a hit target', () => {
    const annotated: DiagramView = {
      shapes: [...view.shapes ?? [], { key: 't', kind: ShapeKind.TextAnnotation, name: 'Note', bounds: { x: 0, y: 300, width: 100, height: 40 } }],
    };
    const specs = projectView(annotated, options);
    const hitOf = (key: string) => ((specs.find((spec) => spec.id === cellId('shape', key))?.props.attrs as Record<string, Record<string, unknown>>).hit);
    const markup = (new dmnCellNamespace.dmn.Node() as unknown as { markup: readonly { readonly selector?: string }[] }).markup;
    const selectors = markup.map((node) => node.selector);

    expect(selectors.indexOf('hit')).toBeLessThan(selectors.indexOf('body'));
    expect(selectors.indexOf('hit')).toBeLessThan(selectors.indexOf('label'));
    expect(hitOf('t')?.pointerEvents).toBe('all');
    expect(hitOf('d')?.pointerEvents).toBe('none');
  });
});

describe('ViewProjector', () => {
  it('reuses specs of unchanged items and rebuilds changed ones', () => {
    const projector = new ViewProjector(options);
    const first = projector.project(view);
    const moved = moveView(view, new Set(['k']), 10, 0);
    const second = projector.project(moved);
    const byId = (specs: typeof first, id: string) => specs.find((spec) => spec.id === id);
    const decision = byId(first, cellId('shape', 'd'));
    expect(decision).toBeDefined();
    expect(byId(second, cellId('shape', 'd'))).toBe(decision);
    const source = byId(first, cellId('shape', 'k'));
    expect(byId(second, cellId('shape', 'k'))?.signature).not.toBe(source?.signature);
    expect(second.map((spec) => spec.signature)).toEqual(projectView(moved, options).map((spec) => spec.signature));
  });

  it('recognizes fresh but equal items', () => {
    const projector = new ViewProjector(options);
    const first = projector.project(view);
    const second = projector.project(structuredClone(view));
    second.forEach((spec, index) => { expect(spec).toBe(first[index]); });
  });

  it('detects items mutated in place unless references are trusted', () => {
    const copy = structuredClone(view);
    const projector = new ViewProjector(options);
    const first = projector.project(copy);
    Object.assign(copy.shapes?.[0] ?? {}, { bounds: { x: 999, y: 7, width: 140, height: 70 } });
    expect(projector.project(copy, true)).toEqual(first);
    expect(projector.project(copy).map((spec) => spec.signature)).toEqual(projectView(copy, options).map((spec) => spec.signature));
    expect(projector.project(copy).map((spec) => spec.signature)).not.toEqual(first.map((spec) => spec.signature));
  });
});

describe('DocumentRenderer', () => {
  it('leaves unchanged cells untouched and updates moved ones in place', () => {
    const graph = new dia.Graph({}, { cellNamespace: dmnCellNamespace });
    const renderer = new DocumentRenderer(graph);
    expect(render(renderer, view)).toEqual({ added: 4, updated: 0, removed: 0, unchanged: 0 });
    const before = new Map(graph.getCells().map((cell) => [String(cell.id), cell]));

    expect(render(renderer, structuredClone(view))).toEqual({ added: 0, updated: 0, removed: 0, unchanged: 4 });

    const moved = moveView(view, new Set(['k']), 20, 10);
    expect(render(renderer, moved)).toEqual({ added: 0, updated: 1, removed: 0, unchanged: 3 });
    for (const cell of graph.getCells()) expect(before.get(String(cell.id))).toBe(cell);
    expect(render(renderer, structuredClone(moved))).toEqual({ added: 0, updated: 0, removed: 0, unchanged: 4 });
  });

  it('keeps type default attributes when a moved requirement is updated', () => {
    const graph = new dia.Graph({}, { cellNamespace: dmnCellNamespace });
    const renderer = new DocumentRenderer(graph);
    render(renderer, view);
    render(renderer, moveView(view, new Set(['i']), 0, 40));
    const link = graph.getCell('edge:e');
    expect(link.attr('line/connection')).toBe(true);
    expect(link.attr('wrapper/connection')).toBe(true);
  });

  it('removes cells for deleted items', () => {
    const graph = new dia.Graph({}, { cellNamespace: dmnCellNamespace });
    const renderer = new DocumentRenderer(graph);
    render(renderer, view);
    const stats = render(renderer, { ...view, edges: [] });
    expect(stats).toEqual({ added: 0, updated: 0, removed: 1, unchanged: 3 });
  });
});
