using DryIoc;
using DrawingStudio.App.ViewModels;
using DrawingStudio.Core.Services;
using DrawingStudio.Infrastructure.Rendering;
using DrawingStudio.Infrastructure.Services;
using DrawingStudio.Modules.Canvas;
using DrawingStudio.Modules.Layers;
using DrawingStudio.Modules.Property;
using DrawingStudio.Modules.Toolbar;
using Prism.DryIoc;
using Prism.Ioc;
using Prism.Modularity;

namespace DrawingStudio.App;

public partial class App : PrismApplication
{
    protected override System.Windows.Window CreateShell()
        => Container.Resolve<MainWindow>();

    protected override void RegisterTypes(IContainerRegistry containerRegistry)
    {
        // ── 基础服务（单例）─────────────────────────────────────────────
        containerRegistry.RegisterSingleton<IDocumentService, DocumentService>();
        containerRegistry.RegisterSingleton<ICommandHistoryService, CommandHistoryService>();
        containerRegistry.RegisterSingleton<ISnapService, SnapService>();
        containerRegistry.RegisterSingleton<ISelectionService, SelectionService>();

        // ── 渲染相关（单例）─────────────────────────────────────────────
        containerRegistry.RegisterSingleton<CoordinateTransform>();
        containerRegistry.RegisterSingleton<DrawingRenderer>();

        // ── 主窗口 ViewModel ─────────────────────────────────────────────
        containerRegistry.RegisterForNavigation<MainWindow, MainWindowViewModel>();
    }

    protected override void ConfigureModuleCatalog(IModuleCatalog moduleCatalog)
    {
        // 注册所有 Prism 模块（按加载顺序）
        moduleCatalog.AddModule<ToolbarModule>();
        moduleCatalog.AddModule<CanvasModule>();
        moduleCatalog.AddModule<LayersModule>();
        moduleCatalog.AddModule<PropertyModule>();
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        // 启动时自动创建一个新文档
        var docService = Container.Resolve<IDocumentService>();
        docService.NewDocument();
    }
}
