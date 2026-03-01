using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DrawingStudio.Core.Models;

/// <summary>图元类型枚举</summary>
public enum ElementType
{
    Line, Circle, Arc, Rectangle, Polyline,
    Text, LinearDimension, AlignedDimension, RadiusDimension
}

/// <summary>图元抽象基类 - 所有图形对象继承此类</summary>
public abstract class DrawingElement : INotifyPropertyChanged
{
    private string _layerId = string.Empty;
    private string? _color;       // null 表示使用图层颜色
    private double? _lineWidth;   // null 表示使用图层线宽
    private bool _isSelected;
    private bool _isVisible = true;

    public Guid Id { get; } = Guid.NewGuid();

    public abstract ElementType ElementType { get; }

    /// <summary>所属图层ID</summary>
    public string LayerId
    {
        get => _layerId;
        set => SetField(ref _layerId, value);
    }

    /// <summary>颜色覆盖（null = 继承图层颜色）</summary>
    public string? Color
    {
        get => _color;
        set => SetField(ref _color, value);
    }

    /// <summary>线宽覆盖（null = 继承图层线宽）</summary>
    public double? LineWidth
    {
        get => _lineWidth;
        set => SetField(ref _lineWidth, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    public bool IsVisible
    {
        get => _isVisible;
        set => SetField(ref _isVisible, value);
    }

    /// <summary>获取图元包围盒（用于选择判断、视图裁剪）单位：毫米</summary>
    public abstract Rect2D GetBounds();

    /// <summary>判断点是否命中该图元（用于鼠标选择）</summary>
    public abstract bool HitTest(Point2D point, double tolerance);

    /// <summary>深拷贝（用于撤销/重做）</summary>
    public abstract DrawingElement Clone();

    // ── INotifyPropertyChanged ──────────────────────────────────────────────
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

// ── 通用几何值对象（不依赖任何UI框架）──────────────────────────────────────

/// <summary>2D 点（毫米坐标）</summary>
public readonly record struct Point2D(double X, double Y)
{
    public double DistanceTo(Point2D other)
        => Math.Sqrt(Math.Pow(X - other.X, 2) + Math.Pow(Y - other.Y, 2));

    public Point2D MidpointTo(Point2D other)
        => new((X + other.X) / 2, (Y + other.Y) / 2);

    public static Point2D operator +(Point2D a, Point2D b) => new(a.X + b.X, a.Y + b.Y);
    public static Point2D operator -(Point2D a, Point2D b) => new(a.X - b.X, a.Y - b.Y);
    public static Point2D operator *(Point2D a, double s) => new(a.X * s, a.Y * s);
}

/// <summary>2D 包围矩形（毫米）</summary>
public readonly record struct Rect2D(double X, double Y, double Width, double Height)
{
    public double Left   => X;
    public double Top    => Y;
    public double Right  => X + Width;
    public double Bottom => Y + Height;

    public bool Contains(Point2D p)
        => p.X >= Left && p.X <= Right && p.Y >= Top && p.Y <= Bottom;

    public bool IntersectsWith(Rect2D other)
        => !(other.Left > Right || other.Right < Left ||
             other.Top  > Bottom || other.Bottom < Top);

    public static Rect2D FromPoints(Point2D a, Point2D b)
    {
        var minX = Math.Min(a.X, b.X);
        var minY = Math.Min(a.Y, b.Y);
        return new Rect2D(minX, minY, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }

    public static Rect2D Union(Rect2D a, Rect2D b)
    {
        var left   = Math.Min(a.Left,   b.Left);
        var top    = Math.Min(a.Top,    b.Top);
        var right  = Math.Max(a.Right,  b.Right);
        var bottom = Math.Max(a.Bottom, b.Bottom);
        return new Rect2D(left, top, right - left, bottom - top);
    }
}
