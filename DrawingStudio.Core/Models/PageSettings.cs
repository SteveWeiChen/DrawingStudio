namespace DrawingStudio.Core.Models;

public enum PaperSize { A0, A1, A2, A3, A4 }
public enum PaperOrientation { Portrait, Landscape }

/// <summary>图纸页面设置：纸张大小、方向、边距（单位：毫米）</summary>
public class PageSettings
{
    // 标准纸张尺寸（毫米）
    private static readonly Dictionary<PaperSize, (double W, double H)> StandardSizes = new()
    {
        { PaperSize.A0, (841, 1189) },
        { PaperSize.A1, (594, 841)  },
        { PaperSize.A2, (420, 594)  },
        { PaperSize.A3, (297, 420)  },
        { PaperSize.A4, (210, 297)  },
    };

    public PaperSize PaperSize { get; set; } = PaperSize.A3;
    public PaperOrientation Orientation { get; set; } = PaperOrientation.Landscape;

    // 边距（毫米）
    public double MarginLeft   { get; set; } = 25;
    public double MarginRight  { get; set; } = 10;
    public double MarginTop    { get; set; } = 10;
    public double MarginBottom { get; set; } = 10;

    /// <summary>实际纸张宽度（考虑方向）</summary>
    public double PageWidth
    {
        get
        {
            var (w, h) = StandardSizes[PaperSize];
            return Orientation == PaperOrientation.Landscape ? h : w;
        }
    }

    /// <summary>实际纸张高度（考虑方向）</summary>
    public double PageHeight
    {
        get
        {
            var (w, h) = StandardSizes[PaperSize];
            return Orientation == PaperOrientation.Landscape ? w : h;
        }
    }

    /// <summary>图框内可绘制区域宽度</summary>
    public double DrawableWidth  => PageWidth  - MarginLeft - MarginRight;

    /// <summary>图框内可绘制区域高度</summary>
    public double DrawableHeight => PageHeight - MarginTop  - MarginBottom;
}
