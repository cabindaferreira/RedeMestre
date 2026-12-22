using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class InventoryView
{
    private readonly InventoryViewModel _viewModel = new();

    public InventoryView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void OnViewHide()
    {
        // The monitoring continues in the background (InventoryService)
    }

    public void OnViewVisible()
    {
    }
}
