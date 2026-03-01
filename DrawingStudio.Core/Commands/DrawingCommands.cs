using DrawingStudio.Core.Models;

namespace DrawingStudio.Core.Commands;

// ── 命令接口 ─────────────────────────────────────────────────────────────────

public interface IDrawingCommand
{
    string Description { get; }
    void Execute(DrawingDocument document);
    void Undo(DrawingDocument document);
}

// ── 添加图元 ─────────────────────────────────────────────────────────────────

public class AddElementCommand : IDrawingCommand
{
    private readonly DrawingElement _element;

    public AddElementCommand(DrawingElement element)
        => _element = element;

    public string Description => $"添加 {_element.ElementType}";

    public void Execute(DrawingDocument document)
        => document.AddElement(_element);

    public void Undo(DrawingDocument document)
        => document.RemoveElement(_element);
}

// ── 删除图元（支持批量）────────────────────────────────────────────────────────

public class DeleteElementsCommand : IDrawingCommand
{
    private readonly List<DrawingElement> _elements;

    public DeleteElementsCommand(IEnumerable<DrawingElement> elements)
        => _elements = elements.ToList();

    public string Description => $"删除 {_elements.Count} 个图元";

    public void Execute(DrawingDocument document)
        => document.RemoveElements(_elements);

    public void Undo(DrawingDocument document)
    {
        foreach (var e in _elements)
            document.AddElement(e);
    }
}

// ── 移动图元 ─────────────────────────────────────────────────────────────────

public class MoveElementsCommand : IDrawingCommand
{
    private readonly List<DrawingElement> _elements;
    private readonly double _deltaX;
    private readonly double _deltaY;

    public MoveElementsCommand(IEnumerable<DrawingElement> elements, double deltaX, double deltaY)
    {
        _elements = elements.ToList();
        _deltaX = deltaX;
        _deltaY = deltaY;
    }

    public string Description => $"移动 {_elements.Count} 个图元";

    public void Execute(DrawingDocument document)
        => ApplyMove(_deltaX, _deltaY);

    public void Undo(DrawingDocument document)
        => ApplyMove(-_deltaX, -_deltaY);

    private void ApplyMove(double dx, double dy)
    {
        foreach (var elem in _elements)
            MoveElement(elem, dx, dy);
    }

    private static void MoveElement(DrawingElement elem, double dx, double dy)
    {
        var offset = new Models.Point2D(dx, dy);
        switch (elem)
        {
            case Models.Elements.LineElement line:
                line.Start = line.Start + offset;
                line.End   = line.End   + offset;
                break;
            case Models.Elements.CircleElement circle:
                circle.Center = circle.Center + offset;
                break;
            case Models.Elements.ArcElement arc:
                arc.Center = arc.Center + offset;
                break;
            case Models.Elements.RectangleElement rect:
                rect.TopLeft = rect.TopLeft + offset;
                break;
            case Models.Elements.PolylineElement poly:
                poly.Points = poly.Points.Select(p => p + offset).ToList();
                break;
            case Models.Elements.TextElement text:
                text.Position = text.Position + offset;
                break;
            case Models.Elements.LinearDimensionElement dim:
                dim.MeasurePoint1 = dim.MeasurePoint1 + offset;
                dim.MeasurePoint2 = dim.MeasurePoint2 + offset;
                break;
        }
    }
}

// ── 修改图元属性（通用，基于快照）─────────────────────────────────────────────

public class ModifyPropertyCommand : IDrawingCommand
{
    private readonly DrawingElement _element;
    private readonly DrawingElement _beforeSnapshot;
    private readonly DrawingElement _afterSnapshot;

    public ModifyPropertyCommand(DrawingElement element,
        DrawingElement beforeSnapshot, DrawingElement afterSnapshot)
    {
        _element        = element;
        _beforeSnapshot = beforeSnapshot;
        _afterSnapshot  = afterSnapshot;
    }

    public string Description => "修改属性";

    public void Execute(DrawingDocument document)
        => CopyFrom(_afterSnapshot);

    public void Undo(DrawingDocument document)
        => CopyFrom(_beforeSnapshot);

    private void CopyFrom(DrawingElement snapshot)
    {
        _element.Color     = snapshot.Color;
        _element.LineWidth = snapshot.LineWidth;
        _element.LayerId   = snapshot.LayerId;
    }
}
