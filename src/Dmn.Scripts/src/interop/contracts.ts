/**
 * The JSON shapes exchanged with `DmnJointDiagram`. Field names follow System.Text.Json's web
 * defaults (camelCase), and enum values arrive as their numeric C# values.
 */

export interface Bounds {
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
}

export interface Point {
  readonly x: number;
  readonly y: number;
}

/** `DmnDiagramShapeKind`. */
export const ShapeKind = {
  Unknown: 0,
  Decision: 1,
  InputData: 2,
  BusinessKnowledgeModel: 3,
  KnowledgeSource: 4,
  DecisionService: 5,
  TextAnnotation: 6,
} as const;

/** `DmnDiagramEdgeKind`. */
export const EdgeKind = {
  Unknown: 0,
  InformationRequirement: 1,
  KnowledgeRequirement: 2,
  AuthorityRequirement: 3,
  Association: 4,
} as const;

/** `DmnDiagramDecisionLogicKind`. */
export const LogicKind = {
  None: 0,
  DecisionTable: 1,
  LiteralExpression: 2,
  Other: 3,
} as const;

export interface DiagramShape {
  readonly key: string;
  readonly kind: number;
  readonly shapeId?: string | null;
  readonly semanticId?: string | null;
  readonly name?: string | null;
  readonly label?: string | null;
  readonly bounds?: Bounds | null;
  readonly labelBounds?: Bounds | null;
  readonly isSelected?: boolean;
  readonly isListedInputData?: boolean | null;
  readonly isCollapsed?: boolean | null;
  readonly outputDecisionKeys?: readonly string[];
  readonly internalDecisionKeys?: readonly string[];
  readonly decisionServiceDividerWaypoints?: readonly Point[] | null;
  readonly logicKind?: number;
}

export interface DiagramEdge {
  readonly key: string;
  readonly kind: number;
  readonly edgeId?: string | null;
  readonly semanticId?: string | null;
  readonly sourceShapeKey?: string | null;
  readonly targetShapeKey?: string | null;
  readonly name?: string | null;
  readonly label?: string | null;
  readonly labelBounds?: Bounds | null;
  readonly isSelected?: boolean;
  readonly associationDirection?: number;
  readonly waypoints?: readonly Point[] | null;
}

export interface DiagramView {
  readonly name?: string | null;
  readonly useAlternativeInputDataShape?: boolean;
  readonly viewport?: Bounds | null;
  readonly shapes?: readonly DiagramShape[] | null;
  readonly edges?: readonly DiagramEdge[] | null;
}

/** A keyed difference against the view at `baseRevision`; order arrays are null when unchanged. */
export interface DiagramViewPatch {
  readonly baseRevision: number;
  readonly revision: number;
  readonly name?: string | null;
  readonly useAlternativeInputDataShape?: boolean;
  readonly viewport?: Bounds | null;
  readonly shapeOrder?: readonly string[] | null;
  readonly shapes: readonly DiagramShape[];
  readonly edgeOrder?: readonly string[] | null;
  readonly edges: readonly DiagramEdge[];
}

/** An opaque `DmnSessionGuard`; only the fields the canvas compares are typed. */
export interface Guard {
  readonly sourceIdentity?: unknown;
  readonly generation?: unknown;
  readonly revision?: unknown;
  readonly sourceRevision?: unknown;
  readonly stateVersion?: unknown;
}

/** Full-editor options. Absent options mount the navigation-only canvas. */
export interface CanvasOptions {
  readonly diagramKey: string;
  readonly armedTool: number | null;
  readonly selectedKeys: readonly string[];
  readonly strings?: Readonly<Record<string, string>>;
  /** Whether the host listens for drill-down requests. */
  readonly drillDown?: boolean;
  /** Whether a stencil drag over the canvas shows the drop-region overlay; absent means on. */
  readonly highlightDropTarget?: boolean;
  /** Reports placement and append choices to the host's Blazor toolbar. */
  readonly contextualActions?: boolean;
  /** 0: standalone native menu, 1: host-rendered menu, 2: explicitly suppressed. */
  readonly contextMenu?: number;
  readonly editing?: EditingOptions;
}

/** Transient toolbar placement relative to the diagram surface, in CSS pixels. */
export interface ContextualActionsState extends Bounds {
  readonly key: string;
  readonly appendKinds: readonly number[];
  readonly guard: Guard;
}

export interface ContextMenuState {
  readonly key: string | null;
  readonly x: number;
  readonly y: number;
  readonly commands: readonly { readonly command: string; readonly label: string; readonly disabled: boolean }[];
  readonly guard: Guard;
}

export interface EditingOptions {
  readonly gridSize: number;
  readonly snapEnabled: boolean;
  readonly preventCollisions: boolean;
  readonly collisionClearance: number;
  readonly highlightDropTarget: boolean;
  readonly keyboard: KeyboardOptions;
}

export interface KeyboardOptions {
  readonly enabled: boolean;
  readonly bindings: readonly { readonly command: string; readonly key: string; readonly primary?: boolean; readonly shift?: boolean }[];
  readonly moveStep: number;
  readonly panStep: number;
}

export interface CanvasEditPoint {
  readonly x: number;
  readonly y: number;
  readonly originalIndex?: number;
}

/** `DmnCanvasEdgeEdit`: the full waypoint list of an incident edge a gesture changed. */
export interface CanvasEdgeEdit {
  readonly key: string;
  readonly points: readonly CanvasEditPoint[];
}

/** `DmnCanvasEdit`: one atomic, guarded document request. */
export interface CanvasEdit {
  readonly kind: string;
  readonly keys?: readonly string[];
  readonly source?: string;
  readonly target?: string;
  readonly nodeKind?: number;
  readonly relationshipKind?: number;
  readonly x?: number;
  readonly y?: number;
  readonly width?: number;
  readonly height?: number;
  readonly points?: readonly CanvasEditPoint[];
  readonly text?: string;
  readonly edges?: readonly CanvasEdgeEdit[];
}

/** `DmnLabelEditRequest`: where and how the inline label editor opens, in client pixels. */
export interface LabelEditRequest {
  readonly key: string;
  /** 0 for a shape, 1 for an edge. */
  readonly elementKind: 0 | 1;
  readonly text: string;
  readonly left: number;
  readonly top: number;
  readonly width: number;
  readonly height: number;
  /** Unscaled font size in diagram units. */
  readonly fontSize: number;
  /** Unscaled line height in diagram units. */
  readonly lineHeight: number;
  readonly scale: number;
  readonly textAlign: 'left' | 'center';
}

/** The `DotNetObjectReference<DmnJointDiagramEventBridge>` surface. */
export interface DotNetReference {
  invokeMethodAsync(method: string, ...args: unknown[]): Promise<unknown>;
}

/** Viewport commands Blazor can execute through `executeDmnViewportCommand`. */
export type ViewportCommand = 'zoomIn' | 'zoomOut' | 'reset' | 'fitToContent';
