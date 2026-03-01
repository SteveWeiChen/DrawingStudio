using DrawingStudio.Core.Models;
using DrawingStudio.Core.Models.Elements;
using DrawingStudio.Core.Services;

namespace DrawingStudio.Infrastructure.Services;

public class SnapService : ISnapService
{
    public SnapMode EnabledModes { get; set; } =
        SnapMode.Endpoint | SnapMode.Midpoint | SnapMode.Center | SnapMode.Grid;

    public double GridSpacing { get; set; } = 5.0; // mm
    public bool IsGridVisible { get; set; } = true;

    public SnapResult? FindSnap(Point2D cursor,
        IEnumerable<DrawingElement> elements, double tolerance)
    {
        SnapResult? best = null;
        double bestDist = tolerance;

        foreach (var elem in elements)
        {
            var candidates = GetSnapPoints(elem);
            foreach (var (pt, mode) in candidates)
            {
                if (!EnabledModes.HasFlag(mode)) continue;
                var dist = cursor.DistanceTo(pt);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = new SnapResult(pt, mode);
                }
            }
        }

        // 网格捕捉（优先级最低）
        if (best == null && EnabledModes.HasFlag(SnapMode.Grid))
        {
            var gridPt = SnapToGrid(cursor);
            if (cursor.DistanceTo(gridPt) <= tolerance)
                best = new SnapResult(gridPt, SnapMode.Grid);
        }

        return best;
    }

    private IEnumerable<(Point2D Point, SnapMode Mode)> GetSnapPoints(DrawingElement elem)
    {
        return elem switch
        {
            LineElement line =>
            [
                (line.Start, SnapMode.Endpoint),
                (line.End,   SnapMode.Endpoint),
                (line.Start.MidpointTo(line.End), SnapMode.Midpoint),
            ],
            CircleElement circle =>
            [
                (circle.Center, SnapMode.Center),
                (new Point2D(circle.Center.X + circle.Radius, circle.Center.Y), SnapMode.Endpoint),
                (new Point2D(circle.Center.X - circle.Radius, circle.Center.Y), SnapMode.Endpoint),
                (new Point2D(circle.Center.X, circle.Center.Y + circle.Radius), SnapMode.Endpoint),
                (new Point2D(circle.Center.X, circle.Center.Y - circle.Radius), SnapMode.Endpoint),
            ],
            ArcElement arc =>
            [
                (arc.Center, SnapMode.Center),
                (ArcEndpoint(arc, arc.StartAngle), SnapMode.Endpoint),
                (ArcEndpoint(arc, arc.EndAngle),   SnapMode.Endpoint),
            ],
            RectangleElement rect =>
            [
                (rect.TopLeft, SnapMode.Endpoint),
                (new Point2D(rect.TopLeft.X + rect.Width, rect.TopLeft.Y), SnapMode.Endpoint),
                (new Point2D(rect.TopLeft.X + rect.Width, rect.TopLeft.Y + rect.Height), SnapMode.Endpoint),
                (new Point2D(rect.TopLeft.X, rect.TopLeft.Y + rect.Height), SnapMode.Endpoint),
                (new Point2D(rect.TopLeft.X + rect.Width / 2, rect.TopLeft.Y + rect.Height / 2), SnapMode.Center),
            ],
            PolylineElement poly => poly.Points
                .Select((p, i) => (p, SnapMode.Endpoint))
                .Concat(Enumerable.Range(0, poly.Points.Count - 1)
                    .Select(i => (poly.Points[i].MidpointTo(poly.Points[i + 1]), SnapMode.Midpoint))),
            _ => []
        };
    }

    private static Point2D ArcEndpoint(ArcElement arc, double angleDeg)
    {
        var rad = angleDeg * Math.PI / 180;
        return new Point2D(
            arc.Center.X + arc.Radius * Math.Cos(rad),
            arc.Center.Y + arc.Radius * Math.Sin(rad));
    }

    private Point2D SnapToGrid(Point2D point) =>
        new(Math.Round(point.X / GridSpacing) * GridSpacing,
            Math.Round(point.Y / GridSpacing) * GridSpacing);
}
