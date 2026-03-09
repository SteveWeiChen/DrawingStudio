using DrawingStudio.Core.Events;
using DrawingStudio.Core.Services;
using Prism.Events;
using Prism.Mvvm;

namespace DrawingStudio.App.ViewModels;

public class MainWindowViewModel : BindableBase
{
    private readonly IDocumentService _docService;
    private readonly IEventAggregator _eventAggregator;

    private string _title = "Drawing Studio";
    private string _statusMessage = "就绪";
    private double _cursorX;
    private double _cursorY;
    private double _zoomPercent = 100;

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public double CursorX
    {
        get => _cursorX;
        set => SetProperty(ref _cursorX, value);
    }

    public double CursorY
    {
        get => _cursorY;
        set => SetProperty(ref _cursorY, value);
    }

    public double ZoomPercent
    {
        get => _zoomPercent;
        set => SetProperty(ref _zoomPercent, value);
    }

    public MainWindowViewModel(IDocumentService docService, IEventAggregator eventAggregator)
    {
        _docService = docService;
        _eventAggregator = eventAggregator;

        // 订阅状态栏更新
        _eventAggregator.GetEvent<StatusBarUpdateEvent>()
            .Subscribe(OnStatusBarUpdate, ThreadOption.UIThread);

        // 文档变化时更新标题
        _docService.ActiveDocumentChanged += OnActiveDocumentChanged;
    }

    private void OnStatusBarUpdate(StatusBarPayload payload)
    {
        StatusMessage = payload.Message;
        if (payload.CursorX.HasValue) CursorX = payload.CursorX.Value;
        if (payload.CursorY.HasValue) CursorY = payload.CursorY.Value;

        // 解析缩放百分比（格式："缩放: 75%"）
        if (payload.Message.StartsWith("缩放:") &&
            payload.Message.EndsWith("%"))
        {
            var numStr = payload.Message
                .Replace("缩放:", "")
                .Replace("%", "")
                .Trim();
            if (double.TryParse(numStr, out var pct))
                ZoomPercent = pct;
        }
    }

    private void OnActiveDocumentChanged(object? sender, Core.Models.DrawingDocument? doc)
    {
        if (doc == null)
        {
            Title = "Drawing Studio";
            return;
        }
        Title = $"{doc.Title}{(doc.IsDirty ? " *" : "")} - Drawing Studio";
        doc.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(doc.Title) or nameof(doc.IsDirty))
                Title = $"{doc.Title}{(doc.IsDirty ? " *" : "")} - Drawing Studio";
        };
    }
}
