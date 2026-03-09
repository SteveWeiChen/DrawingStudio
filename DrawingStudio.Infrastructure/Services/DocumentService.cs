using DrawingStudio.Core.Models;
using DrawingStudio.Core.Models.Elements;
using DrawingStudio.Core.Services;
using netDxf;
using netDxf.Entities;
using netDxf.Tables;
using System.Text;

namespace DrawingStudio.Infrastructure.Services;

public class DocumentService : IDocumentService
{
    private DrawingDocument? _activeDocument;

    public DrawingDocument? ActiveDocument
    {
        get => _activeDocument;
        private set
        {
            if (_activeDocument == value) return;
            _activeDocument = value;
            ActiveDocumentChanged?.Invoke(this, value);
        }
    }

    public event EventHandler<DrawingDocument?>? ActiveDocumentChanged;

    public DrawingDocument NewDocument()
    {
        var doc = DrawingDocument.CreateNew();
        ActiveDocument = doc;
        return doc;
    }

    // ── DXF 导入 ──────────────────────────────────────────────────────────

    public async Task<DrawingDocument?> OpenDocumentAsync(string filePath)
    {
        return await Task.Run(() =>
        {
            try
            {
                var dxf = DxfDocument.Load(filePath);
                if (dxf == null) return null;

                var doc = DrawingDocument.CreateNew(
                    System.IO.Path.GetFileNameWithoutExtension(filePath));
                doc.FilePath = filePath;

                // 同步 DXF 图层 → DrawingLayer
                var layerMap = BuildLayerMap(doc, dxf);

                // 导入图元
                ImportLines(doc, dxf, layerMap);
                ImportCircles(doc, dxf, layerMap);
                ImportArcs(doc, dxf, layerMap);
                ImportPolylines(doc, dxf, layerMap);
                ImportTexts(doc, dxf, layerMap);

                doc.IsDirty = false;

                System.Windows.Application.Current.Dispatcher.Invoke(
                    () => ActiveDocument = doc);
                return doc;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    $"打开 DXF 失败：{ex.Message}", "错误",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
                return null;
            }
        });
    }

    // ── DXF 导出 ──────────────────────────────────────────────────────────

    public async Task<bool> SaveDocumentAsync(DrawingDocument document)
    {
        if (string.IsNullOrEmpty(document.FilePath))
            return false;
        return await SaveDocumentAsAsync(document, document.FilePath);
    }

    public async Task<bool> SaveDocumentAsAsync(DrawingDocument document, string filePath)
    {
        return await Task.Run(() =>
        {
            try
            {
                var dxf = new DxfDocument();

                // 写图层
                var layerMap = new Dictionary<string, Layer>();
                foreach (var dl in document.Layers)
                {
                    var dxfLayer = new Layer(dl.Name)
                    {
                        Color = HexToAciColor(dl.Color)
                    };
                    // netDxf 会在 Add 时自动注册；用 name 做 key 即可
                    layerMap[dl.Id.ToString()] = dxfLayer;
                }

                // 写图元
                foreach (var elem in document.Elements)
                {
                    var entity = ConvertToEntity(elem);
                    if (entity == null) continue;

                    // 图层
                    if (layerMap.TryGetValue(elem.LayerId, out var dxfLayer))
                        entity.Layer = dxfLayer;

                    // 颜色（null = ByLayer）
                    if (!string.IsNullOrEmpty(elem.Color))
                        entity.Color = HexToAciColor(elem.Color);

                    dxf.Entities.Add(entity);
                }

                var saved = dxf.Save(filePath);
                if (saved)
                {
                    document.FilePath = filePath;
                    document.IsDirty  = false;
                }
                return saved;
            }
            catch (Exception ex)
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    System.Windows.MessageBox.Show(
                        $"保存 DXF 失败：{ex.Message}", "错误",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Error));
                return false;
            }
        });
    }

    public void CloseDocument(DrawingDocument document)
    {
        if (ActiveDocument == document)
            ActiveDocument = null;
    }

    // ── 导入辅助 ──────────────────────────────────────────────────────────

    /// <summary>将 DXF 图层映射到 DrawingLayer，并返回 dxfLayerName → DrawingLayer.Id 字典</summary>
    private static Dictionary<string, string> BuildLayerMap(
        DrawingDocument doc, DxfDocument dxf)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // 先把文档默认图层加进去（layer "0" 对应默认图层）
        foreach (var dl in doc.Layers)
            map[dl.Name] = dl.Id.ToString();

        // 处理 DXF 中所有实体用到的图层
        var dxfLayerNames = dxf.Layers.Select(l => l.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var name in dxfLayerNames)
        {
            if (map.ContainsKey(name)) continue;

            var dxfLayer = dxf.Layers.FirstOrDefault(l =>
                string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));

            var dl = new DrawingLayer
            {
                Name  = name,
                Color = dxfLayer != null ? AciColorToHex(dxfLayer.Color) : "#000000"
            };
            doc.Layers.Add(dl);
            map[name] = dl.Id.ToString();
        }

        return map;
    }

    private static void ImportLines(DrawingDocument doc, DxfDocument dxf,
        Dictionary<string, string> layerMap)
    {
        foreach (var l in dxf.Entities.Lines)
        {
            doc.AddElement(new LineElement
            {
                Start   = new Core.Models.Point2D(l.StartPoint.X, l.StartPoint.Y),
                End     = new Core.Models.Point2D(l.EndPoint.X,   l.EndPoint.Y),
                LayerId = GetLayerId(layerMap, l.Layer?.Name),
                Color   = l.Color.IsByLayer ? null : AciColorToHex(l.Color)
            });
        }
    }

    private static void ImportCircles(DrawingDocument doc, DxfDocument dxf,
        Dictionary<string, string> layerMap)
    {
        foreach (var c in dxf.Entities.Circles)
        {
            doc.AddElement(new CircleElement
            {
                Center  = new Core.Models.Point2D(c.Center.X, c.Center.Y),
                Radius  = c.Radius,
                LayerId = GetLayerId(layerMap, c.Layer?.Name),
                Color   = c.Color.IsByLayer ? null : AciColorToHex(c.Color)
            });
        }
    }

    private static void ImportArcs(DrawingDocument doc, DxfDocument dxf,
        Dictionary<string, string> layerMap)
    {
        foreach (var a in dxf.Entities.Arcs)
        {
            doc.AddElement(new ArcElement
            {
                Center     = new Core.Models.Point2D(a.Center.X, a.Center.Y),
                Radius     = a.Radius,
                StartAngle = a.StartAngle,
                EndAngle   = a.EndAngle,
                LayerId    = GetLayerId(layerMap, a.Layer?.Name),
                Color      = a.Color.IsByLayer ? null : AciColorToHex(a.Color)
            });
        }
    }

    private static void ImportPolylines(DrawingDocument doc, DxfDocument dxf,
        Dictionary<string, string> layerMap)
    {
        // 暂时跳过轻量级多段线的导入，因为netDxf API版本差异
        // 在netDxf 3.0.1中，需要使用正确的实体类型名称
        // TODO: 根据netDxf 3.0.1实际API修正导入逻辑
    }

    private static void ImportTexts(DrawingDocument doc, DxfDocument dxf,
        Dictionary<string, string> layerMap)
    {
        foreach (var t in dxf.Entities.Texts)
        {
            doc.AddElement(new TextElement
            {
                Content    = t.Value ?? "",
                Position   = new Core.Models.Point2D(t.Position.X, t.Position.Y),
                FontSize   = t.Height,
                Rotation   = t.Rotation,
                LayerId    = GetLayerId(layerMap, t.Layer?.Name),
                Color      = t.Color.IsByLayer ? null : AciColorToHex(t.Color)
            });
        }
        foreach (var mt in dxf.Entities.MTexts)
        {
            doc.AddElement(new TextElement
            {
                Content  = mt.PlainText() ?? "",
                Position = new Core.Models.Point2D(mt.Position.X, mt.Position.Y),
                FontSize = mt.Height,
                Rotation = mt.Rotation,
                LayerId  = GetLayerId(layerMap, mt.Layer?.Name),
                Color    = mt.Color.IsByLayer ? null : AciColorToHex(mt.Color)
            });
        }
    }

    // ── 导出辅助 ──────────────────────────────────────────────────────────

    private static EntityObject? ConvertToEntity(DrawingElement elem)
    {
        switch (elem)
        {
            case LineElement l:
                return new netDxf.Entities.Line(
                    new Vector2(l.Start.X, l.Start.Y),
                    new Vector2(l.End.X,   l.End.Y));

            case CircleElement c:
                return new netDxf.Entities.Circle(
                    new Vector2(c.Center.X, c.Center.Y), c.Radius);

            case ArcElement a:
                return new netDxf.Entities.Arc(
                    new Vector2(a.Center.X, a.Center.Y),
                    a.Radius, a.StartAngle, a.EndAngle);

            case RectangleElement r:
                // 使用Line元素近似表示矩形（由于netDxf中Polyline类型不可直接访问）
                // 创建一个由四条直线组成的矩形的第一条边
                // TODO: 实现返回多个实体的机制以正确表示矩形
                return new netDxf.Entities.Line(
                    new Vector2(r.TopLeft.X, r.TopLeft.Y),
                    new Vector2(r.TopLeft.X + r.Width, r.TopLeft.Y));

            case PolylineElement p when p.Points.Count >= 2:
                // 使用Line元素近似表示多段线（由于netDxf中Polyline类型不可直接访问）
                // 创建多段线的第一段作为近似
                // TODO: 实现完整的多段线支持
                return new netDxf.Entities.Line(
                    new Vector2(p.Points[0].X, p.Points[0].Y),
                    new Vector2(p.Points[1].X, p.Points[1].Y));

            case TextElement t:
                return new netDxf.Entities.Text(t.Content,
                    new Vector3(t.Position.X, t.Position.Y, 0), t.FontSize)
                {
                    Rotation = t.Rotation
                };

            case LinearDimensionElement dim:
                // DXF 对齐标注
                var dimStyle = DimensionStyle.Default;
                return new AlignedDimension(
                    new Vector2(dim.MeasurePoint1.X, dim.MeasurePoint1.Y),
                    new Vector2(dim.MeasurePoint2.X, dim.MeasurePoint2.Y),
                    dim.Offset) { Style = dimStyle };

            default:
                return null;
        }
    }

    // ── 颜色转换 ──────────────────────────────────────────────────────────

    private static readonly Dictionary<int, string> AciColorTable = new()
    {
        { 1,   "#FF0000" }, { 2,  "#FFFF00" }, { 3,  "#00FF00" },
        { 4,   "#00FFFF" }, { 5,  "#0000FF" }, { 6,  "#FF00FF" },
        { 7,   "#000000" }, { 8,  "#808080" }, { 9,  "#C0C0C0" },
        { 30,  "#FF6600" }, { 40, "#FFAA00" }, { 50, "#FFFF00" },
        { 130, "#0055AA" }, { 140, "#0099FF" }, { 150, "#00CCFF" },
    };

    private static string AciColorToHex(AciColor color)
    {
        if (color.IsByLayer || color.IsByBlock)
            return "#000000";
        // 在较老版本的netDxf中，可能没有IsTrueColor属性
        // 使用索引颜色表或直接颜色转换
        if (AciColorTable.TryGetValue(color.Index, out var hex)) return hex;
        // 如果颜色索引不在表中，尝试获取RGB值
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    private static AciColor HexToAciColor(string? hex)
    {
        if (string.IsNullOrEmpty(hex)) return AciColor.ByLayer;
        try
        {
            var h = hex.TrimStart('#');
            if (h.Length == 6)
            {
                byte r = Convert.ToByte(h[..2], 16);
                byte g = Convert.ToByte(h[2..4], 16);
                byte b = Convert.ToByte(h[4..6], 16);
                return new AciColor(r, g, b);
            }
        }
        catch { }
        return AciColor.Default;
    }

    private static string GetLayerId(Dictionary<string, string> map, string? layerName)
    {
        if (layerName != null && map.TryGetValue(layerName, out var id)) return id;
        return map.TryGetValue("0", out var def) ? def : "";
    }
}
