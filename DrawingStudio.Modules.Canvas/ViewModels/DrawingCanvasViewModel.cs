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
    private readonly IDocumentService    _docService;
    private readonly ICommandHistoryService _history;
    private readonly ISnapService        _snapService;
    private readonly ISelectionService   _selectionService;
    private readonly IEventAggregator    _events;

    public readonly CoordinateTransform Transform;
    public readonly DrawingRenderer     Renderer;

    // ── 工具 ─────────────────────────────────────────────────────────────
    private IDrawingTool _currentTool;
    private readonly SelectTool              _selectTool     = new();
    private readonly LineTool                _lineTool       = new();
    private readonly CircleTool              _circleTool     = new();
    private readonly RectangleTool           _rectTool       = new();
    private readonly PolylineTool            _polylineTool   = new();
    private readonly LinearDimensionTool     _dimensionTool  = new();

    // ── 状态 ─────────────────────────────────────────────────────────────
    private bool   _isPanning;
    private Point2D _panStartWorld;
    private double _viewportWidth;
    private double _viewportHeight;
    private SnapResult? _currentSnap;
    private bool _isInitialized;

    // ── 对外暴露（供 View 绑定）─────────────────────────────────────────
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

        // 订阅工具切换事件
        _events.GetEvent<ToolChangedEvent>()
            .Subscribe(OnToolChanged, ThreadOption.UIThread);

        // 文档变化时重绘
        _docService.ActiveDocumentChanged += (_, _) => RequestRedraw();
    }

    // ── 视口初始化 ────────────────────────────────────────────────────────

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
        }
        RequestRedraw();
    }

    // ── 鼠标事件处理 ─────────────────────────────────────────────────────

    public void OnMouseWheel(double screenX, double screenY, int delta)
    {
        var factor = delta > 0 ? 1.15 : 1.0 / 1.15;
        Transform.ZoomAt(screenX, screenY, factor);
        _events.GetEvent<StatusBarUpdateEvent>()
            .Publish(new StatusBarPayload($"缩放: {Transform.Scale * 100:F0}%"));
        RequestRedraw();
    }

    public void OnMouseDown(double screenX, double screenY, MouseButton button, ModifierKeys modifiers)
    {
        var worldPos = GetSnappedWorldPos(screenX, screenY);

        if (button == MouseButton.Middle)
        {
            _isPanning    = true;
            _panStartWorld = Transform.ToWorld(screenX, screenY);
            return;
        }

        _currentTool.OnMouseDown(worldPos, button, modifiers);
        RequestRedraw();
    }

    public void OnMouseMove(double screenX, double screenY, ModifierKeys modifiers)
    {
        var rawWorld = Transform.ToWorld(screenX, screenY);

        // 平移
        if (_isPanning)
        {
            var dx = screenX - (Transform.TranslateX + _panStartWorld.X * Transform.Scale);
            var dy = screenY - (Transform.TranslateY + _panStartWorld.Y * Transform.Scale);
            Transform.Pan(dx, dy);
            _panStartWorld = rawWorld;
            RequestRedraw();
            return;
        }

        // 捕捉
        _currentSnap = Document != null
            ? _snapService.FindSnap(rawWorld, Document.GetVisibleElements(),
                Transform.ScreenToWorldTolerance())
            : null;

        var worldPos = _currentSnap?.Point ?? rawWorld;
        _currentTool.OnMouseMove(worldPos, modifiers);

        // 更新状态栏
        _events.GetEvent<StatusBarUpdateEvent>()
            .Publish(new StatusBarPayload(GetSnapStatusMessage(), worldPos.X, worldPos.Y));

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
                if (Document != null) _history.Undo(Document);
                break;
            case Key.Y when Keyboard.Modifiers.HasFlag(ModifierKeys.Control):
                if (Document != null) _history.Redo(Document);
                break;
            case Key.Delete:
                DeleteSelected();
                break;
            case Key.Escape:
                _currentTool.Reset();
                _selectionService.ClearSelection();
                break;
        }
        RequestRedraw();
    }

    // ── 渲染数据访问（供 View 调用）────────────────────────────────────────

    public DrawingElement? GetPreviewElement() => _currentTool.PreviewElement;

    public Rect2D? GetSelectionRect() => _activeToolType == DrawingToolType.Select
        ? _selectTool.SelectionRect : null;

    public SnapResult? GetCurrentSnap() => _currentSnap;

    // ── 私有方法 ──────────────────────────────────────────────────────────

    private void OnToolChanged(DrawingToolType toolType)
    {
        _currentTool.Reset();
        ActiveToolType = toolType;
        _currentTool = toolType switch
        {
            DrawingToolType.Line             => _lineTool,
            DrawingToolType.Circle           => _circleTool,
            DrawingToolType.Rectangle        => _rectTool,
            DrawingToolType.Polyline         => _polylineTool,
            DrawingToolType.LinearDimension  => _dimensionTool,
            _                                => _selectTool
        };
    }

    private void BindToolEvents(IDrawingTool tool)
    {
        tool.ElementCreated += OnElementCreated;
    }

    private void OnElementCreated(object? sender, DrawingElement element)
    {
        if (Document == null) return;
        element.LayerId = Document.ActiveLayer.Id.ToString();
        var cmd = new AddElementCommand(element);
        _history.Execute(cmd, Document);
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
        var cmd = new DeleteElementsCommand(_selectionService.SelectedElements);
        _history.Execute(cmd, Document);
        _selectionService.ClearSelection();
    }

    private Point2D GetSnappedWorldPos(double screenX, double screenY)
    {
        var raw = Transform.ToWorld(screenX, screenY);
        if (Document == null) return raw;
        _currentSnap = _snapService.FindSnap(raw, Document.GetVisibleElements(),
            Transform.ScreenToWorldTolerance());
        return _currentSnap?.Point ?? raw;
    }

    private string GetSnapStatusMessage() => _currentSnap?.Mode switch
    {
        SnapMode.Endpoint    => "端点",
        SnapMode.Midpoint    => "中点",
        SnapMode.Center      => "圆心",
        SnapMode.Grid        => "网格",
        SnapMode.Perpendicular => "垂足",
        _ => ActiveToolType switch
        {
            DrawingToolType.Select          => "选择",
            DrawingToolType.Line            => _lineTool.IsActive ? "指定下一点（Shift=正交）" : "指定第一点",
            DrawingToolType.Circle          => _circleTool.IsActive ? "指定半径" : "指定圆心",
            DrawingToolType.Rectangle       => _rectTool.IsActive ? "指定对角点" : "指定第一个角点",
            DrawingToolType.Polyline        => _polylineTool.IsActive ? "指定下一点（右键结束）" : "指定第一点",
            DrawingToolType.LinearDimension => _dimensionTool.IsActive ? "指定第二点" : "指定第一点",
            _ => "就绪"
        }
    };

    private void RequestRedraw()
        => _events.GetEvent<RedrawRequestedEvent>().Publish();
}
