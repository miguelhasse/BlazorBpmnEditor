namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Explicit waypoints a move or resize gesture gives an incident edge, so its ends stay on the shape outlines.</summary>
/// <param name="Key">The edge depiction key.</param>
/// <param name="Points">Every waypoint of the edge, each carrying the index of the waypoint it replaces.</param>
public sealed record DmnCanvasEdgeEdit(string Key, DmnCanvasPoint[] Points);
