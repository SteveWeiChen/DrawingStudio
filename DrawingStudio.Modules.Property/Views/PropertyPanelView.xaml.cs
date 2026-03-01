namespace DrawingStudio.Modules.Property.Views;

public partial class PropertyPanelView : System.Windows.Controls.UserControl
{
    public PropertyPanelView(ViewModels.PropertyPanelViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
