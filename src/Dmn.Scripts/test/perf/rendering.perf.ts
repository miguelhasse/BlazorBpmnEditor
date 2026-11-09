import { dia } from '@joint/core';
import { describe, expect, it } from 'vitest';

import { moveView } from '../../src/editing/preview.js';
import { DocumentRenderer } from '../../src/graph/document-renderer.js';
import { projectView, ViewProjector } from '../../src/graph/projection.js';
import { ShapeKind } from '../../src/interop/contracts.js';
import { TableFontMetrics } from '../../src/labels/font-metrics.js';
import { boundaryPoint } from '../../src/routing/boundary.js';
import { dmnCellNamespace } from '../../src/shapes/registry.js';
import { syntheticView } from './synthetic.js';

// Vitest swallows console output from passing tests; the harness runs under Node, so write to stdout directly.
declare const process: { stdout: { write(text: string): void } };

/** Median milliseconds per call after a warm-up. */
function measure(name: string, iterations: number, run: (step: number) => void): number {
  for (let step = 0; step < Math.min(iterations, 20); step++) run(step);
  const samples: number[] = [];
  for (let step = 0; step < iterations; step++) {
    const started = performance.now();
    run(step);
    samples.push(performance.now() - started);
  }
  samples.sort((a, b) => a - b);
  const median = samples[Math.floor(samples.length / 2)] ?? 0;
  process.stdout.write(`${name.padEnd(52)} median ${median.toFixed(4)} ms  p95 ${(samples[Math.floor(samples.length * 0.95)] ?? 0).toFixed(4)} ms\n`);
  return median;
}

const options = { metrics: new TableFontMetrics(), drillDown: true };
const view = syntheticView(500);
const dragged = new Set(['s0', 's1', 's2']);

describe('DRD with 500 shapes and ~950 requirements', () => {
  it('reports projection, preview and render costs', () => {
    const graph = new dia.Graph({}, { cellNamespace: dmnCellNamespace });
    const renderer = new DocumentRenderer(graph);
    measure('initial render (empty graph)', 5, () => {
      renderer.clear();
      renderer.render(projectView(view, options));
    });
    measure('projectView (cold)', 50, () => { projectView(view, options); });
    const projector = new ViewProjector(options);
    renderer.render(projector.project(view));
    measure('moveView (3 shapes)', 200, (step) => { moveView(view, dragged, step % 40, 3); });
    measure('drag frame: moveView + project + render', 100, (step) => {
      renderer.render(projector.project(moveView(view, dragged, (step % 40) + 1, 3), true));
    });
    const fresh = structuredClone(view);
    measure('equal authoritative update (fresh JSON): project + render', 50, () => {
      renderer.render(projector.project(structuredClone(fresh)));
    });
    expect(graph.getCells().length).toBeGreaterThan(1000);
  });

  it('reports boundary intersection cost', () => {
    const bounds = { x: 10, y: 20, width: 160, height: 80 };
    measure('boundaryPoint input data', 2000, (step) => {
      boundaryPoint(ShapeKind.InputData, bounds, { x: 400, y: 300 + step });
    });
    measure('boundaryPoint knowledge source', 2000, (step) => {
      boundaryPoint(ShapeKind.KnowledgeSource, bounds, { x: 400, y: 300 + step });
    });
  });
});
