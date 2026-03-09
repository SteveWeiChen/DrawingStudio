using DrawingStudio.Core.Commands;
using DrawingStudio.Core.Events;
using DrawingStudio.Core.Models;
using DrawingStudio.Core.Services;
using DrawingStudio.Infrastructure.Rendering;
using DrawingStudio.Modules.Canvas.Tools;
using Prism.Events;
using Prism.Mvvm;
using System.Windows.Input;

namespace DrawingStudio.Modules.Canvas.ViewModels;

public class DrawingCanvasViewModel : BindableBase
{
    // ── 依赖 ─────────────────────────────────────────────────────────────
    private readonly IDocumentService       _docService;
    private readonly ICommandHistoryService _history;
    private readonly ISnapService           _snapService;
    private readonly ISelectionService      _selectionService;
    private readonly IEventAggregator       _events;

    public readonly CoordinateTransform Transform;
    public readonly DrawingRenderer     Renderer;

    // ── 绘图工具 ─────────────────────────────────────────────────────────
    private IDrawingTool _currentTool;
    private readonly SelectTool          _selectTool    = new();
    private readonly LineTool            _lineTool      = new();
    private readonly CircleTool          _circleTool    = new();
    private readonly RectangleTool       _rectTool      = new();
    private readonly PolylineTool        _polylineTool  = new();
    private readonly LinearDimensionTool _dimensionTool = new();

    // ── 平移（中键拖动）──────────────────────────────────────────────────
    private bool   _isPanning;
    private double _panLastScreenX, _panLastScreenY;

    // ── 移动选中图元（左键拖动已选图元）─────────────────────────────────
    private bool                  _isMoving;
    private Point2D               _moveStartWorld;
    private List<DrawingElement>  _moveOriginalClones = new(); // 几何快照

    // ── 拉伸控制点 ────────────────────────────────────────────────────────
    private bool          _isStretching;
    private DrawingElement? _stretchElem;
    private int           _stretchIdx;
    private DrawingElement? _stretchClone;          // 操作前快照

    // ── 视口 ─────────────────────────────────────────────────────────────
    private double   _viewportWidth, _viewportHeight;
    private bool     _isInitialized;
    private SnapResult? _currentSnap;
    private Point2D? _cursorWorldPos;

    // ── 对外绑定 ─────────────────────────────────────────────────────────
    private DrawingToolType _activeToolType = DrawingToolType.Select;
    public DrawingToolType ActiveToolType
    {
        get => _activeToolType;
        set => SetProperty(ref _activeToolType, value);
    }

    public DrawingDocument? Document => _docService.ActiveDocument;

    // ── 构造 ─────────────────────────────────────────────────────────────

    public DrawingCanvasViewModel(
        IDocumentService docService,
        ICommandHistoryService history,
        ISnapService snapService,
        ISelectionService selectionService,
        IEventAggregator events,
        CoordinateTransform transform,
        DrawingRenderer renderer)
    {
        _docService       = docService;
        _history          = history;
        _snapService      = snapService;
        _selectionService = selectionService;
        _events           = events;
        Transform         = transform;
        Renderer          = renderer;

        _currentTool = _selectTool;

        BindToolEvents(_lineTool);
        BindToolEvents(_circleTool);
        BindToolEvents(_rectTool);
        BindToolEvents(_polylineTool);
        BindToolEvents(_dimensionTool);
        _selectTool.RectangleSelectionCompleted += OnRectangleSelection;

        _events.GetEvent<ToolChangedEvent>()
               .Subscribe(OnToolChanged, ThreadOption.UIThread);
        _events.GetEvent<FitToPageEvent>()
               .Subscribe(() => FitToPage(), ThreadOption.UIThread);
        _events.GetEvent<ZoomStepEvent>()
               .Subscribe(OnZoomStep, ThreadOption.UIThread);
        _docService.ActiveDocumentChanged += (_, _) => RequestRedraw();
    }

    // ── 视口 ─────────────────────────────────────────────────────────────

    public void OnViewportSizeChanged(double w, double h)
    {
        _viewportWidth  = w;
        _viewportHeight = h;

        if (!_isInitialized && Document != null)
        {
            Transform.FitToPage(Document.PageSettings.PageWidth,
                Document.PageSettings.PageHeight, w, h);
            _isInitialized = true;
            PublishZoom();
        }
        RequestRedraw();
    }

    public void FitToPage()
    {
        if (Document == null || _viewportWidth == 0) return;
        Transform.FitToPage(Document.PageSettings.PageWidth,
            Document.PageSettings.PageHeight, _viewportWidth, _viewportHeight);
        PublishZoom();
        RequestRedraw();
    }

    private void OnZoomStep(double factor)
    {
        if (factor == 0)
            Transform.ZoomToPercent(100, _viewportWidth, _viewportHeight);
        else
            Transform.ZoomAt(_viewportWidth / 2, _viewportHeight / 2, factor);
        PublishZoom();
        RequestRedraw();
    }

    // ── 鼠标事件 ─────────────────────────────────────────────────────────

    public void OnMouseWheel(double sx, double sy, int delta)
    {
        var factor = delta > 0 ? 1.2 : 1.0 / 1.2;
        Transform.ZoomAt(sx, sy, factor);
        PublishZoom();
        RequestRedraw();
    }

    public void OnMouseDown(double screenX, double screenY,
        MouseButton button, ModifierKeys modifiers)
    {
        if (button == MouseButton.Middle)
        {
            _isPanning = true;
            _panLastScreenX = screenX; _panLastScreenY = screenY;
            return;
        }
        if (button != MouseButton.Left) return;

        var rawWorld     = Transform.ToWorld(screenX, screenY);
        var snappedWorld = GetSnappedWorldPos(screenX, screenY);

        // ── 选择工具：判断 拉伸 / 移动 / 框选 ─────────────────────────
        if (_activeToolType == DrawingToolType.Select)
        {
            // 1. 控制点命中 → 拉伸
            var cpHit = HitTestControlPoint(rawWorld);
            if (cpHit.HasValue)
            {
                StartStretch(cpHit.Value.Elem, cpHit.Value.Idx);
                return;
            }

            // 2. 命中已选图元 → 移动
            var hitElem = HitTestElement(rawWorld);
            if (hitElem != null && _selectionService.IsSelected(hitElem))
            {
                StartMove(snappedWorld);
                return;
            }

            // 3. 命中未选图元 → 先选中，再开始移动
            if (hitElem != null)
            {
                var addToSel = modifiers.HasFlag(ModifierKeys.Shift) ||
                               modifiers.HasFlag(ModifierKeys.Control);
                _selectionService.Select(hitElem, addToSel);
                PublishSelection();
                StartMove(snappedWorld);
                return;
            }

            // 4. 空白区域：若无修饰键则清除选择，再让 SelectTool 开始框选
            if (!modifiers.HasFlag(ModifierKeys.Shift) &&
                !modifiers.HasFlag(ModifierKeys.Control))
            {
                _selectionService.ClearSelection();
                PublishSelection();
            }
        }

        _currentTool.OnMouseDown(snappedWorld, button, modifiers);
        RequestRedraw();
    }

    public void OnMouseMove(double screenX, double screenY, ModifierKeys modifiers)
    {
        // 中键平移
        if (_isPanning)
        {
            Transform.Pan(screenX - _panLastScreenX, screenY - _panLastScreenY);
            _panLastScreenX = screenX; _panLastScreenY = screenY;
            RequestRedraw();
            return;
        }

        var rawWorld = Transform.ToWorld(screenX, screenY);
        _cursorWorldPos = rawWorld;

        // 捕捉（传入线段起点用于垂足捕捉）
        var fromPt = _activeToolType == DrawingToolType.Line ? _lineTool.FirstPoint : null;
        _currentSnap = Document != null
            ? _snapService.FindSnap(rawWorld, Document.GetVisibleElements(),
                Transform.ScreenToWorldTolerance(), fromPt)
            : null;
        var snapped = _currentSnap?.Point ?? rawWorld;

        // 移动图元
        if (_isMoving && _selectionService.HasSelection)
        {
            ApplyMovePreview(snapped);
            PublishCoords(snapped);
            RequestRedraw();
            return;
        }

        // 拉伸控制点
        if (_isStretching && _stretchElem != null)
        {
            ElementGeometry.SetControlPoint(_stretchElem, _stretchIdx, snapped);
            PublishCoords(snapped);
            RequestRedraw();
            return;
        }

        _currentTool.OnMouseMove(snapped, modifiers);
        PublishCoords(snapped);
        RequestRedraw();
    }

    public void OnMouseUp(double screenX, double screenY,
        MouseButton button, ModifierKeys modifiers)
    {
        if (button == MouseButton.Middle)
        {
            _isPanning = false;
            return;
        }
        if (button != MouseButton.Left) return;

        var snapped = GetSnappedWorldPos(screenX, screenY);

        // 提交移动
        if (_isMoving)
        {
            CommitMove(snapped);
            return;
        }

        // 提交拉伸
        if (_isStretching)
        {
            CommitStretch(snapped);
            return;
        }

        _currentTool.OnMouseUp(snapped, button, modifiers);
        RequestRedraw();
    }

    public void OnKeyDown(Key key)
    {
        _currentTool.OnKeyDown(key);
        switch (key)
        {
            case Key.Z when Keyboard.Modifiers.HasFlag(ModifierKeys.Control):
                if (Document != null) { _history.Undo(Document); RequestRedraw(); } return;
            case Key.Y when Keyboard.Modifiers.HasFlag(ModifierKeys.Control):
                if (Document != null) { _history.Redo(Document); RequestRedraw(); } return;
            case Key.Delete:
                DeleteSelected(); return;
            case Key.Escape:
                _currentTool.Reset();
                _selectionService.ClearSelection();
                CancelMove(); CancelStretch();
                break;
        }
        RequestRedraw();
    }

    // ── 渲染数据（供 View 调用）───────────────────────────────────────────

    public DrawingElement? GetPreviewElement()
        => (_isMoving || _isStretching) ? null : _currentTool.PreviewElement;

    public SnapResult?  GetCurrentSnap()    => _currentSnap;
    public Point2D?     GetCursorWorldPos() => _cursorWorldPos;
    public bool         ShowCrosshair       => _activeToolType != DrawingToolType.Select;

    public (Rect2D? Rect, bool IsCrossing) GetSelectionInfo()
    {
        if (_activeToolType != DrawingToolType.Select) return (null, false);
        return (_selectTool.SelectionRect, _selectTool.IsCrossing);
    }

    // ── 移动逻辑 ─────────────────────────────────────────────────────────

    private void StartMove(Point2D worldPos)
    {
        _isMoving       = true;
        _moveStartWorld = worldPos;
        // 深拷贝所有被选图元的几何状态
        _moveOriginalClones = _selectionService.SelectedElements
            .Select(e => e.Clone()).ToList();
    }

    private void ApplyMovePreview(Point2D currentWorld)
    {
        var delta = currentWorld - _moveStartWorld;
        var selected = _selectionService.SelectedElements;
        for (int i = 0; i < selected.Count; i++)
        {
            // 恢复到原始位置再加 delta（避免累积误差）
            ElementGeometry.RestoreGeometry(selected[i], _moveOriginalClones[i]);
            MoveElementDirect(selected[i], delta);
        }
    }

    private void CommitMove(Point2D endWorld)
    {
        var delta = endWorld - _moveStartWorld;
        var selected = _selectionService.SelectedElements.ToList();

        // 先恢复原始位置（让 Command.Execute 完整记录偏移）
        for (int i = 0; i < selected.Count; i++)
            ElementGeometry.RestoreGeometry(selected[i], _moveOriginalClones[i]);

        if (Math.Abs(delta.X) > 1e-6 || Math.Abs(delta.Y) > 1e-6)
        {
            _history.Execute(
                new MoveElementsCommand(selected, delta.X, delta.Y),
                Document!);
        }

        _isMoving = false;
        _moveOriginalClones.Clear();
        RequestRedraw();
    }

    private void CancelMove()
    {
        if (!_isMoving) return;
        var selected = _selectionService.SelectedElements;
        for (int i = 0; i < selected.Count && i < _moveOriginalClones.Count; i++)
            ElementGeometry.RestoreGeometry(selected[i], _moveOriginalClones[i]);
        _isMoving = false;
        _moveOriginalClones.Clear();
    }

    private static void MoveElementDirect(DrawingElement elem, Point2D delta)
    {
        switch (elem)
        {
            case Core.Models.Elements.LineElement l:
                l.Start = l.Start + delta; l.End = l.End + delta; break;
            case Core.Models.Elements.CircleElement c:
                c.Center = c.Center + delta; break;
            case Core.Models.Elements.ArcElement a:
                a.Center = a.Center + delta; break;
            case Core.Models.Elements.RectangleElement r:
                r.TopLeft = r.TopLeft + delta; break;
            case Core.Models.Elements.PolylineElement p:
                p.Points = p.Points.Select(pt => pt + delta).ToList(); break;
            case Core.Models.Elements.TextElement t:
                t.Position = t.Position + delta; break;
            case Core.Models.Elements.LinearDimensionElement d:
                d.MeasurePoint1 = d.MeasurePoint1 + delta;
                d.MeasurePoint2 = d.MeasurePoint2 + delta; break;
        }
    }

    // ── 拉伸逻辑 ─────────────────────────────────────────────────────────

    private void StartStretch(DrawingElement elem, int ptIdx)
    {
        _isStretching = true;
        _stretchElem  = elem;
        _stretchIdx   = ptIdx;
        _stretchClone = elem.Clone();
    }

    private void CommitStretch(Point2D endWorld)
    {
        if (_stretchElem == null || _stretchClone == null) return;

        // 恢复原始几何，让 Command.Execute 完整重做
        ElementGeometry.RestoreGeometry(_stretchElem, _stretchClone);

        _history.Execute(
            new StretchPointCommand(_stretchElem, _stretchIdx, _stretchClone, endWorld),
            Document!);

        _isStretching = false;
        _stretchElem  = null;
        _stretchClone = null;
        RequestRedraw();
    }

    private void CancelStretch()
    {
        if (!_isStretching || _stretchElem == null || _stretchClone == null) return;
        ElementGeometry.RestoreGeometry(_stretchElem, _stretchClone);
        _isStretching = false;
        _stretchElem  = null;
        _stretchClone = null;
    }

    // ── HitTest 辅助 ─────────────────────────────────────────────────────

    private DrawingElement? HitTestElement(Point2D worldPos)
    {
        if (Document == null) return null;
        var tol = Transform.ScreenToWorldTolerance(8);
        return Document.GetVisibleElements()
            .FirstOrDefault(e => e.HitTest(worldPos, tol));
    }

    private (DrawingElement Elem, int Idx)? HitTestControlPoint(Point2D worldPos)
    {
        if (!_selectionService.HasSelection) return null;
        var tol = Transform.ScreenToWorldTolerance(8);
        foreach (var elem in _selectionService.SelectedElements)
        {
            var pts = ElementGeometry.GetControlPoints(elem);
            for (int i = 0; i < pts.Count; i++)
            {
                if (worldPos.DistanceTo(pts[i]) <= tol)
                    return (elem, i);
            }
        }
        return null;
    }

    // ── 私有方法 ──────────────────────────────────────────────────────────

    private void OnToolChanged(DrawingToolType toolType)
    {
        _currentTool.Reset();
        CancelMove(); CancelStretch();
        ActiveToolType = toolType;
        _currentTool = toolType switch
        {
            DrawingToolType.Line            => _lineTool,
            DrawingToolType.Circle          => _circleTool,
            DrawingToolType.Rectangle       => _rectTool,
            DrawingToolType.Polyline        => _polylineTool,
            DrawingToolType.LinearDimension => _dimensionTool,
            _                               => _selectTool
        };
    }

    private void BindToolEvents(IDrawingTool tool)
        => tool.ElementCreated += OnElementCreated;

    private void OnElementCreated(object? sender, DrawingElement element)
    {
        if (Document == null) return;
        element.LayerId = Document.ActiveLayer.Id.ToString();
        _history.Execute(new AddElementCommand(element), Document);
        RequestRedraw();
    }

    private void OnRectangleSelection(object? sender, (Rect2D Rect, bool IsCrossing) args)
    {
        if (Document == null) return;
        _selectionService.SelectInRect(
            args.Rect, Document.GetVisibleElements(), args.IsCrossing);
        PublishSelection();
    }

    private void DeleteSelected()
    {
        if (Document == null || !_selectionService.HasSelection) return;
        _history.Execute(
            new DeleteElementsCommand(_selectionService.SelectedElements), Document);
        _selectionService.ClearSelection();
        PublishSelection();
        RequestRedraw();
    }

    private Point2D GetSnappedWorldPos(double sx, double sy)
    {
        var raw  = Transform.ToWorld(sx, sy);
        if (Document == null) return raw;
        var from = _activeToolType == DrawingToolType.Line ? _lineTool.FirstPoint : null;
        _currentSnap = _snapService.FindSnap(
            raw, Document.GetVisibleElements(),
            Transform.ScreenToWorldTolerance(), from);
        return _currentSnap?.Point ?? raw;
    }

    private void PublishSelection()
    {
        _events.GetEvent<SelectionChangedEvent>()
            .Publish(new SelectionChangedPayload(
                _selectionService.SelectedElements.ToList()));
    }

    private void PublishCoords(Point2D pt)
    {
        _events.GetEvent<StatusBarUpdateEvent>()
            .Publish(new StatusBarPayload(GetStatusMessage(), pt.X, pt.Y));
    }

    private void PublishZoom()
    {
        _events.GetEvent<StatusBarUpdateEvent>()
            .Publish(new StatusBarPayload($"缩放: {Transform.ZoomPercent:F0}%"));
    }

    private string GetStatusMessage() => _currentSnap?.Mode switch
    {
        SnapMode.Endpoint      => "▣ 端点",
        SnapMode.Midpoint      => "▲ 中点",
        SnapMode.Center        => "◎ 圆心",
        SnapMode.Grid          => "⊹ 网格",
        SnapMode.Perpendicular => "⊥ 垂足",
        _ => _isMoving     ? "移动（松开左键完成）" :
             _isStretching ? "拉伸（松开左键完成）" :
             ActiveToolType switch
             {
                 DrawingToolType.Select =>
                     _selectionService.HasSelection
                         ? $"已选 {_selectionService.SelectedElements.Count} 个对象"
                         : "选择（框选 / 点选）",
                 DrawingToolType.Line =>
                     _lineTool.IsActive
                         ? "指定下一点（Shift=正交，Esc=取消）"
                         : "指定第一点",
                 DrawingToolType.Circle =>
                     _circleTool.IsActive ? "指定半径点" : "指定圆心",
                 DrawingToolType.Rectangle =>
                     _rectTool.IsActive ? "指定对角点" : "指定第一个角点",
                 DrawingToolType.Polyline =>
                     _polylineTool.IsActive
                         ? "指定下一点（右键/Enter=结束）"
                         : "指定第一点",
                 DrawingToolType.LinearDimension =>
                     _dimensionTool.IsActive
                         ? "指定第二个测量点"
                         : "指定第一个测量点",
                 _ => "就绪"
             }
    };

    private void RequestRedraw()
        => _events.GetEvent<RedrawRequestedEvent>().Publish();
}
