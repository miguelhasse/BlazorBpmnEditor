namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Machine-readable diagram projection diagnostics.</summary>
public enum DmnDiagramProjectionDiagnosticCode
{
    /// <summary>No diagram is available; semantic elements remain unplaced.</summary>
    NoDiagram,
    /// <summary>The requested diagram handle does not exist.</summary>
    DiagramNotFound,
    /// <summary>More than one diagram has the requested handle.</summary>
    AmbiguousDiagramHandle,
    /// <summary>An XML identifier occurs more than once.</summary>
    DuplicateIdentifier,
    /// <summary>A transient model handle occurs more than once.</summary>
    DuplicateHandle,
    /// <summary>Preserved XML could not be inspected for potentially conflicting identifiers.</summary>
    UninspectablePreservedContent,
    /// <summary>A source reference is missing.</summary>
    MissingReference,
    /// <summary>A source reference is malformed or is not a local fragment.</summary>
    InvalidReference,
    /// <summary>A QName refers to another model namespace.</summary>
    ForeignReference,
    /// <summary>A source reference could not be resolved.</summary>
    UnresolvedReference,
    /// <summary>An identifier has multiple possible owners.</summary>
    AmbiguousReference,
    /// <summary>A reference resolves to an unexpected kind of element.</summary>
    UnexpectedReferenceKind,
    /// <summary>The semantic requirement has multiple possible owners.</summary>
    AmbiguousRequirementOwner,
    /// <summary>A semantic element has no depiction in the active diagram.</summary>
    UnplacedElement,
    /// <summary>A shape has no bounds.</summary>
    MissingShapeBounds,
    /// <summary>Shape bounds are incomplete, non-finite, or not usable for rendering.</summary>
    InvalidShapeBounds,
    /// <summary>An edge has fewer than two waypoints.</summary>
    MissingEdgeWaypoints,
    /// <summary>A waypoint has a missing or non-finite coordinate.</summary>
    InvalidWaypoint,
    /// <summary>A supplied label has no bounds.</summary>
    MissingLabelBounds,
    /// <summary>Label bounds are incomplete, non-finite, or not usable for rendering.</summary>
    InvalidLabelBounds,
    /// <summary>A supplied decision-service divider is incomplete.</summary>
    InvalidDivider,
    /// <summary>An expanded decision service is known to require a missing divider.</summary>
    MissingRequiredDivider,
    /// <summary>An endpoint cannot be mapped to a shape in the active view.</summary>
    MissingEndpointShape,
    /// <summary>More than one shape could depict an endpoint.</summary>
    AmbiguousEndpoint,
    /// <summary>A supplied DI endpoint disagrees with the semantic endpoint.</summary>
    EndpointMismatch,
    /// <summary>An association direction is not a supported standard value.</summary>
    InvalidAssociationDirection,
    /// <summary>A diagram collection contains a null entry.</summary>
    InvalidDiagram,
    /// <summary>A diagram-element collection contains a null entry.</summary>
    InvalidDiagramElement,
}
