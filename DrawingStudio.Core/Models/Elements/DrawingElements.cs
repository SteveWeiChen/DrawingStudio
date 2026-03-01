namespace DrawingStudio.Core.Models.Elements;

// ── 直线 ────────────────────────────────────────────────────────────────────
public class LineElement : DrawingElement
{
    public Point2D Start { get; set; }
    public Point2D End   { get; set; }

    public override ElementType ElementType => ElementType.Line;

    public override Rect2D GetBounds() => Rect2D.FromPoints(Start, End);

    public override bool HitTest(Point2D point, double tolerance)
    {
        // 点到线段距离
        var dx = End.X - Start.X;
        var dy = End.Y - Start.Y;
        var len2 = dx * dx + dy * dy;
        if (len2 < 1e-10) return point.DistanceTo(Start) <= tolerance;

        var t = Math.Clamp(((point.X - Start.X) * dx + (point.Y - Start.Y) * dy) / len2, 0, 1);
        var proj = new Point2D(Start.X + t * dx, Start.Y + t * dy);
        return point.DistanceTo(proj) <= tolerance;
    }

    public override DrawingElement Clone() => new LineElement
    {
        Start = Start, End = End,
        LayerId = LayerId, Color = Color, LineWidth = LineWidth
    };
}

// ── 圆 ──────────────────────────────────────────────────────────────────────
public class CircleElement : DrawingElement
{
    public Point2D Center { get; set; }
    public double  Radius { get; set; }

    public override ElementType ElementType => ElementType.Circle;

    public override Rect2D GetBounds() =>
        new(Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);

    public override bool HitTest(Point2D point, double tolerance)
    {
        var dist = Math.Abs(point.DistanceTo(Center) - Radius);
        return dist <= tolerance;
    }

    public override DrawingElement Clone() => new CircleElement
    {
        Center = Center, Radius = Radius,
        LayerId = LayerId, Color = Color, LineWidth = LineWidth
    };
}

// ── 圆弧 ─────────────────────────────────────────────────────────────────────
public class ArcElement : DrawingElement
{
    public Point2D Center     { get; set; }
    public double  Radius     { get; set; }
    /// <summary>起始角度（度，0=右，逆时针）</summary>
    public double  StartAngle { get; set; }
    /// <summary>终止角度（度）</summary>
    public double  EndAngle   { get; set; }

    public override ElementType ElementType => ElementType.Arc;

    public override Rect2D GetBounds() =>
        new(Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);

    public override bool HitTest(Point2D point, double tolerance)
    {
        var dist = Math.Abs(point.DistanceTo(Center) - Radius);
        if (dist > tolerance) return false;

        var angle = Math.Atan2(point.Y - Center.Y, point.X - Center.X) * 180 / Math.PI;
        if (angle < 0) angle += 360;
        // 简化判断：角度在范围内
        var start = StartAngle % 360;
        var end   = EndAngle   % 360;
        return start <= end
            ? angle >= start && angle <= end
            : angle >= start || angle <= end;
    }

    public override DrawingElement Clone() => new ArcElement
    {
        Center = Center, Radius = Radius,
        StartAngle = StartAngle, EndAngle = EndAngle,
        LayerId = LayerId, Color = Color, LineWidth = LineWidth
    };
}

// ── 矩形 ─────────────────────────────────────────────────────────────────────
public class RectangleElement : DrawingElement
{
    public Point2D TopLeft     { get; set; }
    public double  Width       { get; set; }
    public double  Height      { get; set; }
    public bool    IsFilled    { get; set; } = false;
    public string? FillColor   { get; set; }

    public override ElementType ElementType => ElementType.Rectangle;

    public override Rect2D GetBounds() => new(TopLeft.X, TopLeft.Y, Width, Height);

    public override bool HitTest(Point2D point, double tolerance)
    {
        var bounds = GetBounds();
        if (IsFilled) return bounds.Contains(point);
        // 仅边框判断：到最近边的距离
        var dx = Math.Max(0, Math.Max(bounds.Left - point.X, point.X - bounds.Right));
        var dy = Math.Max(0, Math.Max(bounds.Top  - point.Y, point.Y - bounds.Bottom));
        return Math.Sqrt(dx * dx + dy * dy) <= tolerance;
    }

    public override DrawingElement Clone() => new RectangleElement
    {
        TopLeft = TopLeft, Width = Width, Height = Height,
        IsFilled = IsFilled, FillColor = FillColor,
        LayerId = LayerId, Color = Color, LineWidth = LineWidth
    };
}

// ── 多段线 ───────────────────────────────────────────────────────────────────
public class PolylineElement : DrawingElement
{
    public List<Point2D> Points  { get; set; } = new();
    public bool          IsClosed { get; set; } = false;

    public override ElementType ElementType => ElementType.Polyline;

    public override Rect2D GetBounds()
    {
        if (Points.Count == 0) return new Rect2D(0, 0, 0, 0);
        var minX = Points.Min(p => p.X);
        var minY = Points.Min(p => p.Y);
        var maxX = Points.Max(p => p.X);
        var maxY = Points.Max(p => p.Y);
        return new Rect2D(minX, minY, maxX - minX, maxY - minY);
    }

    public override bool HitTest(Point2D point, double tolerance)
    {
        for (int i = 0; i < Points.Count - 1; i++)
        {
            var seg = new LineElement { Start = Points[i], End = Points[i + 1] };
            if (seg.HitTest(point, tolerance)) return true;
        }
        if (IsClosed && Points.Count > 1)
        {
            var seg = new LineElement { Start = Points[^1], End = Points[0] };
            if (seg.HitTest(point, tolerance)) return true;
        }
        return false;
    }

    public override DrawingElement Clone() => new PolylineElement
    {
        Points = new List<Point2D>(Points), IsClosed = IsClosed,
        LayerId = LayerId, Color = Color, LineWidth = LineWidth
    };
}

// ── 文字 ─────────────────────────────────────────────────────────────────────
public class TextElement : DrawingElement
{
    public Point2D  Position   { get; set; }
    public string   Content    { get; set; } = string.Empty;
    public double   FontSize   { get; set; } = 3.5;  // mm
    public double   Rotation   { get; set; } = 0;    // 度
    public string   FontFamily { get; set; } = "Arial";

    public override ElementType ElementType => ElementType.Text;

    public override Rect2D GetBounds()
    {
        // 简化包围盒，精确包围盒需要渲染时测量
        var estimatedWidth = Content.Length * FontSize * 0.6;
        return new Rect2D(Position.X, Position.Y - FontSize, estimatedWidth, FontSize * 1.2);
    }

    public override bool HitTest(Point2D point, double tolerance)
        => GetBounds().Contains(point);

    public override DrawingElement Clone() => new TextElement
    {
        Position = Position, Content = Content,
        FontSize = FontSize, Rotation = Rotation, FontFamily = FontFamily,
        LayerId = LayerId, Color = Color, LineWidth = LineWidth
    };
}

// ── 线性标注 ──────────────────────────────────────────────────────────────────
public class LinearDimensionElement : DrawingElement
{
    /// <summary>第一个测量点</summary>
    public Point2D MeasurePoint1 { get; set; }
    /// <summary>第二个测量点</summary>
    public Point2D MeasurePoint2 { get; set; }
    /// <summary>标注线偏移距离（mm，正值=向上/向左偏移）</summary>
    public double  Offset        { get; set; } = 8;
    /// <summary>文字大小（mm）</summary>
    public double  TextSize      { get; set; } = 3.5;
    /// <summary>自定义标注文字（null=自动计算）</summary>
    public string? CustomText    { get; set; }

    public double MeasuredValue => MeasurePoint1.DistanceTo(MeasurePoint2);

    public string DisplayText => CustomText ?? $"{MeasuredValue:F2}";

    public override ElementType ElementType => ElementType.LinearDimension;

    public override Rect2D GetBounds()
    {
        var base2 = Rect2D.FromPoints(MeasurePoint1, MeasurePoint2);
        return new Rect2D(base2.X, base2.Y - Offset - TextSize * 2,
                          base2.Width, base2.Height + Offset + TextSize * 2);
    }

    public override bool HitTest(Point2D point, double tolerance)
        => GetBounds().Contains(point);

    public override DrawingElement Clone() => new LinearDimensionElement
    {
        MeasurePoint1 = MeasurePoint1, MeasurePoint2 = MeasurePoint2,
        Offset = Offset, TextSize = TextSize, CustomText = CustomText,
        LayerId = LayerId, Color = Color, LineWidth = LineWidth
    };
}
