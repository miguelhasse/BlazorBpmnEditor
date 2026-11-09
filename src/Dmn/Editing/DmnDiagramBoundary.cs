namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DmnDiagramBoundary
{
    // Keep the outlines and curve sampling aligned with shapes/geometry.ts and routing/boundary.ts.
    internal static DmnDiagramPoint Point(DmnDiagramShape shape, DmnDiagramPoint toward, bool alternativeInput = false)
    {
        var bounds = shape.Bounds!.Value;
        var center = new DmnDiagramPoint(bounds.Width / 2, bounds.Height / 2);
        var direction = new DmnDiagramPoint(toward.X - bounds.X - center.X, toward.Y - bounds.Y - center.Y);
        if (Math.Abs(direction.X) + Math.Abs(direction.Y) < 1e-6) direction = new(0, 1);
        var outline = Outline(shape.Kind, bounds.Width, bounds.Height, alternativeInput);
        var distance = 0d;
        var hit = center;
        for (var index = 0; index < outline.Count; index++)
        {
            var start = outline[index];
            var end = outline[(index + 1) % outline.Count];
            var segment = new DmnDiagramPoint(end.X - start.X, end.Y - start.Y);
            var denominator = Cross(direction, segment);
            if (Math.Abs(denominator) < 1e-12) continue;
            var offset = new DmnDiagramPoint(start.X - center.X, start.Y - center.Y);
            var alongRay = Cross(offset, segment) / denominator;
            var alongSegment = Cross(offset, direction) / denominator;
            if (alongRay < 0 || alongSegment < -1e-9 || alongSegment > 1 + 1e-9 || alongRay < distance) continue;
            distance = alongRay;
            hit = new(center.X + direction.X * alongRay, center.Y + direction.Y * alongRay);
        }

        return new(Math.Round(hit.X + bounds.X, 2, MidpointRounding.AwayFromZero),
            Math.Round(hit.Y + bounds.Y, 2, MidpointRounding.AwayFromZero));
    }

    private static double Cross(DmnDiagramPoint first, DmnDiagramPoint second) =>
        first.X * second.Y - first.Y * second.X;

    private static List<DmnDiagramPoint> Outline(DmnDiagramShapeKind kind, double width, double height, bool alternativeInput)
    {
        if (kind == DmnDiagramShapeKind.InputData)
        {
            if (alternativeInput)
            {
                var fold = Math.Min(width, height) * 0.2;
                return [new(0, 0), new(width - fold, 0), new(width, fold), new(width, height), new(0, height)];
            }

            var radius = Math.Min(width, height) / 2;
            var points = new List<DmnDiagramPoint> { new(radius, 0), new(width - radius, 0) };
            for (var step = 1; step <= 16; step++)
            {
                var angle = -Math.PI / 2 + Math.PI * step / 16;
                points.Add(new(width - radius + radius * Math.Cos(angle), height / 2 + height / 2 * Math.Sin(angle)));
            }

            points.Add(new(radius, height));
            for (var step = 1; step <= 16; step++)
            {
                var angle = Math.PI / 2 + Math.PI * step / 16;
                points.Add(new(radius + radius * Math.Cos(angle), height / 2 + height / 2 * Math.Sin(angle)));
            }

            return points;
        }

        if (kind == DmnDiagramShapeKind.BusinessKnowledgeModel)
        {
            var insetX = Math.Min(width * 0.11, 15);
            var insetY = Math.Min(height * 0.3, 15);
            return [new(0, insetY), new(insetX, 0), new(width, 0), new(width, height - insetY), new(width - insetX, height), new(0, height)];
        }

        if (kind == DmnDiagramShapeKind.KnowledgeSource)
        {
            var points = new List<DmnDiagramPoint> { new(0, 0), new(width, 0), new(width, height * 0.88) };
            AddCubic(points, new(width, height * 0.88), new(width * 0.8, height * 0.7),
                new(width * 0.68, height * 0.82), new(width * 0.5, height * 0.88));
            AddCubic(points, new(width * 0.5, height * 0.88), new(width * 0.3, height * 0.94),
                new(width * 0.15, height), new(0, height * 0.88));
            return points;
        }

        return [new(0, 0), new(width, 0), new(width, height), new(0, height)];
    }

    private static void AddCubic(List<DmnDiagramPoint> points, DmnDiagramPoint from,
        DmnDiagramPoint first, DmnDiagramPoint second, DmnDiagramPoint to)
    {
        for (var step = 1; step <= 16; step++)
        {
            var time = step / 16d;
            var inverse = 1 - time;
            points.Add(new(
                inverse * inverse * inverse * from.X + 3 * inverse * inverse * time * first.X
                    + 3 * inverse * time * time * second.X + time * time * time * to.X,
                inverse * inverse * inverse * from.Y + 3 * inverse * inverse * time * first.Y
                    + 3 * inverse * time * time * second.Y + time * time * time * to.Y));
        }
    }
}
