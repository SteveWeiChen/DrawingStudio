using DrawingStudio.Core.Models;
using DrawingStudio.Core.Models.Elements;
using DrawingStudio.Core.Services;

namespace DrawingStudio.Infrastructure.Services;

public class SnapService : ISnapService
{
    public SnapMode EnabledModes { get; set; } =
        SnapMode.Endpoint | SnapMode.Midpoint | SnapMode.Center |
        SnapMode.Perpendicular | SnapMode.Grid;

    public double GridSpacing { get; set; } = 5.0;
    public bool IsGridVisible { get; set; } = true;

    public SnapResult? FindSnap(Point2D cursor, IEnumerable<DrawingElement> elements,
        double tolerance, Point2D? fromPoint = null)
    {
        SnapResult? best     = null;
        double      bestDist = tolerance;

        foreach (var elem in elements)
        {
            // ── 端点 / 中点 / 圆心 ────────────────────────────────────────
            foreach (var (pt, mode) in GetGeometricSnapPoints(elem))
            {
                if (!EnabledModes.HasFlag(mode)) continue;
                var d = cursor.DistanceTo(pt);
                if (d < bestDist) { bestDist = d; best = new SnapResult(pt, mode); }
            }

            // ── 垂足捕捉 ──────────────────────────────────────────────────
            if (fromPoint.HasValue && EnabledModes.HasFlag(SnapMode.Perpendicular))
            {
                foreach (var foot in GetPerpendicularPoints(elem, fromPoint.Value))
                {
                    var d = cursor.DistanceTo(foot);
                    if (d < bestDist) { bestDist = d; best = new SnapResult(foot, SnapMode.Perpendicular); }
                }
            }
        }

        // ── 网格（优先级最低）─────────────────────────────────────────────
        if (best == null && EnabledModes.HasFlag(SnapMode.Grid))
        {
            var gridPt = SnapToGrid(cursor);
            if (cursor.DistanceTo(gridPt) <= tolerance)
                best = new SnapResult(gridPt, SnapMode.Grid);
        }

        return best;
    }

    // ── 几何捕捉点（端点/中点/圆心）──────────────────────────────────────────

    private static IEnumerable<(Point2D Point, SnapMode Mode)> GetGeometricSnapPoints(
        DrawingElement elem) => elem switch
    {
        LineElement line =>
        [
            (line.Start,                           SnapMode.Endpoint),
            (line.End,                             SnapMode.Endpoint),
            (line.Start.MidpointTo(line.End),      SnapMode.Midpoint),
        ],
        CircleElement c =>
        [
            (c.Center, SnapMode.Center),
            (new Point2D(c.Center.X + c.Radius, c.Center.Y), SnapMode.Endpoint),
            (new Point2D(c.Center.X - c.Radius, c.Center.Y), SnapMode.Endpoint),
            (new Point2D(c.Center.X, c.Center.Y + c.Radius), SnapMode.Endpoint),
            (new Point2D(c.Center.X, c.Center.Y - c.Radius), SnapMode.Endpoint),
        ],
        ArcElement arc =>
        [
            (arc.Center,                             SnapMode.Center),
            (ArcPoint(arc, arc.StartAngle),          SnapMode.Endpoint),
            (ArcPoint(arc, arc.EndAngle),            SnapMode.Endpoint),
        ],
        RectangleElement r =>
        [
            (r.TopLeft,                                             SnapMode.Endpoint),
            (new Point2D(r.TopLeft.X + r.Width, r.TopLeft.Y),      SnapMode.Endpoint),
            (new Point2D(r.TopLeft.X + r.Width, r.TopLeft.Y + r.Height), SnapMode.Endpoint),
            (new Point2D(r.TopLeft.X,            r.TopLeft.Y + r.Height), SnapMode.Endpoint),
            // edge midpoints
            (new Point2D(r.TopLeft.X + r.Width / 2, r.TopLeft.Y),              SnapMode.Midpoint),
            (new Point2D(r.TopLeft.X + r.Width,      r.TopLeft.Y + r.Height / 2), SnapMode.Midpoint),
            (new Point2D(r.TopLeft.X + r.Width / 2, r.TopLeft.Y + r.Height),   SnapMode.Midpoint),
            (new Point2D(r.TopLeft.X,                r.TopLeft.Y + r.Height / 2), SnapMode.Midpoint),
        ],
        PolylineElement poly =>
            poly.Points.Select((p, _) => (p, SnapMode.Endpoint))
                .Concat(Enumerable.Range(0, poly.Points.Count - 1)
                    .Select(i => (poly.Points[i].MidpointTo(poly.Points[i + 1]), SnapMode.Midpoint))),
        _ => []
    };

    // ── 垂足捕捉 ──────────────────────────────────────────────────────────────

    /// <summary>
    /// 返回从 fromPoint 到 elem 各线段的垂足点（只要在容差内就会被主函数筛选）。
    /// 使用无限延长线，不限于线段范围内。
    /// </summary>
    private static IEnumerable<Point2D> GetPerpendicularPoints(
        DrawingElement elem, Point2D fromPoint)
    {
        var segments = GetSegments(elem);
        foreach (var (s, e) in segments)
        {
            var foot = ProjectPointToLine(fromPoint, s, e);
            if (foot.HasValue) yield return foot.Value;
        }
    }

    private static IEnumerable<(Point2D S, Point2D E)> GetSegments(DrawingElement elem)
    {
        switch (elem)
        {
            case LineElement l:
                yield return (l.Start, l.End);
                break;
            case RectangleElement r:
                var tl = r.TopLeft;
                var tr = new Point2D(tl.X + r.Width, tl.Y);
                var br = new Point2D(tl.X + r.Width, tl.Y + r.Height);
                var bl = new Point2D(tl.X,            tl.Y + r.Height);
                yield return (tl, tr); yield return (tr, br);
                yield return (br, bl); yield return (bl, tl);
                break;
            case PolylineElement poly:
                for (int i = 0; i < poly.Points.Count - 1; i++)
                    yield return (poly.Points[i], poly.Points[i + 1]);
                if (poly.IsClosed && poly.Points.Count > 1)
                    yield return (poly.Points[^1], poly.Points[0]);
                break;
        }
    }

    /// <summary>
    /// 将 point 投影到过 segStart→segEnd 的无限直线，返回垂足。
    /// 若线段长度接近 0 则返回 null。
    /// </summary>
    private static Point2D? ProjectPointToLine(Point2D point, Point2D segStart, Point2D segEnd)
    {
        var dx = segEnd.X - segStart.X;
        var dy = segEnd.Y - segStart.Y;
        var len2 = dx * dx + dy * dy;
        if (len2 < 1e-10) return null;

        var t = ((point.X - segStart.X) * dx + (point.Y - segStart.Y) * dy) / len2;
        return new Point2D(segStart.X + t * dx, segStart.Y + t * dy);
    }

    // ── 辅助 ─────────────────────────────────────────────────────────────────

    private static Point2D ArcPoint(ArcElement arc, double angleDeg)
    {
        var rad = angleDeg * Math.PI / 180;
        return new Point2D(
            arc.Center.X + arc.Radius * Math.Cos(rad),
            arc.Center.Y + arc.Radius * Math.Sin(rad));
    }

    private Point2D SnapToGrid(Point2D p) =>
        new(Math.Round(p.X / GridSpacing) * GridSpacing,
            Math.Round(p.Y / GridSpacing) * GridSpacing);
}
