import { describe, expect, it } from 'vitest';
import { centeredBounds, place } from '../../src/editing/placement.js';
import { clampedDivider, compartmentAt, constrainedServiceBounds, movingKeys } from '../../src/editing/service-container.js';
import { dividerView, moveView, resizeView } from '../../src/editing/preview.js';
import { handlesFor } from '../../src/editing/handles.js';
import { appendKinds } from '../../src/editing/append-actions.js';
import type { DiagramShape, DiagramView } from '../../src/interop/contracts.js';

const service: DiagramShape = { key: 'service', kind: 5, bounds: { x: 0, y: 0, width: 520, height: 300 },
  decisionServiceDividerWaypoints: [{ x: 0, y: 150 }, { x: 520, y: 150 }],
  outputDecisionKeys: ['output'], internalDecisionKeys: ['internal'] };
const output: DiagramShape = { key: 'output', kind: 1, bounds: { x: 30, y: 50, width: 160, height: 60 } };
const internal: DiagramShape = { key: 'internal', kind: 1, bounds: { x: 30, y: 200, width: 160, height: 60 } };
const view: DiagramView = { shapes: [service, output, internal], edges: [
  { key: 'edge', kind: 1, sourceShapeKey: 'internal', targetShapeKey: 'output',
    waypoints: [{ x: 110, y: 200 }, { x: 110, y: 110 }], labelBounds: { x: 115, y: 150, width: 20, height: 15 } },
] };

describe('centered creation placement', () => {
  it('snaps the center before subtracting half size, matching BPMN', () => {
    expect(centeredBounds({ x: 104, y: 107 }, { width: 125, height: 45 }, { snapEnabled: true, gridSize: 10 }))
      .toEqual({ x: 37.5, y: 87.5, width: 125, height: 45 });
    expect(centeredBounds({ x: 104, y: 107 }, { width: 125, height: 45 }))
      .toEqual({ x: 41.5, y: 84.5, width: 125, height: 45 });
  });

  it('nudges colliding creates deterministically and respects disabled collision checks', () => {
    const diagram = { shapes: [output] };
    expect(place(diagram, { x: 110, y: 80 }, 1)).toMatchObject({ x: 90, y: 110 });
    expect(place(diagram, { x: 110, y: 80 }, 1, { preventCollisions: false })).toEqual(output.bounds);
  });

  it('places decisions inside a service but rejects inputs and straddling bounds', () => {
    expect(place({ shapes: [service] }, { x: 280, y: 80 }, 1)).toMatchObject({ x: 200, y: 50 });
    expect(place({ shapes: [service] }, { x: 280, y: 80 }, 2)).toBeNull();
    expect(place({ shapes: [service] }, { x: 280, y: 150 }, 1)).toBeNull();
  });

  it('does not nudge a crowded output into the internal compartment', () => {
    expect(place({ shapes: [{ ...service, bounds: { x: 0, y: 0, width: 200, height: 300 } }, output] },
      { x: 110, y: 80 }, 1)).toBeNull();
  });

  it('lets an appended decision cross only the outer border of the service it will grow', () => {
    const point = { x: 560, y: 80 };
    expect(place({ shapes: [service] }, point, 1)).toBeNull();
    expect(place({ shapes: [service] }, point, 1, { growService: 'service' })).toMatchObject({ x: 480, y: 50 });
    expect(place({ shapes: [service] }, point, 2, { growService: 'service' })).toBeNull();
    expect(place({ shapes: [service] }, { x: 560, y: 150 }, 1, { growService: 'service', preventCollisions: false })).toBeNull();
  });
});

describe('Decision Service auto-grow preview', () => {
  const consumer: DiagramShape = { key: 'consumer', kind: 1, bounds: { x: 800, y: 120, width: 160, height: 60 } };
  const grow: DiagramView = { shapes: [service, output, internal, consumer], edges: [
    { key: 'knowledge', kind: 2, sourceShapeKey: 'service', targetShapeKey: 'consumer',
      waypoints: [{ x: 520, y: 150 }, { x: 800, y: 150 }] },
  ] };

  it('grows a stationary service around a member crossing its outer border and re-anchors its edges', () => {
    const moved = moveView(grow, new Set(['output']), 400, 0);
    const grown = moved.shapes?.find((shape) => shape.key === 'service');
    expect(grown?.bounds).toEqual({ x: 0, y: 0, width: 600, height: 300 });
    expect(grown?.decisionServiceDividerWaypoints).toEqual([{ x: 0, y: 150 }, { x: 600, y: 150 }]);
    expect(moved.edges?.[0]?.waypoints?.[0]).toEqual({ x: 600, y: 150 });
    expect(compartmentAt(moved, { x: 430, y: 50, width: 160, height: 60 })).toMatchObject({ output: true });
  });

  it('grows the encapsulated side downward and the output side upward', () => {
    expect(moveView(grow, new Set(['internal']), 0, 60).shapes?.[0]?.bounds).toEqual({ x: 0, y: 0, width: 520, height: 330 });
    expect(moveView(grow, new Set(['output']), 0, -40).shapes?.[0]?.bounds).toEqual({ x: 0, y: -20, width: 520, height: 320 });
  });

  it('never grows for divider straddles or non-members', () => {
    expect(moveView(grow, new Set(['output']), 400, 60).shapes?.[0]).toBe(service);
    expect(moveView(grow, new Set(['consumer']), -320, -100).shapes?.[0]).toBe(service);
  });
});

describe('Decision Service provisional geometry', () => {
  it('expands explicit members once, ignoring geometric non-members', () => {
    expect([...movingKeys(view, ['service', 'output'])].sort()).toEqual(['internal', 'output', 'service']);
  });

  it('moves container members, divider, internal connectors and labels together once', () => {
    const moved = moveView(view, new Set(['service', 'output']), 10, 20);
    expect(moved.shapes?.find((shape) => shape.key === 'output')?.bounds).toEqual({ x: 40, y: 70, width: 160, height: 60 });
    expect(moved.shapes?.[0]?.decisionServiceDividerWaypoints?.[0]).toEqual({ x: 10, y: 170 });
    expect(moved.edges?.[0]?.waypoints).toEqual([{ x: 120, y: 220 }, { x: 120, y: 130 }]);
    expect(moved.edges?.[0]?.labelBounds?.x).toBe(125);
  });

  it('clamps the divider before members in either compartment', () => {
    expect(clampedDivider(view, service, 0)).toBe(120);
    expect(clampedDivider(view, service, 300)).toBe(190);
    expect(dividerView(view, 'service', 160).shapes?.[0]?.decisionServiceDividerWaypoints)
      .toEqual([{ x: 0, y: 160 }, { x: 520, y: 160 }]);
  });

  it('prevents container shrinking across member bounds and preserves node sizes', () => {
    const next = constrainedServiceBounds(view, service, { x: 100, y: 80, width: 50, height: 100 });
    expect(next).toEqual({ x: 20, y: 20, width: 180, height: 250 });
    expect(output.bounds?.width).toBe(160);
  });

  it('resolves compartments with full-bounds containment and rejects ambiguous services', () => {
    expect(compartmentAt(view, output.bounds!)).toMatchObject({ output: true });
    expect(compartmentAt(view, internal.bounds!)).toMatchObject({ output: false });
    expect(compartmentAt({ shapes: [service, { ...service, key: 'other' }] }, output.bounds!)).toBe('invalid');
  });

  it('reserves the service title and uses the same virtual splitter for imported output-only services', () => {
    const diagram = { shapes: [{ ...service, decisionServiceDividerWaypoints: null }] };
    expect(compartmentAt(diagram, { x: 30, y: 20, width: 160, height: 60 })).toBe('invalid');
    expect(compartmentAt(diagram, { x: 30, y: 30, width: 160, height: 60 })).toMatchObject({ output: true });
    expect(compartmentAt(diagram, output.bounds!)).toMatchObject({ output: true });
    expect(compartmentAt(diagram, internal.bounds!)).toMatchObject({ output: false });
  });

  it('clamps a resized divider inside the minimum compartments, matching managed edits', () => {
    const small = { ...service, outputDecisionKeys: [], internalDecisionKeys: [] };
    const next = constrainedServiceBounds({ shapes: [small] }, small, { x: 0, y: 0, width: 200, height: 100 });
    expect(next.height).toBe(190);
    expect(resizeView({ shapes: [small] }, 'service', next).shapes?.[0]?.decisionServiceDividerWaypoints)
      .toEqual([{ x: 0, y: 110 }, { x: 200, y: 110 }]);
  });

  it('retains collapsed resizing and hidden divider geometry without applying expanded compartment limits', () => {
    const collapsed = { ...service, isCollapsed: true };
    const bounds = { x: 10, y: 20, width: 260, height: 150 };
    expect(constrainedServiceBounds(view, collapsed, bounds)).toEqual(bounds);
    expect(resizeView({ shapes: [collapsed] }, 'service', bounds).shapes?.[0]?.decisionServiceDividerWaypoints)
      .toEqual([{ x: 10, y: 95 }, { x: 270, y: 95 }]);
  });

  it('exposes an accessible splitter and append actions only where applicable', () => {
    const handles = handlesFor([service, output], [], new Set(['service', 'output']), null, (_key, fallback) => fallback);
    expect(handles.filter((handle) => handle.kind === 'divider')).toHaveLength(1);
    expect(appendKinds(output.kind)).toEqual([1, 2, 4]);
    expect(appendKinds(service.kind)).toEqual([1]);
    expect(appendKinds(6)).toEqual([]);
    expect(appendKinds(0)).toEqual([]);
    expect(handlesFor([{ ...service, isCollapsed: true }], [], new Set(['service']), null, (_key, fallback) => fallback)
      .some((handle) => handle.kind === 'divider')).toBe(false);
  });
});
