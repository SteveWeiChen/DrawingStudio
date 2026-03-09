using DrawingStudio.Core.Models;
using DrawingStudio.Core.Models.Elements;

namespace DrawingStudio.Core.Commands;

// ── 命令接口 ─────────────────────────────────────────────────────────────────

public interface IDrawingCommand
{
    string Description { get; }
    void Execute(DrawingDocument document);
    void Undo(DrawingDocument document);
}

// ── 几何辅助（获取/设置控制点，供移动/拉伸使用）─────────────────────────────

public static class ElementGeometry
{
    /// <summary>返回图元的可拖动控制点列表（图纸坐标）</summary>
    public static List<Point2D> GetControlPoints(DrawingElement elem) => elem switch
    {
        LineElement l => new List<Point2D> { l.Start, l.End },
        CircleElement c => new List<Point2D> { c.Center },
        ArcElement a => new List<Point2D> { a.Center },
        RectangleElement r => new List<Point2D>
        {
            r.TopLeft,
            new(r.TopLeft.X + r.Width,  r.TopLeft.Y),
            new(r.TopLeft.X + r.Width,  r.TopLeft.Y + r.Height),
            new(r.TopLeft.X,            r.TopLeft.Y + r.Height),
        },
        PolylineElement p => new List<Point2D>(p.Points),
        _ => new List<Point2D>()
    };

    /// <summary>设置图元的第 idx 个控制点</summary>
    public static void SetControlPoint(DrawingElement elem, int idx, Point2D newPt)
    {
        switch (elem)
        {
            case LineElement line:
                if (idx == 0) line.Start = newPt; else line.End = newPt;
                break;

            case CircleElement circle:
                circle.Center = newPt;
                break;

            case ArcElement arc:
                arc.Center = newPt;
                break;

            case RectangleElement rect:
                double origRight  = rect.TopLeft.X + rect.Width;
                double origBottom = rect.TopLeft.Y + rect.Height;
                switch (idx)
                {
                    case 0: // TopLeft
                        rect.Width   = Math.Max(origRight  - newPt.X, 0.1);
                        rect.Height  = Math.Max(origBottom - newPt.Y, 0.1);
                        rect.TopLeft = newPt;
                        break;
                    case 1: // TopRight
                        rect.Width   = Math.Max(newPt.X - rect.TopLeft.X, 0.1);
                        rect.Height  = Math.Max(origBottom - newPt.Y, 0.1);
                        rect.TopLeft = new Point2D(rect.TopLeft.X, newPt.Y);
                        break;
                    case 2: // BottomRight
                        rect.Width  = Math.Max(newPt.X - rect.TopLeft.X, 0.1);
                        rect.Height = Math.Max(newPt.Y - rect.TopLeft.Y, 0.1);
                        break;
                    case 3: // BottomLeft
                        rect.Width   = Math.Max(origRight - newPt.X, 0.1);
                        rect.Height  = Math.Max(newPt.Y - rect.TopLeft.Y, 0.1);
                        rect.TopLeft = new Point2D(newPt.X, rect.TopLeft.Y);
                        break;
                }
                break;

            case PolylineElement poly:
                if (idx >= 0 && idx < poly.Points.Count)
                    poly.Points[idx] = newPt;
                break;
        }
    }

    /// <summary>将 clone 的几何数据复制回 target（用于撤销/重做时恢复）</summary>
    public static void RestoreGeometry(DrawingElement target, DrawingElement clone)
    {
        switch (target, clone)
        {
            case (LineElement t, LineElement c):
                t.Start = c.Start; t.End = c.End; break;
            case (CircleElement t, CircleElement c):
                t.Center = c.Center; t.Radius = c.Radius; break;
            case (ArcElement t, ArcElement c):
                t.Center = c.Center; t.Radius = c.Radius;
                t.StartAngle = c.StartAngle; t.EndAngle = c.EndAngle; break;
            case (RectangleElement t, RectangleElement c):
                t.TopLeft = c.TopLeft; t.Width = c.Width; t.Height = c.Height; break;
            case (PolylineElement t, PolylineElement c):
                t.Points = new List<Point2D>(c.Points); break;
            case (TextElement t, TextElement c):
                t.Position = c.Position; break;
            case (LinearDimensionElement t, LinearDimensionElement c):
                t.MeasurePoint1 = c.MeasurePoint1; t.MeasurePoint2 = c.MeasurePoint2; break;
        }
    }
}

// ── 添加图元 ─────────────────────────────────────────────────────────────────

public class AddElementCommand : IDrawingCommand
{
    private readonly DrawingElement _element;
    public AddElementCommand(DrawingElement element) => _element = element;
    public string Description => $"添加 {_element.ElementType}";
    public void Execute(DrawingDocument document) => document.AddElement(_element);
    public void Undo(DrawingDocument document)   => document.RemoveElement(_element);
}

// ── 删除图元（支持批量）──────────────────────────────────────────────────────

public class DeleteElementsCommand : IDrawingCommand
{
    private readonly List<DrawingElement> _elements;
    public DeleteElementsCommand(IEnumerable<DrawingElement> elements)
        => _elements = elements.ToList();
    public string Description => $"删除 {_elements.Count} 个图元";
    public void Execute(DrawingDocument document) => document.RemoveElements(_elements);
    public void Undo(DrawingDocument document)
    {
        foreach (var e in _elements) document.AddElement(e);
    }
}

// ── 移动图元（支持批量）──────────────────────────────────────────────────────

public class MoveElementsCommand : IDrawingCommand
{
    private readonly List<DrawingElement> _elements;
    private readonly double _deltaX, _deltaY;

    public MoveElementsCommand(IEnumerable<DrawingElement> elements, double dx, double dy)
    {
        _elements = elements.ToList();
        _deltaX = dx; _deltaY = dy;
    }

    public string Description => $"移动 {_elements.Count} 个图元";
    public void Execute(DrawingDocument _) => Apply(_deltaX,  _deltaY);
    public void Undo(DrawingDocument _)    => Apply(-_deltaX, -_deltaY);

    private void Apply(double dx, double dy)
    {
        var offset = new Point2D(dx, dy);
        foreach (var elem in _elements) MoveOne(elem, offset);
    }

    private static void MoveOne(DrawingElement elem, Point2D d)
    {
        switch (elem)
        {
            case LineElement l:       l.Start = l.Start + d; l.End = l.End + d; break;
            case CircleElement c:     c.Center = c.Center + d; break;
            case ArcElement a:        a.Center = a.Center + d; break;
            case RectangleElement r:  r.TopLeft = r.TopLeft + d; break;
            case PolylineElement p:   p.Points = p.Points.Select(pt => pt + d).ToList(); break;
            case TextElement t:       t.Position = t.Position + d; break;
            case LinearDimensionElement dim:
                dim.MeasurePoint1 = dim.MeasurePoint1 + d;
                dim.MeasurePoint2 = dim.MeasurePoint2 + d; break;
        }
    }
}

// ── 拉伸控制点 ───────────────────────────────────────────────────────────────

/// <summary>
/// 拖动图元某个控制点到新位置。
/// 使用前先克隆原始几何，Undo 时恢复。
/// </summary>
public class StretchPointCommand : IDrawingCommand
{
    private readonly DrawingElement _element;
    private readonly DrawingElement _originalClone;   // 操作前的几何快照
    private readonly int            _pointIndex;
    private readonly Point2D        _newPoint;

    public StretchPointCommand(DrawingElement element, int pointIndex,
        DrawingElement originalClone, Point2D newPoint)
    {
        _element       = element;
        _pointIndex    = pointIndex;
        _originalClone = originalClone;
        _newPoint      = newPoint;
    }

    public string Description => "拉伸";

    public void Execute(DrawingDocument _)
        => ElementGeometry.SetControlPoint(_element, _pointIndex, _newPoint);

    public void Undo(DrawingDocument _)
        => ElementGeometry.RestoreGeometry(_element, _originalClone);
}

// ── 修改图元属性 ──────────────────────────────────────────────────────────────

public class ModifyPropertyCommand : IDrawingCommand
{
    private readonly DrawingElement _element;
    private readonly DrawingElement _before;
    private readonly DrawingElement _after;

    public ModifyPropertyCommand(DrawingElement element,
        DrawingElement before, DrawingElement after)
    { _element = element; _before = before; _after = after; }

    public string Description => "修改属性";
    public void Execute(DrawingDocument _) => CopyFrom(_after);
    public void Undo(DrawingDocument _)    => CopyFrom(_before);

    private void CopyFrom(DrawingElement src)
    {
        _element.Color     = src.Color;
        _element.LineWidth = src.LineWidth;
        _element.LayerId   = src.LayerId;
    }
}
