namespace DrawingStudio.Modules.Toolbar.Views;

public partial class RibbonToolbarView : System.Windows.Controls.UserControl
{
    public RibbonToolbarView(ViewModels.RibbonToolbarViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
