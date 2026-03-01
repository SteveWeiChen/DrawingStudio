using DrawingStudio.Core.Models;
using DrawingStudio.Core.Models.Elements;
using DrawingStudio.Core.Services;
using SkiaSharp;

namespace DrawingStudio.Infrastructure.Rendering;

/// <summary>
/// 主渲染器：使用 SkiaSharp 在 SKCanvas 上绘制整个图纸。
/// 每帧调用 Render()，按层次顺序绘制所有内容。
/// </summary>
public class DrawingRenderer
{
    private readonly ISnapService _snapService;

    // ── 画笔缓存（避免每帧创建）──────────────────────────────────────────
    private readonly SKPaint _gridPaint = new()
    {
        Color = new SKColor(220, 220, 220),
        StrokeWidth = 0.5f,
        Style = SKPaintStyle.Stroke,
        IsAntialias = false
    };

    private readonly SKPaint _pageBgPaint = new()
    {
        Color = SKColors.White,
        Style = SKPaintStyle.Fill
    };

    private readonly SKPaint _pageBorderPaint = new()
    {
        Color = new SKColor(100, 100, 100),
        StrokeWidth = 1f,
        Style = SKPaintStyle.Stroke,
        IsAntialias = true
    };

    private readonly SKPaint _frameOuterPaint = new()
    {
        Color = SKColors.Black,
        StrokeWidth = 0.7f,
        Style = SKPaintStyle.Stroke,
        IsAntialias = true
    };

    private readonly SKPaint _frameInnerPaint = new()
    {
        Color = SKColors.Black,
        StrokeWidth = 0.35f,
        Style = SKPaintStyle.Stroke,
        IsAntialias = true
    };

    private readonly SKPaint _shadowPaint = new()
    {
        Color = new SKColor(0, 0, 0, 40),
        Style = SKPaintStyle.Fill,
        MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 8f)
    };

    private readonly SKPaint _selectionBoxPaint = new()
    {
        Color = new SKColor(100, 149, 237, 60),
        Style = SKPaintStyle.Fill,
        IsAntialias = true
    };

    private readonly SKPaint _selectionBoxBorderPaint = new()
    {
        Color = new SKColor(100, 149, 237),
        StrokeWidth = 1f,
        Style = SKPaintStyle.Stroke,
        IsAntialias = true,
        PathEffect = SKPathEffect.CreateDash([4f, 3f], 0)
    };

    private readonly SKPaint _snapPointPaint = new()
    {
        Color = new SKColor(255, 165, 0),
        StrokeWidth = 1.5f,
        Style = SKPaintStyle.Stroke,
        IsAntialias = true
    };

    private readonly SKPaint _previewPaint = new()
    {
        Color = new SKColor(80, 80, 80, 180),
        StrokeWidth = 1f,
        Style = SKPaintStyle.Stroke,
        IsAntialias = true,
        PathEffect = SKPathEffect.CreateDash([6f, 4f], 0)
    };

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
    /// <param name="snapResult">当前捕捉结果（可为null）</param>
    public void Render(
        SKCanvas canvas,
        DrawingDocument document,
        CoordinateTransform transform,
        float viewportW,
        float viewportH,
        DrawingElement? previewElement = null,
        Rect2D? selectionRect = null,
        SnapResult? snapResult = null)
    {
        // 背景
        canvas.Clear(new SKColor(240, 240, 240));

        // 1. 网格
        if (_snapService.IsGridVisible)
            DrawGrid(canvas, transform, viewportW, viewportH, document.PageSettings);

        // 2. 纸张阴影
        DrawPageShadow(canvas, transform, document.PageSettings);

        // 3. 纸张背景
        DrawPageBackground(canvas, transform, document.PageSettings);

        // 4. 图框
        DrawPageFrame(canvas, transform, document.PageSettings);

        // 5. 按图层顺序绘制图元
        foreach (var layer in document.Layers.Where(l => l.IsVisible))
        {
            var layerElements = document.Elements
                .Where(e => e.LayerId == layer.Id.ToString() && e.IsVisible);

            foreach (var elem in layerElements)
                DrawElement(canvas, elem, transform, layer);
        }

        // 6. 预览图元（当前正在画的线等）
        if (previewElement != null)
            DrawElementWithPaint(canvas, previewElement, transform, _previewPaint);

        // 7. 框选矩形
        if (selectionRect.HasValue)
            DrawSelectionRect(canvas, selectionRect.Value, transform);

        // 8. 捕捉点标记
        if (snapResult != null)
            DrawSnapMarker(canvas, snapResult, transform);
    }

    // ── 网格 ──────────────────────────────────────────────────────────────

    private void DrawGrid(SKCanvas canvas, CoordinateTransform t,
        float vpW, float vpH, PageSettings page)
    {
        var spacing = t.ToScreenLength(_snapService.GridSpacing);
        if (spacing < 4) return; // 太密就不画

        var (tl, br) = t.GetVisibleWorldRect(vpW, vpH);

        var startX = Math.Floor(tl.X / _snapService.GridSpacing) * _snapService.GridSpacing;
        var startY = Math.Floor(tl.Y / _snapService.GridSpacing) * _snapService.GridSpacing;

        for (var x = startX; x <= br.X; x += _snapService.GridSpacing)
        {
            var (sx, _) = t.ToScreen(x, 0);
            canvas.DrawLine(sx, 0, sx, vpH, _gridPaint);
        }
        for (var y = startY; y <= br.Y; y += _snapService.GridSpacing)
        {
            var (_, sy) = t.ToScreen(0, y);
            canvas.DrawLine(0, sy, vpW, sy, _gridPaint);
        }
    }

    // ── 纸张 ──────────────────────────────────────────────────────────────

    private void DrawPageShadow(SKCanvas canvas, CoordinateTransform t, PageSettings page)
    {
        var (sx, sy) = t.ToScreen(0, 0);
        var sw = t.ToScreenLength(page.PageWidth);
        var sh = t.ToScreenLength(page.PageHeight);
        canvas.DrawRect(sx + 4, sy + 4, sw, sh, _shadowPaint);
    }

    private void DrawPageBackground(SKCanvas canvas, CoordinateTransform t, PageSettings page)
    {
        var (sx, sy) = t.ToScreen(0, 0);
        var sw = t.ToScreenLength(page.PageWidth);
        var sh = t.ToScreenLength(page.PageHeight);
        canvas.DrawRect(sx, sy, sw, sh, _pageBgPaint);
        canvas.DrawRect(sx, sy, sw, sh, _pageBorderPaint);
    }

    private void DrawPageFrame(SKCanvas canvas, CoordinateTransform t, PageSettings page)
    {
        // 外框线（纸张边界 offset = 5mm）
        DrawMmRect(canvas, t, 5, 5, page.PageWidth - 5, page.PageHeight - 5, _frameOuterPaint);

        // 图框线（按页边距）
        DrawMmRect(canvas, t,
            page.MarginLeft, page.MarginTop,
            page.PageWidth - page.MarginRight,
            page.PageHeight - page.MarginBottom,
            _frameInnerPaint);

        // 标题栏（右下角 180×40mm 区域）
        var tbLeft   = page.PageWidth  - page.MarginRight  - 180;
        var tbTop    = page.PageHeight - page.MarginBottom - 40;
        var tbRight  = page.PageWidth  - page.MarginRight;
        var tbBottom = page.PageHeight - page.MarginBottom;
        DrawMmRect(canvas, t, tbLeft, tbTop, tbRight, tbBottom, _frameInnerPaint);
    }

    private void DrawMmRect(SKCanvas canvas, CoordinateTransform t,
        double x1mm, double y1mm, double x2mm, double y2mm, SKPaint paint)
    {
        var (sx1, sy1) = t.ToScreen(x1mm, y1mm);
        var (sx2, sy2) = t.ToScreen(x2mm, y2mm);
        canvas.DrawRect(sx1, sy1, sx2 - sx1, sy2 - sy1, paint);
    }

    // ── 图元绘制 ──────────────────────────────────────────────────────────

    private void DrawElement(SKCanvas canvas, DrawingElement elem,
        CoordinateTransform t, DrawingLayer layer)
    {
        using var paint = CreatePaint(elem, layer);
        DrawElementWithPaint(canvas, elem, t, paint);

        // 选中状态高亮
        if (elem.IsSelected)
        {
            using var selPaint = new SKPaint
            {
                Color = new SKColor(100, 149, 237, 180),
                StrokeWidth = paint.StrokeWidth + 2,
                Style = SKPaintStyle.Stroke,
                IsAntialias = true
            };
            DrawElementWithPaint(canvas, elem, t, selPaint);
        }
    }

    private void DrawElementWithPaint(SKCanvas canvas, DrawingElement elem,
        CoordinateTransform t, SKPaint paint)
    {
        switch (elem)
        {
            case LineElement line:
                DrawLine(canvas, line, t, paint);
                break;
            case CircleElement circle:
                DrawCircle(canvas, circle, t, paint);
                break;
            case ArcElement arc:
                DrawArc(canvas, arc, t, paint);
                break;
            case RectangleElement rect:
                DrawRectangle(canvas, rect, t, paint);
                break;
            case PolylineElement poly:
                DrawPolyline(canvas, poly, t, paint);
                break;
            case TextElement text:
                DrawText(canvas, text, t, paint);
                break;
            case LinearDimensionElement dim:
                DrawLinearDimension(canvas, dim, t, paint);
                break;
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
        var r = t.ToScreenLength(e.Radius);
        c.DrawCircle(cx, cy, r, p);
    }

    private static void DrawArc(SKCanvas c, ArcElement e, CoordinateTransform t, SKPaint p)
    {
        var (cx, cy) = t.ToScreen(e.Center);
        var r = t.ToScreenLength(e.Radius);
        var rect = new SKRect(cx - r, cy - r, cx + r, cy + r);
        var sweepAngle = (float)(e.EndAngle - e.StartAngle);
        if (sweepAngle <= 0) sweepAngle += 360;
        c.DrawArc(rect, (float)e.StartAngle, sweepAngle, false, p);
    }

    private static void DrawRectangle(SKCanvas c, RectangleElement e,
        CoordinateTransform t, SKPaint p)
    {
        var (sx, sy) = t.ToScreen(e.TopLeft);
        var sw = t.ToScreenLength(e.Width);
        var sh = t.ToScreenLength(e.Height);

        if (e.IsFilled && e.FillColor != null)
        {
            using var fillPaint = new SKPaint
            {
                Color = ParseColor(e.FillColor),
                Style = SKPaintStyle.Fill
            };
            c.DrawRect(sx, sy, sw, sh, fillPaint);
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

    private static void DrawText(SKCanvas c, TextElement e,
        CoordinateTransform t, SKPaint p)
    {
        var (sx, sy) = t.ToScreen(e.Position);
        var fontSize = t.ToScreenLength(e.FontSize);

        using var textPaint = p.Clone();
        textPaint.TextSize = Math.Max(fontSize, 6);
        textPaint.Style = SKPaintStyle.Fill;
        textPaint.Typeface = SKTypeface.FromFamilyName(e.FontFamily);

        c.Save();
        c.Translate(sx, sy);
        c.RotateDegrees((float)e.Rotation);
        c.DrawText(e.Content, 0, 0, textPaint);
        c.Restore();
    }

    private static void DrawLinearDimension(SKCanvas c, LinearDimensionElement e,
        CoordinateTransform t, SKPaint p)
    {
        var (x1, y1) = t.ToScreen(e.MeasurePoint1);
        var (x2, y2) = t.ToScreen(e.MeasurePoint2);
        var offsetPx = t.ToScreenLength(e.Offset);

        // 标注线（水平）
        c.DrawLine(x1, y1 - offsetPx, x2, y2 - offsetPx, p);
        // 引出线
        c.DrawLine(x1, y1, x1, y1 - offsetPx - 3, p);
        c.DrawLine(x2, y2, x2, y2 - offsetPx - 3, p);
        // 箭头（简化为短线）
        DrawArrow(c, x1, y1 - offsetPx, x2, y1 - offsetPx, p);

        // 文字
        var midX = (x1 + x2) / 2;
        var textY = y1 - offsetPx - 4;
        using var textPaint = p.Clone();
        textPaint.TextSize = Math.Max(t.ToScreenLength(e.TextSize), 8);
        textPaint.Style = SKPaintStyle.Fill;
        textPaint.TextAlign = SKTextAlign.Center;
        c.DrawText(e.DisplayText, midX, textY, textPaint);
    }

    private static void DrawArrow(SKCanvas c, float x1, float y, float x2, float _, SKPaint p)
    {
        const float arrowSize = 5f;
        // 左箭头
        c.DrawLine(x1, y, x1 + arrowSize, y - arrowSize / 2, p);
        c.DrawLine(x1, y, x1 + arrowSize, y + arrowSize / 2, p);
        // 右箭头
        c.DrawLine(x2, y, x2 - arrowSize, y - arrowSize / 2, p);
        c.DrawLine(x2, y, x2 - arrowSize, y + arrowSize / 2, p);
    }

    // ── 辅助 UI ──────────────────────────────────────────────────────────

    private void DrawSelectionRect(SKCanvas canvas, Rect2D rect, CoordinateTransform t)
    {
        var (sx, sy) = t.ToScreen(rect.X, rect.Y);
        var sw = t.ToScreenLength(rect.Width);
        var sh = t.ToScreenLength(rect.Height);
        canvas.DrawRect(sx, sy, sw, sh, _selectionBoxPaint);
        canvas.DrawRect(sx, sy, sw, sh, _selectionBoxBorderPaint);
    }

    private void DrawSnapMarker(SKCanvas canvas, SnapResult snap, CoordinateTransform t)
    {
        var (sx, sy) = t.ToScreen(snap.Point);
        const float size = 6f;

        switch (snap.Mode)
        {
            case SnapMode.Endpoint:
                // 小方框
                canvas.DrawRect(sx - size, sy - size, size * 2, size * 2, _snapPointPaint);
                break;
            case SnapMode.Midpoint:
                // 小三角形
                using (var path = new SKPath())
                {
                    path.MoveTo(sx, sy - size);
                    path.LineTo(sx + size, sy + size);
                    path.LineTo(sx - size, sy + size);
                    path.Close();
                    canvas.DrawPath(path, _snapPointPaint);
                }
                break;
            case SnapMode.Center:
                // 圆圈加十字
                canvas.DrawCircle(sx, sy, size, _snapPointPaint);
                break;
            case SnapMode.Grid:
                // 十字
                canvas.DrawLine(sx - size, sy, sx + size, sy, _snapPointPaint);
                canvas.DrawLine(sx, sy - size, sx, sy + size, _snapPointPaint);
                break;
        }
    }

    // ── 画笔工厂 ─────────────────────────────────────────────────────────

    private static SKPaint CreatePaint(DrawingElement elem, DrawingLayer layer)
    {
        var colorStr = elem.Color ?? layer.Color;
        var lineWidth = elem.LineWidth ?? layer.LineWidth;

        return new SKPaint
        {
            Color = ParseColor(colorStr),
            StrokeWidth = (float)Math.Max(lineWidth, 0.1),
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round
        };
    }

    private static SKColor ParseColor(string hex)
    {
        try { return SKColor.Parse(hex); }
        catch { return SKColors.Black; }
    }
}
