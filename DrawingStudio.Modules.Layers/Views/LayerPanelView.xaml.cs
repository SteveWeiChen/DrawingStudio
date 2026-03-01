namespace DrawingStudio.Modules.Layers.Views;

public partial class LayerPanelView : System.Windows.Controls.UserControl
{
    public LayerPanelView(ViewModels.LayerPanelViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
