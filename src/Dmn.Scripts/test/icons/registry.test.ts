import { describe, expect, it } from 'vitest';

import bpmnManifest from '../../../../icons/bpmn-icons.json' with { type: 'json' };
import dmnManifest from '../../../../icons/dmn-icons.json' with { type: 'json' };
import { iconById, iconFor, iconTransform } from '../../src/icons/registry.js';
import { EdgeKind, LogicKind, ShapeKind } from '../../src/interop/contracts.js';

describe('icon registry', () => {
  it('uses the BPMN envelope, source, glyph and typed-assignment fields', () => {
    expect(dmnManifest.manifestVersion).toBe(bpmnManifest.manifestVersion);
    expect(Object.keys(dmnManifest)).toEqual(Object.keys(bpmnManifest));
    expect(Object.keys(dmnManifest.source)).toEqual(Object.keys(bpmnManifest.source));
    expect(Object.keys(dmnManifest.fontMetrics)).toEqual(Object.keys(bpmnManifest.fontMetrics));
    expect(dmnManifest.contentHash).toMatch(/^[a-f0-9]{64}$/);
    for (const glyph of dmnManifest.icons) {
      expect(Object.keys(glyph), glyph.iconId).toEqual(Object.keys(bpmnManifest.icons[0] ?? {}));
    }
    for (const assignment of dmnManifest.assignments) {
      expect(Object.keys(assignment)).toEqual(Object.keys(bpmnManifest.assignments[0] ?? {}));
    }
  });

  it('resolves every supported notation kind and preserves original glyph provenance', () => {
    for (const name of Object.keys(ShapeKind).filter((kind) => kind !== 'Unknown')) {
      expect(iconFor('shape', name), name).toBeDefined();
    }
    for (const name of Object.keys(EdgeKind).filter((kind) => kind !== 'Unknown')) {
      expect(iconFor('edge', name), name).toBeDefined();
    }
    for (const name of Object.keys(LogicKind).filter((kind) => kind !== 'None' && kind !== 'Other')) {
      expect(iconFor('logic', name)?.upstreamName, name).toBeTruthy();
    }
    expect(iconFor('shape', 'BusinessKnowledgeModel')).toMatchObject({
      iconId: 'business-knowledge-model', upstreamName: 'business-knowledge', codePoint: 'U+E817',
    });
    expect(iconById('drill-down')).toMatchObject({ upstreamName: null, codePoint: null });
    expect(iconFor('logic', 'Missing')).toBeUndefined();
  });

  it('scales the 24-unit icon box', () => {
    expect(iconTransform(10, 20, 12)).toContain('0.5');
  });
});
