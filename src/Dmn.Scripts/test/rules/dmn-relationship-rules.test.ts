import { describe, expect, it } from 'vitest';

import shared from '../../../../rules/dmn-connection-cases.json' with { type: 'json' };
import {
  validateDmnRelationship,
  type DmnRelationshipEndpointKind,
  type DmnRelationshipKind,
} from '../../src/rules/dmn-relationship-rules.js';

interface SharedCase {
  readonly relationshipKind: DmnRelationshipKind;
  readonly rejectedRuleId: string;
  readonly allowedPairs: readonly { readonly sources: readonly string[]; readonly targets: readonly string[] }[];
}

const cases = shared.cases as readonly SharedCase[];
const endpoints = shared.endpointKinds as readonly DmnRelationshipEndpointKind[];

describe('validateDmnRelationship', () => {
  it('covers every shared relationship kind in order', () => {
    expect(cases.map((entry) => entry.relationshipKind)).toEqual(shared.relationshipKinds);
  });

  it('agrees with every shared relationship endpoint case', () => {
    for (const item of cases) {
      for (const source of endpoints) {
        for (const target of endpoints) {
          const allowed = item.allowedPairs.some((pair) => pair.sources.includes(source) && pair.targets.includes(target));
          const result = validateDmnRelationship(item.relationshipKind, source, target);
          const label = `${item.relationshipKind}: ${source} -> ${target}`;
          expect(result.isValid, label).toBe(allowed);
          expect(result.violations.map((violation) => violation.id), label).toEqual(allowed ? [] : [item.rejectedRuleId]);
        }
      }
    }
  });
});
