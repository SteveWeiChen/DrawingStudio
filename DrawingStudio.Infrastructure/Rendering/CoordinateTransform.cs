using DrawingStudio.Core.Models;

namespace DrawingStudio.Infrastructure.Rendering;

/// <summary>
/// 屏幕像素坐标 ↔ 图纸毫米坐标 双向转换。
/// 维护 ViewMatrix：平移(TX, TY) + 缩放(Scale)。
///
/// 屏幕坐标系：原点在控件左上角，向右/向下为正
/// 图纸坐标系：原点在纸张左上角，向右/向下为正，单位毫米
///
/// 缩放百分比基准：96 DPI 下 1mm = 3.7795px，此时 ZoomPercent = 100%
/// </summary>
public class CoordinateTransform
{
    // 96 DPI 下的自然比例：1mm 在屏幕上的像素数 = 96 / 25.4
    public const double NaturalScale = 96.0 / 25.4; // ≈ 3.7795 px/mm

    private double _scale = NaturalScale; // 默认 100%
    private double _tx = 40.0;            // 平移X（像素）
    private double _ty = 40.0;            // 平移Y（像素）

    public double Scale      => _scale;
    public double TranslateX => _tx;
    public double TranslateY => _ty;

    /// <summary>当前缩放百分比（100% = 屏幕上 1mm 显示为物理 1mm）</summary>
    public double ZoomPercent => _scale / NaturalScale * 100.0;

    public const double MinScale = NaturalScale * 0.05;  //  5%
    public const double MaxScale = NaturalScale * 50.0;  // 5000%

    // ── 坐标转换 ──────────────────────────────────────────────────────────

    /// <summary>图纸毫米 → 屏幕像素</summary>
    public (float X, float Y) ToScreen(double mmX, double mmY)
        => ((float)(mmX * _scale + _tx), (float)(mmY * _scale + _ty));

    public (float X, float Y) ToScreen(Point2D pt)
        => ToScreen(pt.X, pt.Y);

    public float ToScreenLength(double mmLength)
        => (float)(mmLength * _scale);

    /// <summary>屏幕像素 → 图纸毫米</summary>
    public Point2D ToWorld(double screenX, double screenY)
        => new((screenX - _tx) / _scale, (screenY - _ty) / _scale);

    public double ToWorldLength(double screenLength)
        => screenLength / _scale;

    // ── 视图操作 ──────────────────────────────────────────────────────────

    /// <summary>以屏幕锚点为中心缩放</summary>
    public void ZoomAt(double screenAnchorX, double screenAnchorY, double factor)
    {
        var newScale = Math.Clamp(_scale * factor, MinScale, MaxScale);
        if (Math.Abs(newScale - _scale) < 1e-10) return;

        // 保持锚点在视图中的位置不变
        _tx = screenAnchorX - (screenAnchorX - _tx) * (newScale / _scale);
        _ty = screenAnchorY - (screenAnchorY - _ty) * (newScale / _scale);
        _scale = newScale;
    }

    /// <summary>平移（像素偏移）</summary>
    public void Pan(double deltaX, double deltaY)
    {
        _tx += deltaX;
        _ty += deltaY;
    }

    /// <summary>重置到初始视图，纸张在视口中居中显示</summary>
    public void FitToPage(double pageWidthMm, double pageHeightMm,
        double viewportWidth, double viewportHeight, double padding = 48)
    {
        var scaleX = (viewportWidth  - padding * 2) / pageWidthMm;
        var scaleY = (viewportHeight - padding * 2) / pageHeightMm;
        _scale = Math.Min(scaleX, scaleY);
        _tx = (viewportWidth  - pageWidthMm  * _scale) / 2;
        _ty = (viewportHeight - pageHeightMm * _scale) / 2;
    }

    /// <summary>缩放到指定百分比，以视口中心为锚点</summary>
    public void ZoomToPercent(double percent, double viewportWidth, double viewportHeight)
    {
        var newScale = Math.Clamp(NaturalScale * percent / 100.0, MinScale, MaxScale);
        var anchorX = viewportWidth  / 2;
        var anchorY = viewportHeight / 2;
        _tx = anchorX - (anchorX - _tx) * (newScale / _scale);
        _ty = anchorY - (anchorY - _ty) * (newScale / _scale);
        _scale = newScale;
    }

    /// <summary>当前视图可见的图纸区域（毫米）</summary>
    public (Point2D TopLeft, Point2D BottomRight) GetVisibleWorldRect(
        double viewportWidth, double viewportHeight)
    {
        return (ToWorld(0, 0), ToWorld(viewportWidth, viewportHeight));
    }

    // ── 容差换算 ──────────────────────────────────────────────────────────

    /// <summary>将屏幕像素容差换算为图纸毫米容差（用于HitTest）</summary>
    public double ScreenToWorldTolerance(double screenPixels = 6)
        => screenPixels / _scale;
}
