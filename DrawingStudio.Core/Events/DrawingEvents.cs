using DrawingStudio.Core.Models;
using Prism.Events;

namespace DrawingStudio.Core.Events;

// ── 工具切换 ─────────────────────────────────────────────────────────────────

public enum DrawingToolType
{
    Select,
    Line,
    Circle,
    Arc,
    Rectangle,
    Polyline,
    Text,
    LinearDimension,
    Pan,
    Zoom
}

public class ToolChangedEvent : PubSubEvent<DrawingToolType> { }

// ── 文档事件 ─────────────────────────────────────────────────────────────────

public class DocumentCreatedEvent : PubSubEvent<DrawingDocument> { }
public class DocumentClosedEvent  : PubSubEvent<DrawingDocument> { }
public class ActiveDocumentChangedEvent : PubSubEvent<DrawingDocument?> { }

// ── 图元事件 ─────────────────────────────────────────────────────────────────

public record ElementsChangedPayload(DrawingDocument Document, IReadOnlyList<DrawingElement> ChangedElements);

public class ElementsAddedEvent   : PubSubEvent<ElementsChangedPayload> { }
public class ElementsRemovedEvent : PubSubEvent<ElementsChangedPayload> { }
public class ElementsModifiedEvent : PubSubEvent<ElementsChangedPayload> { }

/// <summary>请求画布重新渲染（轻量通知，不携带数据）</summary>
public class RedrawRequestedEvent : PubSubEvent { }

// ── 选择事件 ─────────────────────────────────────────────────────────────────

public record SelectionChangedPayload(IReadOnlyList<DrawingElement> SelectedElements);
public class SelectionChangedEvent : PubSubEvent<SelectionChangedPayload> { }

// ── 图层事件 ─────────────────────────────────────────────────────────────────

public record LayerChangedPayload(DrawingLayer Layer, string ChangeType); // ChangeType: Added/Removed/Modified/ActiveChanged
public class LayerChangedEvent : PubSubEvent<LayerChangedPayload> { }

// ── 状态栏信息 ───────────────────────────────────────────────────────────────

public record StatusBarPayload(string Message, double? CursorX = null, double? CursorY = null);
public class StatusBarUpdateEvent : PubSubEvent<StatusBarPayload> { }
