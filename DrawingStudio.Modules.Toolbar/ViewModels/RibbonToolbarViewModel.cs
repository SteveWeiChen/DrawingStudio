using DrawingStudio.Core.Events;
using DrawingStudio.Core.Services;
using Prism.Commands;
using Prism.Events;
using Prism.Mvvm;

namespace DrawingStudio.Modules.Toolbar.ViewModels;

public class RibbonToolbarViewModel : BindableBase
{
    private readonly IDocumentService       _docService;
    private readonly ICommandHistoryService _history;
    private readonly ISelectionService      _selection;
    private readonly ISnapService           _snapService;
    private readonly IEventAggregator       _events;

    // ── 当前激活工具 ──────────────────────────────────────────────────────
    private DrawingToolType _activeTool = DrawingToolType.Select;

    public bool IsSelectActive    { get => _activeTool == DrawingToolType.Select;          set { if (value) SetTool(DrawingToolType.Select); } }
    public bool IsLineActive      { get => _activeTool == DrawingToolType.Line;            set { if (value) SetTool(DrawingToolType.Line); } }
    public bool IsRectActive      { get => _activeTool == DrawingToolType.Rectangle;       set { if (value) SetTool(DrawingToolType.Rectangle); } }
    public bool IsCircleActive    { get => _activeTool == DrawingToolType.Circle;          set { if (value) SetTool(DrawingToolType.Circle); } }
    public bool IsPolylineActive  { get => _activeTool == DrawingToolType.Polyline;        set { if (value) SetTool(DrawingToolType.Polyline); } }
    public bool IsDimActive       { get => _activeTool == DrawingToolType.LinearDimension; set { if (value) SetTool(DrawingToolType.LinearDimension); } }
    public bool IsTextActive      { get => _activeTool == DrawingToolType.Text;            set { if (value) SetTool(DrawingToolType.Text); } }

    // ── 网格/捕捉 ─────────────────────────────────────────────────────────
    public bool IsGridVisible
    {
        get => _snapService.IsGridVisible;
        set
        {
            _snapService.IsGridVisible = value;
            RaisePropertyChanged();
            _events.GetEvent<RedrawRequestedEvent>().Publish();
        }
    }

    public bool IsSnapEnabled
    {
        get => _snapService.EnabledModes != SnapMode.None;
        set
        {
            _snapService.EnabledModes = value
                ? SnapMode.Endpoint | SnapMode.Midpoint | SnapMode.Center | SnapMode.Grid
                : SnapMode.None;
            RaisePropertyChanged();
        }
    }

    // ── 撤销/重做提示 ─────────────────────────────────────────────────────
    public string UndoTooltip => _history.CanUndo ? $"撤销: {_history.UndoDescription}" : "无可撤销操作";
    public string RedoTooltip => _history.CanRedo ? $"重做: {_history.RedoDescription}" : "无可重做操作";

    // ── 命令 ──────────────────────────────────────────────────────────────

    // 工具命令
    public DelegateCommand SelectToolCommand    { get; }
    public DelegateCommand LineToolCommand      { get; }
    public DelegateCommand RectToolCommand      { get; }
    public DelegateCommand CircleToolCommand    { get; }
    public DelegateCommand PolylineToolCommand  { get; }
    public DelegateCommand DimensionToolCommand { get; }
    public DelegateCommand TextToolCommand      { get; }

    // 文件命令
    public DelegateCommand NewDocumentCommand { get; }
    public DelegateCommand OpenCommand        { get; }
    public DelegateCommand SaveCommand        { get; }
    public DelegateCommand SaveAsCommand      { get; }

    // 编辑命令
    public DelegateCommand UndoCommand           { get; }
    public DelegateCommand RedoCommand           { get; }
    public DelegateCommand DeleteSelectedCommand { get; }
    public DelegateCommand SelectAllCommand      { get; }
    public DelegateCommand ClearSelectionCommand { get; }

    // 视图命令
    public DelegateCommand FitToPageCommand { get; }
    public DelegateCommand ZoomInCommand    { get; }
    public DelegateCommand ZoomOutCommand   { get; }
    public DelegateCommand Zoom100Command   { get; }

    // 导出命令
    public DelegateCommand ExportDxfCommand   { get; }
    public DelegateCommand ExportPdfCommand   { get; }
    public DelegateCommand ExportImageCommand { get; }
    public DelegateCommand PrintPreviewCommand { get; }
    public DelegateCommand PrintCommand       { get; }

    public RibbonToolbarViewModel(
        IDocumentService docService,
        ICommandHistoryService history,
        ISelectionService selection,
        ISnapService snapService,
        IEventAggregator events)
    {
        _docService  = docService;
        _history     = history;
        _selection   = selection;
        _snapService = snapService;
        _events      = events;

        // ── 工具命令 ──────────────────────────────────────────────
        SelectToolCommand    = new DelegateCommand(() => SetTool(DrawingToolType.Select));
        LineToolCommand      = new DelegateCommand(() => SetTool(DrawingToolType.Line));
        RectToolCommand      = new DelegateCommand(() => SetTool(DrawingToolType.Rectangle));
        CircleToolCommand    = new DelegateCommand(() => SetTool(DrawingToolType.Circle));
        PolylineToolCommand  = new DelegateCommand(() => SetTool(DrawingToolType.Polyline));
        DimensionToolCommand = new DelegateCommand(() => SetTool(DrawingToolType.LinearDimension));
        TextToolCommand      = new DelegateCommand(() => SetTool(DrawingToolType.Text));

        // ── 文件命令 ──────────────────────────────────────────────
        NewDocumentCommand = new DelegateCommand(() => _docService.NewDocument());
        OpenCommand        = new DelegateCommand(ExecuteOpen);
        SaveCommand        = new DelegateCommand(async () =>
        {
            if (_docService.ActiveDocument != null)
                await _docService.SaveDocumentAsync(_docService.ActiveDocument);
        });
        SaveAsCommand = new DelegateCommand(ExecuteSaveAs);

        // ── 编辑命令 ──────────────────────────────────────────────
        UndoCommand = new DelegateCommand(
            () => { if (_docService.ActiveDocument != null) _history.Undo(_docService.ActiveDocument); RefreshHistoryTooltips(); },
            () => _history.CanUndo);
        RedoCommand = new DelegateCommand(
            () => { if (_docService.ActiveDocument != null) _history.Redo(_docService.ActiveDocument); RefreshHistoryTooltips(); },
            () => _history.CanRedo);

        DeleteSelectedCommand = new DelegateCommand(() =>
        {
            if (_docService.ActiveDocument == null || !_selection.HasSelection) return;
            var cmd = new DrawingStudio.Core.Commands.DeleteElementsCommand(_selection.SelectedElements);
            _history.Execute(cmd, _docService.ActiveDocument);
            _selection.ClearSelection();
            _events.GetEvent<RedrawRequestedEvent>().Publish();
        }, () => _selection.HasSelection);

        SelectAllCommand = new DelegateCommand(() =>
        {
            if (_docService.ActiveDocument == null) return;
            _selection.SelectRange(_docService.ActiveDocument.GetVisibleElements());
            _events.GetEvent<RedrawRequestedEvent>().Publish();
        });

        ClearSelectionCommand = new DelegateCommand(() =>
        {
            _selection.ClearSelection();
            _events.GetEvent<RedrawRequestedEvent>().Publish();
        });

        // ── 视图命令 ──────────────────────────────────────────────
        FitToPageCommand = new DelegateCommand(() =>
            _events.GetEvent<FitToPageEvent>().Publish());
        ZoomInCommand  = new DelegateCommand(() =>
            _events.GetEvent<ZoomStepEvent>().Publish(1.25));
        ZoomOutCommand = new DelegateCommand(() =>
            _events.GetEvent<ZoomStepEvent>().Publish(1.0 / 1.25));
        Zoom100Command = new DelegateCommand(() =>
            _events.GetEvent<ZoomStepEvent>().Publish(0)); // 0 = reset to 100%

        // ── 导出命令（桩，后续实现）───────────────────────────────
        ExportDxfCommand    = new DelegateCommand(() => { /* TODO */ });
        ExportPdfCommand    = new DelegateCommand(() => { /* TODO */ });
        ExportImageCommand  = new DelegateCommand(() => { /* TODO */ });
        PrintPreviewCommand = new DelegateCommand(() => { /* TODO */ });
        PrintCommand        = new DelegateCommand(() => { /* TODO */ });

        // 监听历史变化，刷新撤销/重做按钮
        _history.HistoryChanged += (_, _) =>
        {
            UndoCommand.RaiseCanExecuteChanged();
            RedoCommand.RaiseCanExecuteChanged();
            RefreshHistoryTooltips();
        };
    }

    private void SetTool(DrawingToolType tool)
    {
        _activeTool = tool;
        _events.GetEvent<ToolChangedEvent>().Publish(tool);
        RaisePropertyChanged(nameof(IsSelectActive));
        RaisePropertyChanged(nameof(IsLineActive));
        RaisePropertyChanged(nameof(IsRectActive));
        RaisePropertyChanged(nameof(IsCircleActive));
        RaisePropertyChanged(nameof(IsPolylineActive));
        RaisePropertyChanged(nameof(IsDimActive));
        RaisePropertyChanged(nameof(IsTextActive));
    }

    private void RefreshHistoryTooltips()
    {
        RaisePropertyChanged(nameof(UndoTooltip));
        RaisePropertyChanged(nameof(RedoTooltip));
    }

    private void ExecuteOpen()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "DXF 文件|*.dxf|所有文件|*.*",
            Title  = "打开图纸"
        };
        if (dlg.ShowDialog() == true)
            _ = _docService.OpenDocumentAsync(dlg.FileName);
    }

    private void ExecuteSaveAs()
    {
        if (_docService.ActiveDocument == null) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter   = "DXF 文件|*.dxf|所有文件|*.*",
            Title    = "另存为",
            FileName = _docService.ActiveDocument.Title
        };
        if (dlg.ShowDialog() == true)
            _ = _docService.SaveDocumentAsAsync(_docService.ActiveDocument, dlg.FileName);
    }
}
