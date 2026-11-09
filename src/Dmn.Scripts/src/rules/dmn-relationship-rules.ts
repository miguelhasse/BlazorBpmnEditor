import table from '../../../../rules/dmn-rules.json' with { type: 'json' };

export type DmnRelationshipKind =
  | 'unknown'
  | 'informationRequirement'
  | 'knowledgeRequirement'
  | 'authorityRequirement'
  | 'association';

export type DmnRelationshipEndpointKind =
  | 'unknown'
  | 'decision'
  | 'inputData'
  | 'businessKnowledgeModel'
  | 'knowledgeSource'
  | 'decisionService'
  | 'textAnnotation'
  | 'otherDmnElement';

type Predicate =
  | { readonly op: 'and' | 'or'; readonly args: readonly Predicate[] }
  | { readonly op: 'not'; readonly arg: Predicate }
  | { readonly op: 'eq'; readonly field: string; readonly value: unknown }
  | { readonly op: 'in' | 'notIn'; readonly field: string; readonly values: readonly unknown[] }
  | { readonly op: 'exists'; readonly field: string }
  | { readonly op: 'fieldsEqual' | 'fieldsNotEqual'; readonly left: string; readonly right: string };

interface RuleEntry {
  readonly id: string;
  readonly scope: string;
  readonly relationshipKind: string;
  readonly severity: string;
  readonly code: string;
  readonly message: string;
  readonly predicate?: Predicate;
  readonly native?: boolean;
}

interface PredicateRuleEntry extends RuleEntry {
  readonly predicate: Predicate;
}

export interface DmnRuleViolation {
  readonly id: string;
  readonly code: string;
  readonly severity: 'error' | 'warning';
  readonly message: string;
}

export interface DmnRelationshipValidationResult {
  readonly isValid: boolean;
  readonly violations: readonly DmnRuleViolation[];
}

const entries = (table as { readonly rules: readonly RuleEntry[] }).rules;

const liveRules = new Map<DmnRelationshipKind, readonly PredicateRuleEntry[]>();
const containerRules = entries.filter((entry): entry is PredicateRuleEntry =>
  entry.scope === 'liveContainer' && entry.native !== true && entry.predicate !== undefined);

function rulesFor(kind: DmnRelationshipKind): readonly PredicateRuleEntry[] {
  const cached = liveRules.get(kind);
  if (cached !== undefined) return cached;

  const resolved = entries.filter((entry): entry is PredicateRuleEntry =>
    entry.scope === 'live'
    && entry.native !== true
    && entry.predicate !== undefined
    && entry.relationshipKind === kind);
  liveRules.set(kind, resolved);
  return resolved;
}

/** Evaluates live DMN relationship predicates from the catalog also embedded by Core. */
export function validateDmnRelationship(
  kind: DmnRelationshipKind,
  source: DmnRelationshipEndpointKind,
  target: DmnRelationshipEndpointKind,
): DmnRelationshipValidationResult {
  const facts: Readonly<Record<string, unknown>> = {
    'relationship.kind': kind,
    'source.kind': source,
    'target.kind': target,
  };
  return validateRules(rulesFor(kind), facts);
}

/** Evaluates container predicates from the same shared catalog as managed placement. */
export function validateDmnContainer(facts: {
  readonly ambiguous: boolean;
  readonly inputInside: boolean;
  readonly collapsed: boolean;
  readonly invalidBounds: boolean;
}): DmnRelationshipValidationResult {
  return validateRules(containerRules, {
    'container.ambiguous': facts.ambiguous,
    'container.inputInside': facts.inputInside,
    'container.collapsed': facts.collapsed,
    'container.invalidBounds': facts.invalidBounds,
  });
}

function validateRules(rules: readonly PredicateRuleEntry[],
  facts: Readonly<Record<string, unknown>>): DmnRelationshipValidationResult {
  const violations: DmnRuleViolation[] = [];

  for (const entry of rules) {
    try {
      if (!evaluate(entry.predicate, facts)) continue;
      violations.push({
        id: entry.id,
        code: entry.code,
        severity: entry.severity === 'warning' ? 'warning' : 'error',
        message: entry.message,
      });
    } catch (error) {
      violations.push({
        id: entry.id,
        code: entry.code,
        severity: 'error',
        message: error instanceof Error
          ? `Rule '${entry.id}' could not be evaluated: ${error.message}`
          : `Rule '${entry.id}' could not be evaluated.`,
      });
    }
  }

  return {
    isValid: !violations.some((violation) => violation.severity === 'error'),
    violations,
  };
}

function evaluate(predicate: Predicate, facts: Readonly<Record<string, unknown>>): boolean {
  switch (predicate.op) {
    case 'and':
      requireArguments(predicate.args, predicate.op);
      return predicate.args.every((argument) => evaluate(argument, facts));
    case 'or':
      requireArguments(predicate.args, predicate.op);
      return predicate.args.some((argument) => evaluate(argument, facts));
    case 'not':
      return !evaluate(predicate.arg, facts);
    case 'eq':
      return same(facts[predicate.field], predicate.value);
    case 'in':
      return predicate.values.some((value) => same(facts[predicate.field], value));
    case 'notIn':
      return !predicate.values.some((value) => same(facts[predicate.field], value));
    case 'exists':
      return present(facts[predicate.field]);
    case 'fieldsEqual':
      return comparePair(facts[predicate.left], facts[predicate.right], true);
    case 'fieldsNotEqual':
      return comparePair(facts[predicate.left], facts[predicate.right], false);
  }
}

function requireArguments(args: readonly Predicate[], operation: string): void {
  if (args.length === 0) {
    throw new Error(`'${operation}' needs at least one argument.`);
  }
}

function comparePair(left: unknown, right: unknown, wantEqual: boolean): boolean {
  if (!present(left) || !present(right)) return false;
  return wantEqual ? same(left, right) : !same(left, right);
}

function present(value: unknown): boolean {
  return value !== null && value !== undefined;
}

function same(left: unknown, right: unknown): boolean {
  return (!present(left) && !present(right)) || left === right;
}
