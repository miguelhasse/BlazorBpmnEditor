import { dia } from '@joint/core';
import { describe, expect, it } from 'vitest';

import { handlesFor, isResizable, removePoint, resizeBounds } from '../../src/editing/handles.js';
import { relationshipFor } from '../../src/editing/interaction-controller.js';
import { changedEdges, moveView, resizeView } from '../../src/editing/preview.js';
import { singleStroke } from '../../src/editing/selection-view.js';
import { EdgeKind, ShapeKind, type DiagramView } from '../../src/interop/contracts.js';
import { boundaryPoint } from '../../src/routing/boundary.js';

const view: DiagramView = {
  shapes: [
    { key: 'a', kind: ShapeKind.InputData, bounds: { x: 0, y: 0, width: 100, height: 50 } },
    { key: 'b', kind: ShapeKind.Decision, bounds: { x: 0, y: 200, width: 100, height: 50 } },
  ],
  edges: [{
    key: 'e', kind: EdgeKind.InformationRequirement, sourceShapeKey: 'a', targetShapeKey: 'b',
    waypoints: [{ x: 50, y: 50 }, { x: 50, y: 120 }, { x: 50, y: 200 }],
  }],
};

describe('moveView', () => {
  it('re-anchors the connected end on the moved outline and keeps inner vertices', () => {
    const moved = moveView(view, new Set(['a']), 10, 0);
    expect(moved.shapes?.[0]?.bounds?.x).toBe(10);
    const [start, middle, end] = moved.edges?.[0]?.waypoints ?? [];
    expect(start?.y).toBeCloseTo(50, 0);
    expect(start?.x).toBeGreaterThan(50);
    expect(start?.x).toBeLessThan(60);
    expect(middle).toEqual({ x: 50, y: 120 });
    expect(end).toEqual({ x: 50, y: 200 });
    expect(changedEdges(view, moved)).toEqual([{ key: 'e', points: [
      { x: start?.x, y: start?.y, originalIndex: 0 }, { x: 50, y: 120, originalIndex: 1 }, { x: 50, y: 200, originalIndex: 2 }] }]);
  });

  it('moves enclosed requirements whole and returns the same view for no delta', () => {
    expect(moveView(view, new Set(['a']), 0, 0)).toBe(view);
    const moved = moveView(view, new Set(['a', 'b']), 0, 5);
    expect(moved.edges?.[0]?.waypoints?.map((point) => point.y)).toEqual([55, 125, 205]);
  });
});

describe('resizeView', () => {
  it('resizes the shape and keeps the target end on its outline', () => {
    const resized = resizeView(view, 'b', { x: 0, y: 220, width: 140, height: 80 });
    expect(resized.shapes?.[1]?.bounds).toEqual({ x: 0, y: 220, width: 140, height: 80 });
    expect(resized.edges?.[0]?.waypoints?.at(-1)?.y).toBeCloseTo(220, 0);
  });
});

describe('boundaryPoint', () => {
  const bounds = { x: 0, y: 0, width: 100, height: 50 };

  it('meets the outline toward the target', () => {
    expect(boundaryPoint(ShapeKind.Decision, bounds, { x: 50, y: 300 })).toEqual({ x: 50, y: 50 });
    expect(boundaryPoint(ShapeKind.Decision, bounds, { x: 400, y: 25 })).toEqual({ x: 100, y: 25 });
    expect(boundaryPoint(ShapeKind.TextAnnotation, bounds, { x: -400, y: 25 })).toEqual({ x: 0, y: 25 });
  });

  it('follows the rounded input-data outline inside its box', () => {
    const point = boundaryPoint(ShapeKind.InputData, bounds, { x: 500, y: 100 });
    expect(point.x).toBeGreaterThan(75);
    expect(point.x).toBeLessThan(100);
    expect(Math.hypot(point.x - 75, point.y - 25)).toBeCloseTo(25, 0);
  });
});

describe('resize policy', () => {
  const text = (_: string, fallback: string): string => fallback;

  it('offers BPMN-style resize tools only on containers', () => {
    for (const kind of [ShapeKind.Decision, ShapeKind.InputData, ShapeKind.BusinessKnowledgeModel, ShapeKind.KnowledgeSource]) {
      expect(isResizable(kind)).toBe(false);
      const handles = handlesFor([{ key: 'x', kind, bounds: { x: 0, y: 0, width: 100, height: 50 } }], [], new Set(['x']), null, text);
      expect(handles.filter((handle) => handle.kind === 'resize')).toHaveLength(0);
      expect(handles.find((handle) => handle.kind === 'connect')?.point).toEqual({ x: 112, y: 25 });
    }
    const service = handlesFor([{ key: 's', kind: ShapeKind.DecisionService, bounds: { x: 0, y: 0, width: 300, height: 200 } }], [], new Set(['s']), null, text);
    expect(service.filter((handle) => handle.kind === 'resize')).toHaveLength(8);
  });

  it('gives a selected edge only BPMN-style end handles and a delete button, never label, vertex or segment points', () => {
    const named = (view.edges ?? []).map((edge) => ({ ...edge, name: 'uses' }));
    const handles = handlesFor(view.shapes ?? [], named, new Set(['e']), null, text);
    expect(handles.map((handle) => handle.kind).sort()).toEqual(['reconnect', 'reconnect', 'remove']);
    expect(handles.filter((handle) => handle.kind === 'reconnect').map((handle) => handle.point)).toEqual([{ x: 50, y: 50 }, { x: 50, y: 200 }]);
    expect(handles.find((handle) => handle.kind === 'remove')?.point).toEqual(removePoint([{ x: 50, y: 50 }, { x: 50, y: 120 }, { x: 50, y: 200 }]));
    expect(handlesFor(view.shapes ?? [], view.edges ?? [], new Set(['e']), null, text).map((handle) => handle.kind)).toEqual(['reconnect', 'reconnect', 'remove']);
  });

  it('places the delete button beside the start of the route, as BPMN does', () => {
    expect(removePoint([{ x: 50, y: 50 }, { x: 50, y: 120 }, { x: 50, y: 200 }])).toEqual({ x: 68, y: 74 });
    expect(removePoint([{ x: 0, y: 0 }, { x: 10, y: 0 }, { x: 10, y: 100 }])).toEqual({ x: 28, y: 14 });
  });

  it('frames a selected decision service with one outline instead of tracing its divider', () => {
    expect(singleStroke(new dia.Element({ dmnShapeKind: ShapeKind.DecisionService }))).toBe(true);
    expect(singleStroke(new dia.Element({ dmnShapeKind: ShapeKind.Decision }))).toBe(false);
  });

  it('keeps the opposite edges and the minimum size', () => {
    const bounds = { x: 100, y: 100, width: 300, height: 200 };
    expect(resizeBounds(bounds, 'nw', { x: -20, y: -10 }, ShapeKind.DecisionService)).toEqual({ x: 80, y: 90, width: 320, height: 210 });
    expect(resizeBounds(bounds, 'e', { x: -500, y: 40 }, ShapeKind.DecisionService)).toEqual({ x: 100, y: 100, width: 120, height: 200 });
  });
});

describe('relationshipFor', () => {
  it('prefers the specific DMN requirement and only uses an association with a text annotation', () => {
    const [input, decision] = view.shapes ?? [];
    expect(relationshipFor(input!, decision!)).toEqual({ kind: EdgeKind.InformationRequirement });
    expect(relationshipFor({ key: 'k', kind: ShapeKind.KnowledgeSource }, decision!)).toEqual({ kind: EdgeKind.AuthorityRequirement });
    expect(relationshipFor(decision!, { key: 'n', kind: ShapeKind.TextAnnotation })).toEqual({ kind: EdgeKind.Association });
    expect(relationshipFor(decision!, input!)).toHaveProperty('violations');
  });
});