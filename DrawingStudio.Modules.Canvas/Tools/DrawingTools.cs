using DrawingStudio.Core.Models;
using DrawingStudio.Core.Models.Elements;
using System.Windows.Input;

namespace DrawingStudio.Modules.Canvas.Tools;

// ── 工具接口 ──────────────────────────────────────────────────────────────────

/// <summary>
/// 绘图工具接口：每个工具负责处理鼠标事件，并产生图元或触发操作。
/// </summary>
public interface IDrawingTool
{
    /// <summary>当前工具是否有正在进行的操作（如画线时已确定第一点）</summary>
    bool IsActive { get; }

    /// <summary>当前预览图元（跟随鼠标的虚线图元），可为null</summary>
    DrawingElement? PreviewElement { get; }

    void OnMouseDown(Point2D worldPos, MouseButton button, ModifierKeys modifiers);
    void OnMouseMove(Point2D worldPos, ModifierKeys modifiers);
    void OnMouseUp(Point2D worldPos, MouseButton button, ModifierKeys modifiers);
    void OnKeyDown(Key key);

    /// <summary>工具产生图元时的回调</summary>
    event EventHandler<DrawingElement> ElementCreated;

    /// <summary>重置工具状态（按 Esc 时调用）</summary>
    void Reset();
}

// ── 直线工具 ──────────────────────────────────────────────────────────────────

public class LineTool : IDrawingTool
{
    private Point2D? _firstPoint;

    public bool IsActive => _firstPoint.HasValue;
    /// <summary>当前线段的起点（用于垂足捕捉），未开始时为 null</summary>
    public Point2D? FirstPoint => _firstPoint;
    public DrawingElement? PreviewElement { get; private set; }

    public event EventHandler<DrawingElement>? ElementCreated;

    public void OnMouseDown(Point2D worldPos, MouseButton button, ModifierKeys modifiers)
    {
        if (button != MouseButton.Left) return;

        if (_firstPoint == null)
        {
            _firstPoint = worldPos;
        }
        else
        {
            // 完成直线
            var line = new LineElement { Start = _firstPoint.Value, End = worldPos };
            ElementCreated?.Invoke(this, line);
            // 连续绘线：第二点变为下一条线的第一点
            _firstPoint = (modifiers & ModifierKeys.Shift) != 0 ? worldPos : null;
            PreviewElement = null;
        }
    }

    public void OnMouseMove(Point2D worldPos, ModifierKeys modifiers)
    {
        if (_firstPoint == null) return;
        var end = (modifiers & ModifierKeys.Shift) != 0
            ? SnapOrthogonal(_firstPoint.Value, worldPos)
            : worldPos;
        PreviewElement = new LineElement { Start = _firstPoint.Value, End = end };
    }

    public void OnMouseUp(Point2D _, MouseButton __, ModifierKeys ___) { }

    public void OnKeyDown(Key key)
    {
        if (key == Key.Escape) Reset();
    }

    public void Reset()
    {
        _firstPoint = null;
        PreviewElement = null;
    }

    private static Point2D SnapOrthogonal(Point2D start, Point2D end)
    {
        var dx = Math.Abs(end.X - start.X);
        var dy = Math.Abs(end.Y - start.Y);
        return dx > dy ? new Point2D(end.X, start.Y) : new Point2D(start.X, end.Y);
    }
}

// ── 圆工具（两点：圆心+半径）────────────────────────────────────────────────────

public class CircleTool : IDrawingTool
{
    private Point2D? _center;

    public bool IsActive => _center.HasValue;
    public DrawingElement? PreviewElement { get; private set; }

    public event EventHandler<DrawingElement>? ElementCreated;

    public void OnMouseDown(Point2D worldPos, MouseButton button, ModifierKeys modifiers)
    {
        if (button != MouseButton.Left) return;
        if (_center == null)
        {
            _center = worldPos;
        }
        else
        {
            var radius = _center.Value.DistanceTo(worldPos);
            if (radius > 0.1)
                ElementCreated?.Invoke(this, new CircleElement { Center = _center.Value, Radius = radius });
            Reset();
        }
    }

    public void OnMouseMove(Point2D worldPos, ModifierKeys modifiers)
    {
        if (_center == null) return;
        PreviewElement = new CircleElement
        {
            Center = _center.Value,
            Radius = Math.Max(_center.Value.DistanceTo(worldPos), 0.1)
        };
    }

    public void OnMouseUp(Point2D _, MouseButton __, ModifierKeys ___) { }
    public void OnKeyDown(Key key) { if (key == Key.Escape) Reset(); }

    public void Reset()
    {
        _center = null;
        PreviewElement = null;
    }
}

// ── 矩形工具 ──────────────────────────────────────────────────────────────────

public class RectangleTool : IDrawingTool
{
    private Point2D? _corner1;

    public bool IsActive => _corner1.HasValue;
    public DrawingElement? PreviewElement { get; private set; }

    public event EventHandler<DrawingElement>? ElementCreated;

    public void OnMouseDown(Point2D worldPos, MouseButton button, ModifierKeys modifiers)
    {
        if (button != MouseButton.Left) return;
        if (_corner1 == null)
        {
            _corner1 = worldPos;
        }
        else
        {
            var r = Rect2D.FromPoints(_corner1.Value, worldPos);
            if (r.Width > 0.1 && r.Height > 0.1)
                ElementCreated?.Invoke(this, new RectangleElement
                {
                    TopLeft = new Point2D(r.X, r.Y),
                    Width = r.Width,
                    Height = r.Height
                });
            Reset();
        }
    }

    public void OnMouseMove(Point2D worldPos, ModifierKeys modifiers)
    {
        if (_corner1 == null) return;
        var r = Rect2D.FromPoints(_corner1.Value, worldPos);
        PreviewElement = new RectangleElement
        {
            TopLeft = new Point2D(r.X, r.Y),
            Width = Math.Max(r.Width, 0.1),
            Height = Math.Max(r.Height, 0.1)
        };
    }

    public void OnMouseUp(Point2D _, MouseButton __, ModifierKeys ___) { }
    public void OnKeyDown(Key key) { if (key == Key.Escape) Reset(); }

    public void Reset()
    {
        _corner1 = null;
        PreviewElement = null;
    }
}

// ── 多段线工具 ────────────────────────────────────────────────────────────────

public class PolylineTool : IDrawingTool
{
    private readonly List<Point2D> _points = new();

    public bool IsActive => _points.Count > 0;
    public DrawingElement? PreviewElement { get; private set; }

    public event EventHandler<DrawingElement>? ElementCreated;

    public void OnMouseDown(Point2D worldPos, MouseButton button, ModifierKeys modifiers)
    {
        if (button == MouseButton.Right && _points.Count >= 2)
        {
            // 右键结束
            ElementCreated?.Invoke(this, new PolylineElement { Points = new List<Point2D>(_points) });
            Reset();
            return;
        }
        if (button != MouseButton.Left) return;
        _points.Add(worldPos);
    }

    public void OnMouseMove(Point2D worldPos, ModifierKeys modifiers)
    {
        if (_points.Count == 0) return;
        var pts = new List<Point2D>(_points) { worldPos };
        PreviewElement = new PolylineElement { Points = pts };
    }

    public void OnMouseUp(Point2D _, MouseButton __, ModifierKeys ___) { }

    public void OnKeyDown(Key key)
    {
        if (key == Key.Enter && _points.Count >= 2)
        {
            ElementCreated?.Invoke(this, new PolylineElement { Points = new List<Point2D>(_points) });
            Reset();
        }
        else if (key == Key.Escape) Reset();
    }

    public void Reset()
    {
        _points.Clear();
        PreviewElement = null;
    }
}

// ── 选择工具 ──────────────────────────────────────────────────────────────────

public class SelectTool : IDrawingTool
{
    private Point2D? _selectionStart;
    private bool _isDraggingSelection;

    public bool IsActive => _selectionStart.HasValue;
    public DrawingElement? PreviewElement => null;

    public Rect2D? SelectionRect { get; private set; }

    /// <summary>当前是否为交叉选择（鼠标在起点左侧时为交叉，绿色框）</summary>
    public bool IsCrossing { get; private set; }

    public event EventHandler<DrawingElement>? ElementCreated;

    /// <summary>框选完成时触发，携带框选矩形 + 是否为交叉选择</summary>
    public event EventHandler<(Rect2D Rect, bool IsCrossing)>? RectangleSelectionCompleted;

    public void OnMouseDown(Point2D worldPos, MouseButton button, ModifierKeys modifiers)
    {
        if (button != MouseButton.Left) return;
        _selectionStart = worldPos;
        _isDraggingSelection = false;
    }

    public void OnMouseMove(Point2D worldPos, ModifierKeys modifiers)
    {
        if (_selectionStart == null) return;
        _isDraggingSelection = true;
        SelectionRect = Rect2D.FromPoints(_selectionStart.Value, worldPos);
        IsCrossing = worldPos.X < _selectionStart.Value.X;
    }

    public void OnMouseUp(Point2D worldPos, MouseButton button, ModifierKeys modifiers)
    {
        if (button != MouseButton.Left || _selectionStart == null) return;

        if (_isDraggingSelection && SelectionRect.HasValue)
        {
            // 从右往左是交叉选择
            var isCrossing = worldPos.X < _selectionStart.Value.X;
            RectangleSelectionCompleted?.Invoke(this, (SelectionRect.Value, isCrossing));
        }

        _selectionStart = null;
        _isDraggingSelection = false;
        SelectionRect = null;
    }

    public void OnKeyDown(Key key) { if (key == Key.Escape) Reset(); }

    public void Reset()
    {
        _selectionStart = null;
        _isDraggingSelection = false;
        SelectionRect = null;
        IsCrossing = false;
    }
}

// ── 标注工具 ──────────────────────────────────────────────────────────────────

public class LinearDimensionTool : IDrawingTool
{
    private Point2D? _point1;

    public bool IsActive => _point1.HasValue;
    public DrawingElement? PreviewElement { get; private set; }

    public event EventHandler<DrawingElement>? ElementCreated;

    public void OnMouseDown(Point2D worldPos, MouseButton button, ModifierKeys modifiers)
    {
        if (button != MouseButton.Left) return;
        if (_point1 == null)
        {
            _point1 = worldPos;
        }
        else
        {
            ElementCreated?.Invoke(this, new LinearDimensionElement
            {
                MeasurePoint1 = _point1.Value,
                MeasurePoint2 = worldPos,
                Offset = 8
            });
            Reset();
        }
    }

    public void OnMouseMove(Point2D worldPos, ModifierKeys modifiers)
    {
        if (_point1 == null) return;
        PreviewElement = new LinearDimensionElement
        {
            MeasurePoint1 = _point1.Value,
            MeasurePoint2 = worldPos,
            Offset = 8
        };
    }

    public void OnMouseUp(Point2D _, MouseButton __, ModifierKeys ___) { }
    public void OnKeyDown(Key key) { if (key == Key.Escape) Reset(); }

    public void Reset()
    {
        _point1 = null;
        PreviewElement = null;
    }
}
