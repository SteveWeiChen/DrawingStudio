using DrawingStudio.Core.Events;
using DrawingStudio.Core.Models;
using DrawingStudio.Core.Models.Elements;
using DrawingStudio.Core.Services;
using Prism.Events;
using Prism.Mvvm;
using System.Collections.ObjectModel;
using System.Windows;

namespace DrawingStudio.Modules.Property.ViewModels;

public record GeometryProperty(string Key, string Value);

public class PropertyPanelViewModel : BindableBase
{
    private readonly IDocumentService  _docService;
    private readonly ISelectionService _selection;
    private readonly IEventAggregator  _events;

    private string? _elementColor;
    private double? _lineWidth;
    private DrawingLayer? _selectedLayer;
    private bool _hasSelection;

    public ObservableCollection<DrawingLayer> AvailableLayers { get; } = new();
    public ObservableCollection<GeometryProperty> GeometryProperties { get; } = new();

    public bool HasSelection
    {
        get => _hasSelection;
        set
        {
            SetProperty(ref _hasSelection, value);
            RaisePropertyChanged(nameof(HasSelectionVisibility));
            RaisePropertyChanged(nameof(NoSelectionVisibility));
        }
    }

    public Visibility HasSelectionVisibility => _hasSelection ? Visibility.Visible : Visibility.Collapsed;
    public Visibility NoSelectionVisibility  => _hasSelection ? Visibility.Collapsed : Visibility.Visible;

    public string SelectionSummary => _selection.HasSelection
        ? $"已选择 {_selection.SelectedElements.Count} 个对象"
        : string.Empty;

    public DrawingLayer? SelectedLayer
    {
        get => _selectedLayer;
        set
        {
            if (SetProperty(ref _selectedLayer, value) && value != null)
                ApplyLayerToSelected(value);
        }
    }

    public string? ElementColor
    {
        get => _elementColor;
        set
        {
            if (SetProperty(ref _elementColor, value))
                ApplyColorToSelected(value);
        }
    }

    public double? LineWidth
    {
        get => _lineWidth;
        set
        {
            if (SetProperty(ref _lineWidth, value))
                ApplyLineWidthToSelected(value);
        }
    }

    public PropertyPanelViewModel(
        IDocumentService docService,
        ISelectionService selection,
        IEventAggregator events)
    {
        _docService = docService;
        _selection  = selection;
        _events     = events;

        _events.GetEvent<SelectionChangedEvent>()
            .Subscribe(OnSelectionChanged, ThreadOption.UIThread);

        _docService.ActiveDocumentChanged += (_, doc) =>
        {
            RefreshLayers(doc);
        };
    }

    private void OnSelectionChanged(SelectionChangedPayload payload)
    {
        HasSelection = payload.SelectedElements.Count > 0;
        RaisePropertyChanged(nameof(SelectionSummary));

        if (!HasSelection)
        {
            GeometryProperties.Clear();
            return;
        }

        // 填充公共属性（取第一个元素为代表）
        var first = payload.SelectedElements[0];
        _elementColor = first.Color;
        _lineWidth    = first.LineWidth;
        RaisePropertyChanged(nameof(ElementColor));
        RaisePropertyChanged(nameof(LineWidth));

        // 设置图层选中
        if (_docService.ActiveDocument != null)
            _selectedLayer = _docService.ActiveDocument.GetLayer(first.LayerId);
        RaisePropertyChanged(nameof(SelectedLayer));

        // 显示几何信息
        RefreshGeometryProperties(first);
    }

    private void RefreshGeometryProperties(DrawingElement elem)
    {
        GeometryProperties.Clear();

        var props = elem switch
        {
            LineElement line => new[]
            {
                new GeometryProperty("起点 X", $"{line.Start.X:F2}"),
                new GeometryProperty("起点 Y", $"{line.Start.Y:F2}"),
                new GeometryProperty("终点 X", $"{line.End.X:F2}"),
                new GeometryProperty("终点 Y", $"{line.End.Y:F2}"),
                new GeometryProperty("长度",   $"{line.Start.DistanceTo(line.End):F2}"),
            },
            CircleElement circle => new[]
            {
                new GeometryProperty("圆心 X", $"{circle.Center.X:F2}"),
                new GeometryProperty("圆心 Y", $"{circle.Center.Y:F2}"),
                new GeometryProperty("半径",   $"{circle.Radius:F2}"),
                new GeometryProperty("直径",   $"{circle.Radius * 2:F2}"),
                new GeometryProperty("周长",   $"{circle.Radius * 2 * Math.PI:F2}"),
            },
            RectangleElement rect => new[]
            {
                new GeometryProperty("X",   $"{rect.TopLeft.X:F2}"),
                new GeometryProperty("Y",   $"{rect.TopLeft.Y:F2}"),
                new GeometryProperty("宽度", $"{rect.Width:F2}"),
                new GeometryProperty("高度", $"{rect.Height:F2}"),
                new GeometryProperty("面积", $"{rect.Width * rect.Height:F2}"),
            },
            _ => []
        };

        foreach (var p in props)
            GeometryProperties.Add(p);
    }

    private void RefreshLayers(DrawingDocument? doc)
    {
        AvailableLayers.Clear();
        if (doc == null) return;
        foreach (var l in doc.Layers)
            AvailableLayers.Add(l);
    }

    private void ApplyLayerToSelected(DrawingLayer layer)
    {
        foreach (var e in _selection.SelectedElements)
            e.LayerId = layer.Id.ToString();
        _events.GetEvent<RedrawRequestedEvent>().Publish();
    }

    private void ApplyColorToSelected(string? color)
    {
        foreach (var e in _selection.SelectedElements)
            e.Color = color;
        _events.GetEvent<RedrawRequestedEvent>().Publish();
    }

    private void ApplyLineWidthToSelected(double? width)
    {
        foreach (var e in _selection.SelectedElements)
            e.LineWidth = width;
        _events.GetEvent<RedrawRequestedEvent>().Publish();
    }
}
