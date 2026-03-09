using DrawingStudio.Core.Events;
using DrawingStudio.Modules.Canvas.ViewModels;
using Prism.Events;
using SkiaSharp.Views.Desktop;
using System.Windows;
using System.Windows.Input;

namespace DrawingStudio.Modules.Canvas.Views;

public partial class DrawingCanvasView : System.Windows.Controls.UserControl
{
    private DrawingCanvasViewModel? _vm;
    private IEventAggregator?       _events;

    // ── 光标资源（提前缓存）─────────────────────────────────────────────
    private static readonly Cursor CursorCrosshair = Cursors.Cross;
    private static readonly Cursor CursorArrow     = Cursors.Arrow;
    private static readonly Cursor CursorPan       = Cursors.SizeAll;
    private static readonly Cursor CursorPanGrab   = Cursors.Hand;

    public DrawingCanvasView(DrawingCanvasViewModel viewModel, IEventAggregator eventAggregator)
    {
        InitializeComponent();
        _vm     = viewModel;
        _events = eventAggregator;
        DataContext = viewModel;

        // 订阅重绘请求
        _events.GetEvent<RedrawRequestedEvent>()
            .Subscribe(() => SkElement.InvalidateVisual(), ThreadOption.UIThread);

        Loaded += (_, _) =>
        {
            Keyboard.Focus(this);
            _vm.OnViewportSizeChanged(ActualWidth, ActualHeight);
        };
    }

    // ── SkiaSharp 渲染回调 ─────────────────────────────────────────────────

    private void OnPaintSurface(object sender, SKPaintSurfaceEventArgs e)
    {
        if (_vm?.Document == null) return;

        var (selRect, isCrossing) = _vm.GetSelectionInfo();

        _vm.Renderer.Render(
            canvas:              e.Surface.Canvas,
            document:            _vm.Document,
            transform:           _vm.Transform,
            viewportW:           e.Info.Width,
            viewportH:           e.Info.Height,
            previewElement:      _vm.GetPreviewElement(),
            selectionRect:       selRect,
            isCrossingSelection: isCrossing,
            snapResult:          _vm.GetCurrentSnap(),
            cursorWorldPos:      _vm.ShowCrosshair ? _vm.GetCursorWorldPos() : null);
    }

    // ── WPF 事件 → ViewModel ──────────────────────────────────────────────

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var pos = e.GetPosition(SkElement);
        _vm?.OnMouseWheel(pos.X, pos.Y, e.Delta);
        e.Handled = true;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        SkElement.Focus();
        var pos = e.GetPosition(SkElement);
        _vm?.OnMouseDown(pos.X, pos.Y, e.ChangedButton, Keyboard.Modifiers);

        if (e.ChangedButton == MouseButton.Middle)
        {
            SkElement.CaptureMouse();
            SkElement.Cursor = CursorPanGrab;
            e.Handled = true;
        }
        else if (e.ChangedButton == MouseButton.Left)
        {
            SkElement.CaptureMouse();
        }
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var pos = e.GetPosition(SkElement);
        _vm?.OnMouseMove(pos.X, pos.Y, Keyboard.Modifiers);
        UpdateCursor(e);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        SkElement.ReleaseMouseCapture();
        var pos = e.GetPosition(SkElement);
        _vm?.OnMouseUp(pos.X, pos.Y, e.ChangedButton, Keyboard.Modifiers);

        if (e.ChangedButton == MouseButton.Middle)
            UpdateCursor(null);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        // F = 适合页面
        if (e.Key == Key.F)
        {
            _vm?.FitToPage();
            e.Handled = true;
            return;
        }
        _vm?.OnKeyDown(e.Key);
        e.Handled = true;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _vm?.OnViewportSizeChanged(e.NewSize.Width, e.NewSize.Height);
    }

    // ── 光标管理 ──────────────────────────────────────────────────────────

    private void UpdateCursor(MouseEventArgs? e)
    {
        if (_vm == null) return;

        // 中键平移时用手形光标
        if (e != null && e.MiddleButton == MouseButtonState.Pressed)
        {
            SkElement.Cursor = CursorPanGrab;
            return;
        }

        // 绘图工具时用十字光标，选择工具用箭头
        SkElement.Cursor = _vm.ActiveToolType == DrawingToolType.Select
            ? CursorArrow
            : CursorCrosshair;
    }
}
