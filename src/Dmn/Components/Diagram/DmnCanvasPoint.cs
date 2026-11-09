namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>An edited point, optionally retaining an existing waypoint's source identity.</summary>
public sealed record DmnCanvasPoint(double X, double Y, int? OriginalIndex = null);
