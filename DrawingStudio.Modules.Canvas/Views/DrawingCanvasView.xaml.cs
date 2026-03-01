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
    private IEventAggregator? _events;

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

        _vm.Renderer.Render(
            e.Surface.Canvas,
            _vm.Document,
            _vm.Transform,
            e.Info.Width,
            e.Info.Height,
            _vm.GetPreviewElement(),
            _vm.GetSelectionRect(),
            _vm.GetCurrentSnap());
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
            e.Handled = true;
        }
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        SkElement.CaptureMouse();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var pos = e.GetPosition(SkElement);
        _vm?.OnMouseMove(pos.X, pos.Y, Keyboard.Modifiers);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        SkElement.ReleaseMouseCapture();
        var pos = e.GetPosition(SkElement);
        _vm?.OnMouseUp(pos.X, pos.Y, e.ChangedButton, Keyboard.Modifiers);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        // F = 适合页面
        if (e.Key == Key.F && _vm?.Document != null)
        {
            _vm.Transform.FitToPage(
                _vm.Document.PageSettings.PageWidth,
                _vm.Document.PageSettings.PageHeight,
                ActualWidth, ActualHeight);
            SkElement.InvalidateVisual();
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
}
