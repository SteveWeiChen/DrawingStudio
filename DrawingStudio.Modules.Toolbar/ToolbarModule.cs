using DrawingStudio.Modules.Toolbar.Views;
using Prism.Ioc;
using Prism.Modularity;
using Prism.Navigation.Regions;

namespace DrawingStudio.Modules.Toolbar;

public class ToolbarModule : IModule
{
    public void OnInitialized(IContainerProvider containerProvider)
    {
        var regionManager = containerProvider.Resolve<IRegionManager>();
        regionManager.RegisterViewWithRegion<RibbonToolbarView>("RibbonRegion");
    }

    public void RegisterTypes(IContainerRegistry containerRegistry)
    {
        containerRegistry.RegisterForNavigation<RibbonToolbarView>();
    }
}
