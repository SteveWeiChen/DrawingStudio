using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DrawingStudio.Core.Models;

/// <summary>
/// 图纸文档 - 整个图纸的数据模型。
/// 设计为可多实例（每个Tab一个），通过 IDocumentService 管理当前激活实例。
/// </summary>
public class DrawingDocument : INotifyPropertyChanged
{
    private string _title = "未命名图纸";
    private string? _filePath;
    private bool _isDirty;
    private DrawingLayer _activeLayer = null!; // 由 CreateNew 设置，构造后不直接使用

    public Guid Id { get; } = Guid.NewGuid();

    // ── 基本信息 ────────────────────────────────────────────────────────────

    public string Title
    {
        get => _title;
        set => SetField(ref _title, value);
    }

    public string? FilePath
    {
        get => _filePath;
        set => SetField(ref _filePath, value);
    }

    /// <summary>是否有未保存的修改</summary>
    public bool IsDirty
    {
        get => _isDirty;
        set => SetField(ref _isDirty, value);
    }

    // ── 页面设置 ────────────────────────────────────────────────────────────
    public PageSettings PageSettings { get; set; } = new();

    // ── 图层 ────────────────────────────────────────────────────────────────
    public ObservableCollection<DrawingLayer> Layers { get; } = new();

    public DrawingLayer ActiveLayer
    {
        get => _activeLayer;
        set => SetField(ref _activeLayer, value);
    }

    // ── 图元 ────────────────────────────────────────────────────────────────
    public ObservableCollection<DrawingElement> Elements { get; } = new();

    // ── 工厂方法 ────────────────────────────────────────────────────────────

    /// <summary>创建带默认图层的新文档</summary>
    public static DrawingDocument CreateNew(string title = "未命名图纸")
    {
        var doc = new DrawingDocument();
        doc.Title = title;

        // 默认图层
        var defaultLayer = new DrawingLayer { Name = "0", Color = "#000000" };
        var centerLayer  = new DrawingLayer { Name = "中心线", Color = "#FF0000", LineWidth = 0.25 };
        var dimLayer     = new DrawingLayer { Name = "标注",   Color = "#0000FF", LineWidth = 0.25 };
        var textLayer    = new DrawingLayer { Name = "文字",   Color = "#000000", LineWidth = 0.35 };

        doc.Layers.Add(defaultLayer);
        doc.Layers.Add(centerLayer);
        doc.Layers.Add(dimLayer);
        doc.Layers.Add(textLayer);

        doc._activeLayer = defaultLayer;
        return doc;
    }

    // ── 图元操作 ────────────────────────────────────────────────────────────

    /// <summary>添加图元（自动分配到当前激活图层）</summary>
    public void AddElement(DrawingElement element)
    {
        if (string.IsNullOrEmpty(element.LayerId))
            element.LayerId = ActiveLayer.Id.ToString();
        Elements.Add(element);
        IsDirty = true;
    }

    public void RemoveElement(DrawingElement element)
    {
        Elements.Remove(element);
        IsDirty = true;
    }

    public void RemoveElements(IEnumerable<DrawingElement> elements)
    {
        foreach (var e in elements.ToList())
            Elements.Remove(e);
        IsDirty = true;
    }

    /// <summary>根据图层ID获取所有可见图元（渲染时使用）</summary>
    public IEnumerable<DrawingElement> GetVisibleElements()
    {
        var visibleLayerIds = Layers
            .Where(l => l.IsVisible)
            .Select(l => l.Id.ToString())
            .ToHashSet();

        return Elements.Where(e => e.IsVisible && visibleLayerIds.Contains(e.LayerId));
    }

    /// <summary>根据图层ID找图层</summary>
    public DrawingLayer? GetLayer(string layerId)
        => Layers.FirstOrDefault(l => l.Id.ToString() == layerId);

    // ── INotifyPropertyChanged ───────────────────────────────────────────────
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
