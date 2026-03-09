using DrawingStudio.Core.Models;
using Prism.Events;

namespace DrawingStudio.Core.Events;

// ── 工具切换 ──────────────────────────────────────────────────────────────────

public enum DrawingToolType
{
    Select, Line, Rectangle, Circle, Polyline,
    Arc, Text, LinearDimension
}

public class ToolChangedEvent : PubSubEvent<DrawingToolType> { }

// ── 文档/图元变化 ─────────────────────────────────────────────────────────────

public class DocumentChangedEvent  : PubSubEvent<DrawingDocument> { }
public class ElementsChangedEvent  : PubSubEvent { }
public class RedrawRequestedEvent  : PubSubEvent { }

// ── 选择变化 ──────────────────────────────────────────────────────────────────

public record SelectionChangedPayload(IReadOnlyList<DrawingElement> SelectedElements);
public class SelectionChangedEvent : PubSubEvent<SelectionChangedPayload> { }

// ── 图层变化 ──────────────────────────────────────────────────────────────────

public record LayerChangedPayload(DrawingLayer Layer, string ChangeType);
public class LayerChangedEvent : PubSubEvent<LayerChangedPayload> { }

// ── 状态栏 ────────────────────────────────────────────────────────────────────

public record StatusBarPayload(string Message, double? CursorX = null, double? CursorY = null);
public class StatusBarUpdateEvent : PubSubEvent<StatusBarPayload> { }

// ── 视图操作（Toolbar → Canvas）──────────────────────────────────────────────

/// <summary>请求适合页面视图</summary>
public class FitToPageEvent : PubSubEvent { }

/// <summary>请求缩放步进：factor > 1 放大，factor < 1 缩小，factor = 0 重置为100%</summary>
public class ZoomStepEvent : PubSubEvent<double> { }
