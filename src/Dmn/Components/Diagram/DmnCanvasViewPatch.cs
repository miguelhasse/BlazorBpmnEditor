namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// A keyed difference between the view last sent to the canvas and the next one, so that an edit
/// crosses interop as the items it changed instead of the whole diagram.
/// </summary>
/// <remarks>
/// The canvas applies the patch only when its view revision equals <see cref="BaseRevision"/>;
/// otherwise it declines and the component falls back to a full update.
/// </remarks>
internal sealed record DmnCanvasViewPatch
{
    /// <summary>Changes above this share of the items are sent as a full view instead.</summary>
    private const double MaximumChangedShare = 0.5;

    public required int BaseRevision { get; init; }

    public required int Revision { get; init; }

    public string? DiagramId { get; init; }

    public string? Name { get; init; }

    public bool UseAlternativeInputDataShape { get; init; }

    public DmnDiagramBounds? Viewport { get; init; }

    /// <summary>Every shape key in order, or null when the order and membership are unchanged.</summary>
    public string[]? ShapeOrder { get; init; }

    /// <summary>Added or changed shapes.</summary>
    public required DmnDiagramShape[] Shapes { get; init; }

    /// <summary>Every edge key in order, or null when the order and membership are unchanged.</summary>
    public string[]? EdgeOrder { get; init; }

    /// <summary>Added or changed edges.</summary>
    public required DmnDiagramEdge[] Edges { get; init; }

    /// <summary>Returns a patch from <paramref name="previous"/> to <paramref name="next"/>, or null when a full view is smaller or required.</summary>
    public static DmnCanvasViewPatch? Create(DmnDiagramView previous, DmnDiagramView next, int baseRevision, int revision)
    {
        var shapes = Changed(previous.Shapes, next.Shapes, static shape => shape.Key, SameShape, out var shapeOrder);
        var edges = Changed(previous.Edges, next.Edges, static edge => edge.Key, SameEdge, out var edgeOrder);
        if (shapes is null || edges is null) return null;
        var total = next.Shapes.Length + next.Edges.Length;
        if (total > 0 && shapes.Length + edges.Length > total * MaximumChangedShare) return null;
        return new DmnCanvasViewPatch
        {
            BaseRevision = baseRevision,
            Revision = revision,
            DiagramId = next.DiagramId,
            Name = next.Name,
            UseAlternativeInputDataShape = next.UseAlternativeInputDataShape,
            Viewport = next.Viewport,
            ShapeOrder = shapeOrder,
            Shapes = shapes,
            EdgeOrder = edgeOrder,
            Edges = edges,
        };
    }

    private static T[]? Changed<T>(
        IReadOnlyList<T> previous,
        IReadOnlyList<T> next,
        Func<T, string> key,
        Func<T, T, bool> same,
        out string[]? order)
        where T : class
    {
        var known = new Dictionary<string, T>(previous.Count, StringComparer.Ordinal);
        foreach (var item in previous)
        {
            // Duplicate keys cannot be addressed by a keyed patch.
            if (!known.TryAdd(key(item), item)) { order = null; return null; }
        }

        var orderChanged = previous.Count != next.Count;
        var seen = new HashSet<string>(next.Count, StringComparer.Ordinal);
        var changed = new List<T>();
        for (var index = 0; index < next.Count; index++)
        {
            var item = next[index];
            var itemKey = key(item);
            if (!seen.Add(itemKey)) { order = null; return null; }
            if (!orderChanged && !string.Equals(key(previous[index]), itemKey, StringComparison.Ordinal)) orderChanged = true;
            if (!known.TryGetValue(itemKey, out var before) || !same(before, item)) changed.Add(item);
        }

        order = orderChanged ? next.Select(key).ToArray() : null;
        return [.. changed];
    }

    private static bool SameShape(DmnDiagramShape left, DmnDiagramShape right) =>
        ReferenceEquals(left, right)
        || (left.DecisionServiceDividerWaypoints.AsSpan().SequenceEqual(right.DecisionServiceDividerWaypoints.AsSpan())
            && left.OutputDecisionKeys.AsSpan().SequenceEqual(right.OutputDecisionKeys.AsSpan())
            && left.InternalDecisionKeys.AsSpan().SequenceEqual(right.InternalDecisionKeys.AsSpan())
            && left == right with
            {
                DecisionServiceDividerWaypoints = left.DecisionServiceDividerWaypoints,
                OutputDecisionKeys = left.OutputDecisionKeys,
                InternalDecisionKeys = left.InternalDecisionKeys,
            });

    private static bool SameEdge(DmnDiagramEdge left, DmnDiagramEdge right) =>
        ReferenceEquals(left, right)
        || (left.Waypoints.AsSpan().SequenceEqual(right.Waypoints.AsSpan())
            && left == right with { Waypoints = left.Waypoints });
}
