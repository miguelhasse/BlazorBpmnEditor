using System.Collections.Immutable;
using System.Globalization;

namespace Hasseware.AspNetCore.Components.Dmn;

internal static class DmnDiagramGeometry
{
    public static bool HasBounds(DmnDiagramBounds? bounds) =>
        bounds is { } value
        && double.IsFinite(value.X)
        && double.IsFinite(value.Y)
        && double.IsFinite(value.Width)
        && double.IsFinite(value.Height)
        && value.Width >= 0
        && value.Height >= 0
        && double.IsFinite(value.X + value.Width)
        && double.IsFinite(value.Y + value.Height);

    public static bool HasWaypoints(ImmutableArray<DmnDiagramPoint> points) =>
        !points.IsDefaultOrEmpty
        && points.Length >= 2
        && points.All(point => double.IsFinite(point.X) && double.IsFinite(point.Y));

    public static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    public static string Points(ImmutableArray<DmnDiagramPoint> points) =>
        string.Join(" ", points.Select(point => $"{Number(point.X)},{Number(point.Y)}"));

    public static string ViewBox(DmnDiagramBounds bounds) =>
        $"{Number(bounds.X)} {Number(bounds.Y)} {Number(bounds.Width)} {Number(bounds.Height)}";

    public static string BusinessKnowledgeModel(DmnDiagramBounds bounds)
    {
        var left = bounds.X;
        var top = bounds.Y;
        var right = left + bounds.Width;
        var bottom = top + bounds.Height;
        var insetX = bounds.Width * 0.11;
        var insetY = bounds.Height * 0.3;

        return $"M {Number(left)} {Number(top + insetY)} "
            + $"L {Number(left + insetX)} {Number(top)} "
            + $"L {Number(right)} {Number(top)} "
            + $"L {Number(right)} {Number(bottom - insetY)} "
            + $"L {Number(right - insetX)} {Number(bottom)} "
            + $"L {Number(left)} {Number(bottom)} Z";
    }

    public static string KnowledgeSource(DmnDiagramBounds bounds)
    {
        var left = bounds.X;
        var top = bounds.Y;
        var width = bounds.Width;
        var height = bounds.Height;
        var right = left + width;

        return $"M {Number(left)} {Number(top)} "
            + $"H {Number(right)} V {Number(top + (height * 0.88))} "
            + $"C {Number(left + (width * 0.8))} {Number(top + (height * 0.7))} "
            + $"{Number(left + (width * 0.68))} {Number(top + (height * 0.82))} "
            + $"{Number(left + (width * 0.5))} {Number(top + (height * 0.88))} "
            + $"C {Number(left + (width * 0.3))} {Number(top + (height * 0.94))} "
            + $"{Number(left + (width * 0.15))} {Number(top + height)} "
            + $"{Number(left)} {Number(top + (height * 0.88))} Z";
    }

    public static string TextAnnotation(DmnDiagramBounds bounds)
    {
        var left = bounds.X;
        var top = bounds.Y;
        var cap = Math.Min(10, bounds.Width);
        var bottom = top + bounds.Height;

        return $"M {Number(left + cap)} {Number(top)} H {Number(left)} "
            + $"V {Number(bottom)} H {Number(left + cap)}";
    }

    public static string AlternativeInputData(DmnDiagramBounds bounds)
    {
        var left = bounds.X;
        var top = bounds.Y;
        var right = left + bounds.Width;
        var bottom = top + bounds.Height;
        var fold = Math.Min(bounds.Width, bounds.Height) * 0.2;

        return $"M {Number(left)} {Number(top)} H {Number(right - fold)} "
            + $"L {Number(right)} {Number(top + fold)} V {Number(bottom)} "
            + $"H {Number(left)} Z M {Number(right - fold)} {Number(top)} "
            + $"V {Number(top + fold)} H {Number(right)}";
    }

    public static string AlternativeInputArrow(DmnDiagramBounds bounds)
    {
        var left = bounds.X + (bounds.Width * 0.08);
        var top = bounds.Y + (bounds.Height * 0.08);
        var width = bounds.Width * 0.2;
        var height = bounds.Height * 0.16;

        return $"M {Number(left)} {Number(top + (height * 0.3))} "
            + $"H {Number(left + (width * 0.55))} V {Number(top)} "
            + $"L {Number(left + width)} {Number(top + (height * 0.5))} "
            + $"L {Number(left + (width * 0.55))} {Number(top + height)} "
            + $"V {Number(top + (height * 0.7))} H {Number(left)} Z";
    }

    public static DmnDiagramBounds? AutomaticViewport(
        IReadOnlyList<DmnDiagramShape> shapes,
        IReadOnlyList<DmnDiagramEdge> edges)
    {
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;

        void Include(double x, double y)
        {
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }

        void IncludeBounds(DmnDiagramBounds bounds)
        {
            Include(bounds.X, bounds.Y);
            Include(bounds.X + bounds.Width, bounds.Y + bounds.Height);
        }

        foreach (var shape in shapes)
        {
            IncludeBounds(shape.Bounds!.Value);
            if (HasBounds(shape.LabelBounds))
            {
                IncludeBounds(shape.LabelBounds!.Value);
            }

            if (shape.Kind == DmnDiagramShapeKind.DecisionService && shape.IsCollapsed != true
                && HasWaypoints(shape.DecisionServiceDividerWaypoints))
            {
                foreach (var point in shape.DecisionServiceDividerWaypoints)
                {
                    Include(point.X, point.Y);
                }
            }
        }

        foreach (var edge in edges)
        {
            foreach (var point in edge.Waypoints)
            {
                Include(point.X, point.Y);
            }

            if (HasBounds(edge.LabelBounds))
            {
                IncludeBounds(edge.LabelBounds!.Value);
            }
        }

        if (double.IsPositiveInfinity(minX))
        {
            return null;
        }

        var width = maxX - minX;
        var height = maxY - minY;
        if (!double.IsFinite(width) || !double.IsFinite(height))
        {
            throw new ArgumentOutOfRangeException(
                nameof(shapes),
                "The diagram extent exceeds the SVG numeric range. Supply a display viewport.");
        }

        // Padding frames the supplied geometry; it never becomes diagram geometry.
        const double padding = 8;
        var paddedX = minX - padding;
        var paddedY = minY - padding;
        var paddedWidth = Math.Max(width, 1) + (2 * padding);
        var paddedHeight = Math.Max(height, 1) + (2 * padding);
        var viewport = new DmnDiagramBounds(paddedX, paddedY, paddedWidth, paddedHeight);
        if (!HasBounds(viewport))
        {
            return new DmnDiagramBounds(minX, minY, Math.Max(width, 1), Math.Max(height, 1));
        }

        return viewport;
    }
}
