using DrawingStudio.Core.Events;
using DrawingStudio.Core.Models;
using DrawingStudio.Core.Services;
using Prism.Commands;
using Prism.Events;
using Prism.Mvvm;
using System.Collections.ObjectModel;

namespace DrawingStudio.Modules.Layers.ViewModels;

public class LayerPanelViewModel : BindableBase
{
    private readonly IDocumentService _docService;
    private readonly IEventAggregator _events;

    private DrawingLayer? _activeLayer;

    public ObservableCollection<DrawingLayer> Layers { get; } = new();

    public DrawingLayer? ActiveLayer
    {
        get => _activeLayer;
        set
        {
            if (SetProperty(ref _activeLayer, value) && value != null)
            {
                if (_docService.ActiveDocument != null)
                {
                    _docService.ActiveDocument.ActiveLayer = value;
                    _events.GetEvent<LayerChangedEvent>()
                        .Publish(new LayerChangedPayload(value, "ActiveChanged"));
                }
            }
        }
    }

    public DelegateCommand AddLayerCommand    { get; }
    public DelegateCommand DeleteLayerCommand { get; }

    public LayerPanelViewModel(IDocumentService docService, IEventAggregator events)
    {
        _docService = docService;
        _events     = events;

        AddLayerCommand    = new DelegateCommand(ExecuteAddLayer);
        DeleteLayerCommand = new DelegateCommand(ExecuteDeleteLayer,
            () => ActiveLayer != null && Layers.Count > 1)
            .ObservesProperty(() => ActiveLayer);

        _docService.ActiveDocumentChanged += OnDocumentChanged;
        if (_docService.ActiveDocument != null)
            LoadDocument(_docService.ActiveDocument);
    }

    private void OnDocumentChanged(object? sender, DrawingDocument? doc)
    {
        Layers.Clear();
        if (doc != null) LoadDocument(doc);
    }

    private void LoadDocument(DrawingDocument doc)
    {
        foreach (var layer in doc.Layers)
            Layers.Add(layer);
        ActiveLayer = doc.ActiveLayer;

        // 监听集合变化（从文档侧）
        doc.Layers.CollectionChanged += (_, _) =>
        {
            Layers.Clear();
            foreach (var l in doc.Layers) Layers.Add(l);
        };
    }

    private void ExecuteAddLayer()
    {
        if (_docService.ActiveDocument == null) return;
        var layer = new DrawingLayer { Name = $"图层 {Layers.Count + 1}" };
        _docService.ActiveDocument.Layers.Add(layer);
        ActiveLayer = layer;
        _events.GetEvent<LayerChangedEvent>()
            .Publish(new LayerChangedPayload(layer, "Added"));
    }

    private void ExecuteDeleteLayer()
    {
        if (_docService.ActiveDocument == null || ActiveLayer == null || Layers.Count <= 1) return;
        var toRemove = ActiveLayer;
        _docService.ActiveDocument.Layers.Remove(toRemove);
        ActiveLayer = Layers.FirstOrDefault();
        _events.GetEvent<LayerChangedEvent>()
            .Publish(new LayerChangedPayload(toRemove, "Removed"));
    }
}
