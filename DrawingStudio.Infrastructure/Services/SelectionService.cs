using DrawingStudio.Core.Models;
using DrawingStudio.Core.Services;

namespace DrawingStudio.Infrastructure.Services;

public class SelectionService : ISelectionService
{
    private readonly List<DrawingElement> _selected = new();

    public IReadOnlyList<DrawingElement> SelectedElements => _selected;
    public bool HasSelection => _selected.Count > 0;

    public event EventHandler? SelectionChanged;

    public void Select(DrawingElement element, bool addToSelection = false)
    {
        if (!addToSelection)
        {
            // 取消其他选择
            foreach (var e in _selected)
                e.IsSelected = false;
            _selected.Clear();
        }

        if (!_selected.Contains(element))
        {
            element.IsSelected = true;
            _selected.Add(element);
        }
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SelectRange(IEnumerable<DrawingElement> elements)
    {
        foreach (var e in _selected)
            e.IsSelected = false;
        _selected.Clear();

        foreach (var e in elements)
        {
            e.IsSelected = true;
            _selected.Add(e);
        }
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SelectInRect(Rect2D rect, IEnumerable<DrawingElement> candidates,
        bool crossingMode = false)
    {
        // crossingMode = true: 与矩形相交即选中（从右往左框选）
        // crossingMode = false: 完全包含才选中（从左往右框选）
        var toSelect = crossingMode
            ? candidates.Where(e => e.GetBounds().IntersectsWith(rect))
            : candidates.Where(e => rect.Contains(new Point2D(e.GetBounds().Left, e.GetBounds().Top))
                                 && rect.Contains(new Point2D(e.GetBounds().Right, e.GetBounds().Bottom)));

        SelectRange(toSelect);
    }

    public void Deselect(DrawingElement element)
    {
        element.IsSelected = false;
        _selected.Remove(element);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearSelection()
    {
        foreach (var e in _selected)
            e.IsSelected = false;
        _selected.Clear();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool IsSelected(DrawingElement element) => _selected.Contains(element);
}
