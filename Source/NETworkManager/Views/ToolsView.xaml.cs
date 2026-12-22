using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class ToolsView
{
    private readonly ToolsViewModel _viewModel = new();

    public ToolsView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void OnViewVisible()
    {
        _viewModel.Search = string.Empty;
        _viewModel.Refresh();
    }
}
