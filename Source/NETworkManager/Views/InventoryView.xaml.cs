using System;
using NETworkManager.Navigation;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class InventoryView
{
    private readonly InventoryViewModel _viewModel = new();

    public InventoryView()
    {
        InitializeComponent();
        DataContext = _viewModel;

        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(InventoryViewModel.SelectedTabIndex))
                PageChanged?.Invoke(this, EventArgs.Empty);
        };

        // A port that is selected on the front of the panel
        DataGridPorts.SelectionChanged += (_, _) =>
        {
            if (DataGridPorts.SelectedItem != null)
                DataGridPorts.ScrollIntoView(DataGridPorts.SelectedItem);
        };
    }

    /// <summary>
    ///     Raised when another page is shown (from the header or e.g. to configure a device).
    /// </summary>
    public event EventHandler PageChanged;

    /// <summary>
    ///     Shown page, one of <see cref="MainPage.Devices" /> to <see cref="MainPage.PatchPanels" />.
    /// </summary>
    public MainPage Page
    {
        get => MainPage.Devices + _viewModel.SelectedTabIndex;
        set => _viewModel.SelectedTabIndex = value - MainPage.Devices;
    }

    public void OnViewHide()
    {
        // The monitoring continues in the background (InventoryService)
    }

    public void OnViewVisible()
    {
    }
}
