using DrawingStudio.Core.Models;
using DrawingStudio.Core.Models.Elements;
using DrawingStudio.Core.Services;
using SkiaSharp;

namespace DrawingStudio.Infrastructure.Rendering;

/// <summary>
/// 主渲染器：使用 SkiaSharp 在 SKCanvas 上绘制整个图纸。
/// 每帧调用 Render()，按层次顺序绘制所有内容。
/// </summary>
public class DrawingRenderer : IDisposable
{
    private readonly ISnapService _snapService;
    private bool _disposed;

    // ── 背景 / 画布区域 ───────────────────────────────────────────────────
    private static readonly SKColor BgColor         = new(210, 213, 218); // 蓝灰色画布背景
    private static readonly SKColor PageBgColor      = SKColors.White;
    private static readonly SKColor PageBorderColor  = new(160, 160, 160);

    // ── 阴影（多层模拟 Word 风格）────────────────────────────────────────
    private readonly SKPaint _shadow1 = new()   // 大光晕
    {
        Color       = new SKColor(0, 0, 0, 22),
        Style       = SKPaintStyle.Fill,
        MaskFilter  = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 14f)
    };
    private readonly SKPaint _shadow2 = new()   // 贴边锐影
    {
        Color       = new SKColor(0, 0, 0, 45),
        Style       = SKPaintStyle.Fill,
        MaskFilter  = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 4f)
    };

    private readonly SKPaint _pageBgPaint = new()
    {
        Color = PageBgColor,
        Style = SKPaintStyle.Fill
    };
    private readonly SKPaint _pageBorderPaint = new()
    {
        Color       = PageBorderColor,
        StrokeWidth = 0.75f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true
    };

    // ── 图框 ─────────────────────────────────────────────────────────────
    private readonly SKPaint _frameOuterPaint = new()
    {
        Color       = SKColors.Black,
        StrokeWidth = 1.0f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true
    };
    private readonly SKPaint _frameInnerPaint = new()
    {
        Color       = SKColors.Black,
        StrokeWidth = 0.5f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true
    };
    private readonly SKPaint _frameTitleTextPaint = new()
    {
        Color     = SKColors.Black,
        TextSize  = 9f,
        Style     = SKPaintStyle.Fill,
        Typeface  = SKTypeface.FromFamilyName("Arial"),
        IsAntialias = true
    };

    // ── 标尺 ─────────────────────────────────────────────────────────────
    private const float RulerSize   = 20f;   // 标尺宽度（像素）
    private static readonly SKColor RulerBgColor   = new(245, 245, 248);
    private static readonly SKColor RulerTickColor = new(120, 120, 120);
    private static readonly SKColor RulerTextColor = new(80, 80, 80);
    private static readonly SKColor RulerBorderColor = new(180, 180, 180);

    private readonly SKPaint _rulerBgPaint = new()
    {
        Color = RulerBgColor,
        Style = SKPaintStyle.Fill
    };
    private readonly SKPaint _rulerTickPaint = new()
    {
        Color       = RulerTickColor,
        StrokeWidth = 0.75f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = false
    };
    private readonly SKPaint _rulerTextPaint = new()
    {
        Color       = RulerTextColor,
        TextSize    = 9f,
        Style       = SKPaintStyle.Fill,
        Typeface    = SKTypeface.FromFamilyName("Arial"),
        IsAntialias = true
    };
    private readonly SKPaint _rulerBorderPaint = new()
    {
        Color       = RulerBorderColor,
        StrokeWidth = 1f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = false
    };
    private readonly SKPaint _rulerOriginPaint = new()
    {
        Color = new SKColor(220, 220, 220),
        Style = SKPaintStyle.Fill
    };

    // ── 网格 ─────────────────────────────────────────────────────────────
    private readonly SKPaint _gridMinorPaint = new()  // 细网格（1mm）
    {
        Color       = new SKColor(200, 205, 212),
        StrokeWidth = 0.5f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = false
    };
    private readonly SKPaint _gridMajorPaint = new()  // 粗网格（5mm/10mm）
    {
        Color       = new SKColor(175, 180, 190),
        StrokeWidth = 0.75f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = false
    };

    // ── 选择框 ────────────────────────────────────────────────────────────
    private readonly SKPaint _selBoxFillPaint = new()
    {
        Color = new SKColor(100, 149, 237, 45),
        Style = SKPaintStyle.Fill
    };
    private readonly SKPaint _selBoxFillCrossPaint = new()  // 交叉选择（绿色）
    {
        Color = new SKColor(60, 180, 100, 45),
        Style = SKPaintStyle.Fill
    };
    private readonly SKPaint _selBoxBorderPaint = new()
    {
        Color       = new SKColor(100, 149, 237),
        StrokeWidth = 1f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true,
        PathEffect  = SKPathEffect.CreateDash(new float[] { 5f, 3f }, 0)
    };
    private readonly SKPaint _selBoxBorderCrossPaint = new()
    {
        Color       = new SKColor(60, 180, 100),
        StrokeWidth = 1f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true,
        PathEffect  = SKPathEffect.CreateDash(new float[] { 5f, 3f }, 0)
    };

    // ── 捕捉点 ────────────────────────────────────────────────────────────
    private readonly SKPaint _snapEndpointPaint = new()
    {
        Color       = new SKColor(255, 80, 80),
        StrokeWidth = 1.5f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true
    };
    private readonly SKPaint _snapMidpointPaint = new()
    {
        Color       = new SKColor(255, 165, 0),
        StrokeWidth = 1.5f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true
    };
    private readonly SKPaint _snapCenterPaint = new()
    {
        Color       = new SKColor(50, 180, 220),
        StrokeWidth = 1.5f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true
    };
    private readonly SKPaint _snapGridPaint = new()
    {
        Color       = new SKColor(140, 140, 140),
        StrokeWidth = 1f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true
    };

    // ── 预览 / 光标 ───────────────────────────────────────────────────────
    private readonly SKPaint _previewPaint = new()
    {
        Color       = new SKColor(60, 120, 220, 200),
        StrokeWidth = 1f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = true,
        PathEffect  = SKPathEffect.CreateDash(new float[] { 6f, 4f }, 0)
    };
    private readonly SKPaint _crosshairPaint = new()
    {
        Color       = new SKColor(100, 100, 100, 140),
        StrokeWidth = 0.75f,
        Style       = SKPaintStyle.Stroke,
        IsAntialias = false
    };

    // ── 是否显示标尺 ──────────────────────────────────────────────────────
    public bool ShowRulers { get; set; } = true;

    public DrawingRenderer(ISnapService snapService)
    {
        _snapService = snapService;
    }

    // ── 主渲染入口 ────────────────────────────────────────────────────────

    /// <param name="canvas">SkiaSharp 画布</param>
    /// <param name="document">图纸文档</param>
    /// <param name="transform">坐标变换</param>
    /// <param name="viewportW">视口宽度（像素）</param>
    /// <param name="viewportH">视口高度（像素）</param>
    /// <param name="previewElement">正在绘制中的预览图元（可为null）</param>
    /// <param name="selectionRect">正在框选的矩形（图纸坐标，可为null）</param>
    /// <param name="isCrossingSelection">是否为交叉选择（右向左拖动）</param>
    /// <param name="snapResult">当前捕捉结果（可为null）</param>
    /// <param name="cursorWorldPos">当前鼠标在图纸中的位置（用于十字线，可为null）</param>
    public void Render(
        SKCanvas canvas,
        DrawingDocument document,
        CoordinateTransform transform,
        float viewportW,
        float viewportH,
        DrawingElement? previewElement       = null,
        Rect2D?         selectionRect        = null,
        bool            isCrossingSelection  = false,
        SnapResult?     snapResult           = null,
        Point2D?        cursorWorldPos       = null)
    {
        // 标尺占用的偏移
        float rulerOffset = ShowRulers ? RulerSize : 0f;

        // ── 1. 画布背景 ──────────────────────────────────────────────────
        canvas.Clear(BgColor);

        // ── 2. 网格（画在纸张背后，仅在纸张区域内）──────────────────────
        if (_snapService.IsGridVisible)
        {
            canvas.Save();
            canvas.ClipRect(new SKRect(rulerOffset, rulerOffset, viewportW, viewportH));
            DrawGrid(canvas, transform, viewportW, viewportH);
            canvas.Restore();
        }

        // ── 3. 纸张阴影（两层）──────────────────────────────────────────
        var (px, py) = transform.ToScreen(0, 0);
        var pw = transform.ToScreenLength(document.PageSettings.PageWidth);
        var ph = transform.ToScreenLength(document.PageSettings.PageHeight);
        var pageRect = new SKRect(px, py, px + pw, py + ph);

        canvas.DrawRect(pageRect.Left + 6, pageRect.Top + 6,
            pageRect.Width, pageRect.Height, _shadow1);
        canvas.DrawRect(pageRect.Left + 3, pageRect.Top + 3,
            pageRect.Width, pageRect.Height, _shadow2);

        // ── 4. 纸张白色背景 ──────────────────────────────────────────────
        canvas.DrawRect(pageRect, _pageBgPaint);
        canvas.DrawRect(pageRect, _pageBorderPaint);

        // ── 5. 图框 ──────────────────────────────────────────────────────
        DrawPageFrame(canvas, transform, document.PageSettings, document.Title);

        // ── 6. 图元（按图层顺序）────────────────────────────────────────
        foreach (var layer in document.Layers.Where(l => l.IsVisible))
        {
            var layerElements = document.Elements
                .Where(e => e.LayerId == layer.Id.ToString() && e.IsVisible);
            foreach (var elem in layerElements)
                DrawElement(canvas, elem, transform, layer);
        }

        // ── 7. 预览图元 ──────────────────────────────────────────────────
        if (previewElement != null)
            DrawElementWithPaint(canvas, previewElement, transform, _previewPaint);

        // ── 8. 框选矩形 ──────────────────────────────────────────────────
        if (selectionRect.HasValue)
            DrawSelectionRect(canvas, selectionRect.Value, transform, isCrossingSelection);

        // ── 9. 捕捉点标记 ────────────────────────────────────────────────
        if (snapResult != null)
            DrawSnapMarker(canvas, snapResult, transform);

        // ── 10. 十字光标线（绘图工具激活时）─────────────────────────────
        if (cursorWorldPos.HasValue)
            DrawCrosshair(canvas, cursorWorldPos.Value, transform, viewportW, viewportH, rulerOffset);

        // ── 11. 标尺（最后绘制，盖在所有内容上）─────────────────────────
        if (ShowRulers)
            DrawRulers(canvas, transform, viewportW, viewportH, document.PageSettings, cursorWorldPos);
    }

    // ── 网格 ──────────────────────────────────────────────────────────────

    private void DrawGrid(SKCanvas canvas, CoordinateTransform t, float vpW, float vpH)
    {
        // 根据缩放级别自适应网格间距
        // 屏幕上每格至少 4px 才画，间距优先选 1/2/5/10/20/50mm
        double[] candidates = { 1, 2, 5, 10, 20, 50, 100 };
        double minorSpacing = candidates.FirstOrDefault(s => t.ToScreenLength(s) >= 4, 100);
        double majorSpacing = candidates.FirstOrDefault(s => t.ToScreenLength(s) >= 40, 100);

        var (tl, br) = t.GetVisibleWorldRect(vpW, vpH);
        var startX = Math.Floor(tl.X / minorSpacing) * minorSpacing;
        var startY = Math.Floor(tl.Y / minorSpacing) * minorSpacing;

        // 细线
        if (t.ToScreenLength(minorSpacing) >= 4)
        {
            for (var x = startX; x <= br.X; x += minorSpacing)
            {
                var isMajor = Math.Abs(x % majorSpacing) < minorSpacing * 0.01;
                if (isMajor) continue; // major 单独画
                var (sx, _) = t.ToScreen(x, 0);
                canvas.DrawLine(sx, 0, sx, vpH, _gridMinorPaint);
            }
            for (var y = startY; y <= br.Y; y += minorSpacing)
            {
                var isMajor = Math.Abs(y % majorSpacing) < minorSpacing * 0.01;
                if (isMajor) continue;
                var (_, sy) = t.ToScreen(0, y);
                canvas.DrawLine(0, sy, vpW, sy, _gridMinorPaint);
            }
        }

        // 粗线
        var majorStart = Math.Floor(tl.X / majorSpacing) * majorSpacing;
        for (var x = majorStart; x <= br.X; x += majorSpacing)
        {
            var (sx, _) = t.ToScreen(x, 0);
            canvas.DrawLine(sx, 0, sx, vpH, _gridMajorPaint);
        }
        majorStart = Math.Floor(tl.Y / majorSpacing) * majorSpacing;
        for (var y = majorStart; y <= br.Y; y += majorSpacing)
        {
            var (_, sy) = t.ToScreen(0, y);
            canvas.DrawLine(0, sy, vpW, sy, _gridMajorPaint);
        }
    }

    // ── 图框 ──────────────────────────────────────────────────────────────

    private void DrawPageFrame(SKCanvas canvas, CoordinateTransform t,
        PageSettings page, string docTitle)
    {
        // 外框线（纸张内 5mm）
        DrawMmRect(canvas, t, 5, 5, page.PageWidth - 5, page.PageHeight - 5, _frameOuterPaint);

        // 内框线（图形绘制边界）
        DrawMmRect(canvas, t,
            page.MarginLeft, page.MarginTop,
            page.PageWidth  - page.MarginRight,
            page.PageHeight - page.MarginBottom,
            _frameInnerPaint);

        // 标题栏（右下角）
        double tbW = Math.Min(180, page.DrawableWidth * 0.5);
        double tbH = 40;
        double tbLeft   = page.PageWidth  - page.MarginRight  - tbW;
        double tbTop    = page.PageHeight - page.MarginBottom - tbH;
        double tbRight  = page.PageWidth  - page.MarginRight;
        double tbBottom = page.PageHeight - page.MarginBottom;

        DrawMmRect(canvas, t, tbLeft, tbTop, tbRight, tbBottom, _frameInnerPaint);

        // 标题栏内横向分隔线（每 10mm 一行）
        for (double y = tbTop + 10; y < tbBottom; y += 10)
            DrawMmLine(canvas, t, tbLeft, y, tbRight, y, _frameInnerPaint);

        // 纵向分隔（左 1/3 放图名，右 2/3 放公司/比例等）
        double splitX = tbLeft + tbW * 0.35;
        DrawMmLine(canvas, t, splitX, tbTop, splitX, tbBottom, _frameInnerPaint);

        // 图名文字（如果比例足够大才显示）
        if (t.ToScreenLength(1) > 0.8f)
        {
            DrawMmText(canvas, t, tbLeft + 2, tbTop + 8, docTitle, _frameTitleTextPaint);
            DrawMmText(canvas, t, splitX + 2, tbTop + 8, "比例:", _frameTitleTextPaint);
            DrawMmText(canvas, t, splitX + 2, tbTop + 18, "1:1", _frameTitleTextPaint);
            DrawMmText(canvas, t, tbLeft + 2, tbTop + 18, "设计:", _frameTitleTextPaint);
            DrawMmText(canvas, t, tbLeft + 2, tbTop + 28, "日期:", _frameTitleTextPaint);
        }

        // 对中标记（四条边中点处的小三角）
        DrawCenterMarks(canvas, t, page);
    }

    private void DrawCenterMarks(SKCanvas canvas, CoordinateTransform t, PageSettings page)
    {
        const float markLen = 5f; // 像素

        void Mark(double mmX, double mmY, bool horizontal)
        {
            var (sx, sy) = t.ToScreen(mmX, mmY);
            if (horizontal)
            {
                canvas.DrawLine(sx - markLen, sy, sx + markLen, sy, _frameInnerPaint);
                canvas.DrawLine(sx, sy - markLen / 2, sx - markLen, sy, _frameInnerPaint);
                canvas.DrawLine(sx, sy - markLen / 2, sx + markLen, sy, _frameInnerPaint);
            }
            else
            {
                canvas.DrawLine(sx, sy - markLen, sx, sy + markLen, _frameInnerPaint);
                canvas.DrawLine(sx - markLen / 2, sy, sx, sy - markLen, _frameInnerPaint);
                canvas.DrawLine(sx - markLen / 2, sy, sx, sy + markLen, _frameInnerPaint);
            }
        }

        Mark(page.PageWidth / 2, 5, false);                    // 顶
        Mark(page.PageWidth / 2, page.PageHeight - 5, false);  // 底
        Mark(5, page.PageHeight / 2, true);                    // 左
        Mark(page.PageWidth - 5, page.PageHeight / 2, true);   // 右
    }

    // ── 标尺 ──────────────────────────────────────────────────────────────

    private void DrawRulers(SKCanvas canvas, CoordinateTransform t,
        float vpW, float vpH, PageSettings page, Point2D? cursorMm)
    {
        float rs = RulerSize;

        // 背景
        canvas.DrawRect(0, 0, vpW, rs, _rulerBgPaint);       // 顶部水平标尺
        canvas.DrawRect(0, 0, rs, vpH, _rulerBgPaint);       // 左侧垂直标尺
        canvas.DrawRect(0, 0, rs, rs, _rulerOriginPaint);    // 左上角方块

        // 自适应刻度间距（屏幕上至少 40px 一个大刻度）
        double[] majors = { 1, 2, 5, 10, 20, 50, 100, 200 };
        double majorMm  = majors.FirstOrDefault(m => t.ToScreenLength(m) >= 40, 200);
        double minorMm  = majorMm / 5;

        var (tl, br) = t.GetVisibleWorldRect(vpW, vpH);

        // 水平标尺刻度
        var startX = Math.Floor(tl.X / minorMm) * minorMm;
        for (var xMm = startX; xMm <= br.X + minorMm; xMm += minorMm)
        {
            var (sx, _) = t.ToScreen(xMm, 0);
            if (sx < rs || sx > vpW) continue;

            bool isMajor = Math.Abs(xMm % majorMm) < minorMm * 0.01;
            float tickH = isMajor ? rs * 0.55f : rs * 0.3f;

            canvas.DrawLine(sx, rs - tickH, sx, rs, _rulerTickPaint);

            if (isMajor && t.ToScreenLength(majorMm) > 20)
            {
                var label = FormatRulerLabel(xMm);
                canvas.DrawText(label, sx + 2, rs * 0.58f, _rulerTextPaint);
            }
        }

        // 垂直标尺刻度
        var startY = Math.Floor(tl.Y / minorMm) * minorMm;
        for (var yMm = startY; yMm <= br.Y + minorMm; yMm += minorMm)
        {
            var (_, sy) = t.ToScreen(0, yMm);
            if (sy < rs || sy > vpH) continue;

            bool isMajor = Math.Abs(yMm % majorMm) < minorMm * 0.01;
            float tickW = isMajor ? rs * 0.55f : rs * 0.3f;

            canvas.DrawLine(rs - tickW, sy, rs, sy, _rulerTickPaint);

            if (isMajor && t.ToScreenLength(majorMm) > 20)
            {
                canvas.Save();
                canvas.Translate(rs * 0.58f, sy - 2);
                canvas.RotateDegrees(-90);
                canvas.DrawText(FormatRulerLabel(yMm), 0, 0, _rulerTextPaint);
                canvas.Restore();
            }
        }

        // 鼠标位置指示线（蓝色短线）
        if (cursorMm.HasValue)
        {
            using var cursorPaint = new SKPaint
            {
                Color       = new SKColor(0, 120, 215, 180),
                StrokeWidth = 1.5f,
                Style       = SKPaintStyle.Stroke
            };
            var (cx, cy) = t.ToScreen(cursorMm.Value);
            canvas.DrawLine(cx, 0,  cx, rs, cursorPaint);  // 水平标尺上的竖线
            canvas.DrawLine(0, cy,  rs, cy, cursorPaint);  // 垂直标尺上的横线
        }

        // 标尺边框
        canvas.DrawLine(0, rs, vpW, rs, _rulerBorderPaint);    // 水平标尺下边
        canvas.DrawLine(rs, 0, rs, vpH, _rulerBorderPaint);    // 垂直标尺右边
        canvas.DrawRect(0, 0, rs, rs, _rulerBorderPaint);      // 原点方块边框
    }

    private static string FormatRulerLabel(double mm)
    {
        if (Math.Abs(mm) >= 1000) return $"{mm / 1000:F0}m";
        if (Math.Abs(mm) < 0.01)  return "0";
        if (mm == Math.Floor(mm)) return ((int)mm).ToString();
        return $"{mm:G4}";
    }

    // ── 十字光标 ──────────────────────────────────────────────────────────

    private void DrawCrosshair(SKCanvas canvas, Point2D worldPos,
        CoordinateTransform t, float vpW, float vpH, float rulerOffset)
    {
        var (sx, sy) = t.ToScreen(worldPos);
        canvas.DrawLine(rulerOffset, sy, vpW, sy, _crosshairPaint);
        canvas.DrawLine(sx, rulerOffset, sx, vpH, _crosshairPaint);
    }

    // ── 图元绘制 ──────────────────────────────────────────────────────────

    private void DrawElement(SKCanvas canvas, DrawingElement elem,
        CoordinateTransform t, DrawingLayer layer)
    {
        using var paint = CreatePaint(elem, layer, t);
        DrawElementWithPaint(canvas, elem, t, paint);

        // 选中状态高亮（蓝色外描边）
        if (elem.IsSelected)
        {
            using var selPaint = new SKPaint
            {
                Color       = new SKColor(65, 130, 255, 200),
                StrokeWidth = paint.StrokeWidth + t.ToScreenLength(0.3f),
                Style       = SKPaintStyle.Stroke,
                IsAntialias = true
            };
            DrawElementWithPaint(canvas, elem, t, selPaint);

            // 控制点（端点小方框）
            DrawControlPoints(canvas, elem, t);
        }
    }

    private static void DrawControlPoints(SKCanvas canvas, DrawingElement elem, CoordinateTransform t)
    {
        using var cpPaint = new SKPaint
        {
            Color       = new SKColor(65, 130, 255),
            Style       = SKPaintStyle.Stroke,
            StrokeWidth = 1.2f,
            IsAntialias = true
        };
        using var cpFillPaint = new SKPaint
        {
            Color = SKColors.White,
            Style = SKPaintStyle.Fill
        };

        var pts = GetControlPoints(elem);
        const float sz = 4f;
        foreach (var pt in pts)
        {
            var (sx, sy) = t.ToScreen(pt);
            var r = new SKRect(sx - sz, sy - sz, sx + sz, sy + sz);
            canvas.DrawRect(r, cpFillPaint);
            canvas.DrawRect(r, cpPaint);
        }
    }

    private static IEnumerable<Point2D> GetControlPoints(DrawingElement elem) => elem switch
    {
        LineElement l      => new[] { l.Start, l.End },
        CircleElement c    => new[] { c.Center },
        RectangleElement r => new[]
        {
            r.TopLeft,
            new Point2D(r.TopLeft.X + r.Width, r.TopLeft.Y),
            new Point2D(r.TopLeft.X + r.Width, r.TopLeft.Y + r.Height),
            new Point2D(r.TopLeft.X, r.TopLeft.Y + r.Height)
        },
        PolylineElement p  => p.Points.ToArray(),
        _                  => Array.Empty<Point2D>()
    };

    private void DrawElementWithPaint(SKCanvas canvas, DrawingElement elem,
        CoordinateTransform t, SKPaint paint)
    {
        switch (elem)
        {
            case LineElement line:             DrawLine(canvas, line, t, paint);               break;
            case CircleElement circle:         DrawCircle(canvas, circle, t, paint);           break;
            case ArcElement arc:               DrawArc(canvas, arc, t, paint);                 break;
            case RectangleElement rect:        DrawRectangle(canvas, rect, t, paint);          break;
            case PolylineElement poly:         DrawPolyline(canvas, poly, t, paint);           break;
            case TextElement text:             DrawText(canvas, text, t, paint);               break;
            case LinearDimensionElement dim:   DrawLinearDimension(canvas, dim, t, paint);     break;
        }
    }

    private static void DrawLine(SKCanvas c, LineElement e, CoordinateTransform t, SKPaint p)
    {
        var (x1, y1) = t.ToScreen(e.Start);
        var (x2, y2) = t.ToScreen(e.End);
        c.DrawLine(x1, y1, x2, y2, p);
    }

    private static void DrawCircle(SKCanvas c, CircleElement e, CoordinateTransform t, SKPaint p)
    {
        var (cx, cy) = t.ToScreen(e.Center);
        c.DrawCircle(cx, cy, t.ToScreenLength(e.Radius), p);
    }

    private static void DrawArc(SKCanvas c, ArcElement e, CoordinateTransform t, SKPaint p)
    {
        var (cx, cy) = t.ToScreen(e.Center);
        var r = t.ToScreenLength(e.Radius);
        var sweepAngle = (float)(e.EndAngle - e.StartAngle);
        if (sweepAngle <= 0) sweepAngle += 360;
        c.DrawArc(new SKRect(cx - r, cy - r, cx + r, cy + r),
            (float)e.StartAngle, sweepAngle, false, p);
    }

    private static void DrawRectangle(SKCanvas c, RectangleElement e,
        CoordinateTransform t, SKPaint p)
    {
        var (sx, sy) = t.ToScreen(e.TopLeft);
        var sw = t.ToScreenLength(e.Width);
        var sh = t.ToScreenLength(e.Height);
        if (e.IsFilled && e.FillColor != null)
        {
            using var fill = new SKPaint { Color = ParseColor(e.FillColor), Style = SKPaintStyle.Fill };
            c.DrawRect(sx, sy, sw, sh, fill);
        }
        c.DrawRect(sx, sy, sw, sh, p);
    }

    private static void DrawPolyline(SKCanvas c, PolylineElement e,
        CoordinateTransform t, SKPaint p)
    {
        if (e.Points.Count < 2) return;
        using var path = new SKPath();
        var (sx, sy) = t.ToScreen(e.Points[0]);
        path.MoveTo(sx, sy);
        for (int i = 1; i < e.Points.Count; i++)
        {
            var (px, py) = t.ToScreen(e.Points[i]);
            path.LineTo(px, py);
        }
        if (e.IsClosed) path.Close();
        c.DrawPath(path, p);
    }

    private static void DrawText(SKCanvas c, TextElement e, CoordinateTransform t, SKPaint p)
    {
        var (sx, sy) = t.ToScreen(e.Position);
        var fontSize = Math.Max(t.ToScreenLength(e.FontSize), 6f);
        using var tp = p.Clone();
        tp.TextSize  = fontSize;
        tp.Style     = SKPaintStyle.Fill;
        tp.Typeface  = SKTypeface.FromFamilyName(e.FontFamily);
        c.Save();
        c.Translate(sx, sy);
        c.RotateDegrees((float)e.Rotation);
        c.DrawText(e.Content, 0, 0, tp);
        c.Restore();
    }

    private static void DrawLinearDimension(SKCanvas c, LinearDimensionElement e,
        CoordinateTransform t, SKPaint p)
    {
        var (x1, y1) = t.ToScreen(e.MeasurePoint1);
        var (x2, y2) = t.ToScreen(e.MeasurePoint2);
        var off = t.ToScreenLength(e.Offset);
        const float ext = 3f;

        // 引出线
        c.DrawLine(x1, y1, x1, y1 - off - ext, p);
        c.DrawLine(x2, y2, x2, y2 - off - ext, p);
        // 标注线
        c.DrawLine(x1, y1 - off, x2, y2 - off, p);
        // 箭头
        DrawArrowhead(c, x1, y1 - off,  1, p);
        DrawArrowhead(c, x2, y2 - off, -1, p);
        // 文字
        var midX = (x1 + x2) / 2;
        using var tp = p.Clone();
        tp.TextSize  = Math.Max(t.ToScreenLength(e.TextSize), 8f);
        tp.Style     = SKPaintStyle.Fill;
        tp.TextAlign = SKTextAlign.Center;
        // 文字背景白底
        using var bgPaint = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill };
        var textWidth = tp.MeasureText(e.DisplayText);
        c.DrawRect(midX - textWidth / 2 - 2, y1 - off - tp.TextSize - 3,
                   textWidth + 4, tp.TextSize + 2, bgPaint);
        c.DrawText(e.DisplayText, midX, y1 - off - 4, tp);
    }

    private static void DrawArrowhead(SKCanvas c, float x, float y, int dir, SKPaint p)
    {
        const float len = 6f;
        const float wid = 2.5f;
        c.DrawLine(x, y, x + dir * len, y - wid, p);
        c.DrawLine(x, y, x + dir * len, y + wid, p);
    }

    // ── 框选矩形 ──────────────────────────────────────────────────────────

    private void DrawSelectionRect(SKCanvas canvas, Rect2D rect,
        CoordinateTransform t, bool isCrossing)
    {
        var (sx, sy) = t.ToScreen(rect.X, rect.Y);
        var sw = t.ToScreenLength(rect.Width);
        var sh = t.ToScreenLength(rect.Height);
        canvas.DrawRect(sx, sy, sw, sh, isCrossing ? _selBoxFillCrossPaint : _selBoxFillPaint);
        canvas.DrawRect(sx, sy, sw, sh, isCrossing ? _selBoxBorderCrossPaint : _selBoxBorderPaint);
    }

    // ── 捕捉标记 ──────────────────────────────────────────────────────────

    private void DrawSnapMarker(SKCanvas canvas, SnapResult snap, CoordinateTransform t)
    {
        var (sx, sy) = t.ToScreen(snap.Point);
        const float sz = 7f;

        var paint = snap.Mode switch
        {
            SnapMode.Endpoint => _snapEndpointPaint,
            SnapMode.Midpoint => _snapMidpointPaint,
            SnapMode.Center   => _snapCenterPaint,
            _                 => _snapGridPaint
        };

        switch (snap.Mode)
        {
            case SnapMode.Endpoint:
                canvas.DrawRect(sx - sz, sy - sz, sz * 2, sz * 2, paint);
                break;
            case SnapMode.Midpoint:
                using (var path = new SKPath())
                {
                    path.MoveTo(sx, sy - sz);
                    path.LineTo(sx + sz, sy + sz);
                    path.LineTo(sx - sz, sy + sz);
                    path.Close();
                    canvas.DrawPath(path, paint);
                }
                break;
            case SnapMode.Center:
                canvas.DrawCircle(sx, sy, sz, paint);
                canvas.DrawLine(sx - sz - 2, sy, sx + sz + 2, sy, paint);
                canvas.DrawLine(sx, sy - sz - 2, sx, sy + sz + 2, paint);
                break;
            default:
                canvas.DrawLine(sx - sz, sy, sx + sz, sy, paint);
                canvas.DrawLine(sx, sy - sz, sx, sy + sz, paint);
                break;
        }
    }

    // ── 辅助 ─────────────────────────────────────────────────────────────

    private void DrawMmRect(SKCanvas canvas, CoordinateTransform t,
        double x1mm, double y1mm, double x2mm, double y2mm, SKPaint paint)
    {
        var (sx1, sy1) = t.ToScreen(x1mm, y1mm);
        var (sx2, sy2) = t.ToScreen(x2mm, y2mm);
        canvas.DrawRect(sx1, sy1, sx2 - sx1, sy2 - sy1, paint);
    }

    private void DrawMmLine(SKCanvas canvas, CoordinateTransform t,
        double x1mm, double y1mm, double x2mm, double y2mm, SKPaint paint)
    {
        var (sx1, sy1) = t.ToScreen(x1mm, y1mm);
        var (sx2, sy2) = t.ToScreen(x2mm, y2mm);
        canvas.DrawLine(sx1, sy1, sx2, sy2, paint);
    }

    private void DrawMmText(SKCanvas canvas, CoordinateTransform t,
        double xmm, double ymm, string text, SKPaint paint)
    {
        var (sx, sy) = t.ToScreen(xmm, ymm);
        var scaledPaint = paint.Clone();
        scaledPaint.TextSize = Math.Max(t.ToScreenLength(3.5f), 7f);
        canvas.DrawText(text, sx, sy, scaledPaint);
        scaledPaint.Dispose();
    }

    // ── 画笔工厂 ─────────────────────────────────────────────────────────

    private static SKPaint CreatePaint(DrawingElement elem, DrawingLayer layer,
        CoordinateTransform t)
    {
        var colorStr   = elem.Color     ?? layer.Color;
        var lineWidthMm = elem.LineWidth ?? layer.LineWidth;
        // 线宽最小 0.5px，始终按屏幕像素计（不随缩放变厚）
        var strokePx = Math.Max(t.ToScreenLength(lineWidthMm), 0.5f);

        return new SKPaint
        {
            Color       = ParseColor(colorStr),
            StrokeWidth = (float)strokePx,
            Style       = SKPaintStyle.Stroke,
            IsAntialias = true,
            StrokeCap   = SKStrokeCap.Round,
            StrokeJoin  = SKStrokeJoin.Round
        };
    }

    private static SKColor ParseColor(string hex)
    {
        try { return SKColor.Parse(hex); }
        catch { return SKColors.Black; }
    }

    // ── IDisposable ────────────────────────────────────────────────────────

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _shadow1.Dispose(); _shadow2.Dispose();
        _pageBgPaint.Dispose(); _pageBorderPaint.Dispose();
        _frameOuterPaint.Dispose(); _frameInnerPaint.Dispose();
        _frameTitleTextPaint.Dispose();
        _rulerBgPaint.Dispose(); _rulerTickPaint.Dispose();
        _rulerTextPaint.Dispose(); _rulerBorderPaint.Dispose(); _rulerOriginPaint.Dispose();
        _gridMinorPaint.Dispose(); _gridMajorPaint.Dispose();
        _selBoxFillPaint.Dispose(); _selBoxFillCrossPaint.Dispose();
        _selBoxBorderPaint.Dispose(); _selBoxBorderCrossPaint.Dispose();
        _snapEndpointPaint.Dispose(); _snapMidpointPaint.Dispose();
        _snapCenterPaint.Dispose(); _snapGridPaint.Dispose();
        _previewPaint.Dispose(); _crosshairPaint.Dispose();
    }
}
