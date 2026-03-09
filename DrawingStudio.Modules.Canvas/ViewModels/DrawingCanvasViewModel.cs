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

    // ── 工具 ─────────────────────────────────────────────────────────────
    private IDrawingTool _currentTool;
    private readonly SelectTool          _selectTool    = new();
    private readonly LineTool            _lineTool      = new();
    private readonly CircleTool          _circleTool    = new();
    private readonly RectangleTool       _rectTool      = new();
    private readonly PolylineTool        _polylineTool  = new();
    private readonly LinearDimensionTool _dimensionTool = new();

    // ── 平移状态（用屏幕坐标追踪，避免浮点漂移）─────────────────────────
    private bool   _isPanning;
    private double _panLastScreenX;
    private double _panLastScreenY;

    // ── 视口 ─────────────────────────────────────────────────────────────
    private double    _viewportWidth;
    private double    _viewportHeight;
    private bool      _isInitialized;
    private SnapResult? _currentSnap;
    private Point2D?  _cursorWorldPos;  // 当前鼠标在图纸中的位置（用于十字线+标尺指示）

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

        // 绑定工具事件
        BindToolEvents(_lineTool);
        BindToolEvents(_circleTool);
        BindToolEvents(_rectTool);
        BindToolEvents(_polylineTool);
        BindToolEvents(_dimensionTool);
        _selectTool.RectangleSelectionCompleted += OnRectangleSelection;

        _events.GetEvent<ToolChangedEvent>()
            .Subscribe(OnToolChanged, ThreadOption.UIThread);

        _docService.ActiveDocumentChanged += (_, _) => RequestRedraw();
    }

    // ── 视口 ─────────────────────────────────────────────────────────────

    public void OnViewportSizeChanged(double width, double height)
    {
        _viewportWidth  = width;
        _viewportHeight = height;

        if (!_isInitialized && Document != null)
        {
            Transform.FitToPage(
                Document.PageSettings.PageWidth,
                Document.PageSettings.PageHeight,
                width, height);
            _isInitialized = true;
            PublishZoom();
        }
        RequestRedraw();
    }

    // ── 鼠标事件 ─────────────────────────────────────────────────────────

    public void OnMouseWheel(double screenX, double screenY, int delta)
    {
        // 每格滚轮缩放 20%，比原来 15% 更明显
        var factor = delta > 0 ? 1.2 : 1.0 / 1.2;
        Transform.ZoomAt(screenX, screenY, factor);
        PublishZoom();
        RequestRedraw();
    }

    public void OnMouseDown(double screenX, double screenY, MouseButton button, ModifierKeys modifiers)
    {
        if (button == MouseButton.Middle)
        {
            _isPanning      = true;
            _panLastScreenX = screenX;
            _panLastScreenY = screenY;
            return;
        }

        var worldPos = GetSnappedWorldPos(screenX, screenY);
        _currentTool.OnMouseDown(worldPos, button, modifiers);
        RequestRedraw();
    }

    public void OnMouseMove(double screenX, double screenY, ModifierKeys modifiers)
    {
        // ── 平移（中键拖动）────────────────────────────────────────────
        if (_isPanning)
        {
            // 直接用屏幕像素差值，简单可靠
            Transform.Pan(screenX - _panLastScreenX, screenY - _panLastScreenY);
            _panLastScreenX = screenX;
            _panLastScreenY = screenY;
            RequestRedraw();
            return;
        }

        // ── 正常鼠标移动 ────────────────────────────────────────────────
        var rawWorld = Transform.ToWorld(screenX, screenY);
        _cursorWorldPos = rawWorld;

        // 捕捉
        _currentSnap = Document != null
            ? _snapService.FindSnap(rawWorld, Document.GetVisibleElements(),
                Transform.ScreenToWorldTolerance())
            : null;

        var worldPos = _currentSnap?.Point ?? rawWorld;
        _currentTool.OnMouseMove(worldPos, modifiers);

        // 更新状态栏（坐标 + 捕捉提示）
        _events.GetEvent<StatusBarUpdateEvent>()
            .Publish(new StatusBarPayload(GetStatusMessage(), worldPos.X, worldPos.Y));

        RequestRedraw();
    }

    public void OnMouseUp(double screenX, double screenY, MouseButton button, ModifierKeys modifiers)
    {
        if (button == MouseButton.Middle)
        {
            _isPanning = false;
            return;
        }

        var worldPos = GetSnappedWorldPos(screenX, screenY);
        _currentTool.OnMouseUp(worldPos, button, modifiers);
        RequestRedraw();
    }

    public void OnKeyDown(Key key)
    {
        _currentTool.OnKeyDown(key);

        switch (key)
        {
            case Key.Z when Keyboard.Modifiers.HasFlag(ModifierKeys.Control):
                if (Document != null) { _history.Undo(Document); RequestRedraw(); }
                return;
            case Key.Y when Keyboard.Modifiers.HasFlag(ModifierKeys.Control):
                if (Document != null) { _history.Redo(Document); RequestRedraw(); }
                return;
            case Key.Delete:
                DeleteSelected();
                return;
            case Key.Escape:
                _currentTool.Reset();
                _selectionService.ClearSelection();
                break;
        }
        RequestRedraw();
    }

    /// <summary>F 键：适合页面</summary>
    public void FitToPage()
    {
        if (Document == null || _viewportWidth == 0) return;
        Transform.FitToPage(
            Document.PageSettings.PageWidth,
            Document.PageSettings.PageHeight,
            _viewportWidth, _viewportHeight);
        PublishZoom();
        RequestRedraw();
    }

    // ── 渲染数据（供 View 调用）───────────────────────────────────────────

    public DrawingElement? GetPreviewElement()    => _currentTool.PreviewElement;
    public SnapResult?      GetCurrentSnap()      => _currentSnap;
    public Point2D?         GetCursorWorldPos()   => _cursorWorldPos;

    public (Rect2D? Rect, bool IsCrossing) GetSelectionInfo()
    {
        if (_activeToolType != DrawingToolType.Select) return (null, false);
        return (_selectTool.SelectionRect, _selectTool.IsCrossing);
    }

    // ── 工具是否需要显示十字光标 ─────────────────────────────────────────
    public bool ShowCrosshair => _activeToolType != DrawingToolType.Select || _currentTool.IsActive;

    // ── 私有 ─────────────────────────────────────────────────────────────

    private void OnToolChanged(DrawingToolType toolType)
    {
        _currentTool.Reset();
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
        _events.GetEvent<RedrawRequestedEvent>().Publish();
    }

    private void OnRectangleSelection(object? sender, (Rect2D Rect, bool IsCrossing) args)
    {
        if (Document == null) return;
        _selectionService.SelectInRect(args.Rect, Document.GetVisibleElements(), args.IsCrossing);
        _events.GetEvent<SelectionChangedEvent>()
            .Publish(new SelectionChangedPayload(_selectionService.SelectedElements.ToList()));
    }

    private void DeleteSelected()
    {
        if (Document == null || !_selectionService.HasSelection) return;
        _history.Execute(new DeleteElementsCommand(_selectionService.SelectedElements), Document);
        _selectionService.ClearSelection();
        RequestRedraw();
    }

    private Point2D GetSnappedWorldPos(double screenX, double screenY)
    {
        var raw = Transform.ToWorld(screenX, screenY);
        if (Document == null) return raw;
        _currentSnap = _snapService.FindSnap(raw, Document.GetVisibleElements(),
            Transform.ScreenToWorldTolerance());
        return _currentSnap?.Point ?? raw;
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
        _ => ActiveToolType switch
        {
            DrawingToolType.Select          => _selectionService.HasSelection
                ? $"已选 {_selectionService.SelectedElements.Count} 个对象" : "选择",
            DrawingToolType.Line            => _lineTool.IsActive ? "指定下一点 (Shift=正交, Esc=取消)" : "指定第一点",
            DrawingToolType.Circle          => _circleTool.IsActive ? "指定半径点" : "指定圆心",
            DrawingToolType.Rectangle       => _rectTool.IsActive ? "指定对角点" : "指定第一个角点",
            DrawingToolType.Polyline        => _polylineTool.IsActive ? "指定下一点 (右键=结束, Enter=完成)" : "指定第一点",
            DrawingToolType.LinearDimension => _dimensionTool.IsActive ? "指定第二个测量点" : "指定第一个测量点",
            _ => "就绪"
        }
    };

    private void RequestRedraw()
        => _events.GetEvent<RedrawRequestedEvent>().Publish();
}
