namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Arrowheads on an association, in waypoint order.</summary>
public enum DmnDiagramAssociationDirection
{
    /// <summary>No arrowheads.</summary>
    None,
    /// <summary>An arrowhead at the last waypoint.</summary>
    One,
    /// <summary>Arrowheads at the first and last waypoints.</summary>
    Both,
}
