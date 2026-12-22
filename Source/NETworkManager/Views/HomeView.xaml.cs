using System;
using System.Windows;
using NETworkManager.Settings;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class HomeView
{
    private readonly HomeViewModel _viewModel = new();

    // Created when the details are opened the first time: its widgets check the network and use web services
    private DashboardView _dashboardView;

    private bool _isViewVisible = true;
    private bool _isOutdated;

    public HomeView()
    {
        InitializeComponent();
        DataContext = _viewModel;

        Check();
    }

    private void Check()
    {
        // Checked again the next time if a check is already running
        _isOutdated = _viewModel.Diagnosis.IsRunning;
        _ = _viewModel.Diagnosis.CheckAsync();
    }

    private void CheckIfOutdated()
    {
        if (_isOutdated ||
            DateTime.Now - _viewModel.Diagnosis.LastCheck >= GlobalStaticConfiguration.Dashboard_RecheckInterval)
            Check();
    }

    public void OnViewVisible()
    {
        _isViewVisible = true;

        _viewModel.Refresh();
        CheckIfOutdated();

        if (ExpanderDetails.IsExpanded)
            _dashboardView?.OnViewVisible();
    }

    public void OnViewHide()
    {
        _isViewVisible = false;

        if (ExpanderDetails.IsExpanded)
            _dashboardView?.OnViewHide();
    }

    /// <summary>
    ///     Called by the main window when it is shown again (from the tray or minimized).
    /// </summary>
    public void OnMainWindowShown()
    {
        if (!_isViewVisible)
            return;

        CheckIfOutdated();
        _dashboardView?.OnMainWindowShown();
    }

    /// <summary>
    ///     Called by the main window when it is minimized or hidden to the tray.
    /// </summary>
    public void OnMainWindowHidden()
    {
        _dashboardView?.OnMainWindowHidden();
    }

    /// <summary>
    ///     Called by the main window when the network has changed (addresses, adapter connected or disconnected).
    /// </summary>
    public void OnNetworkChanged(bool isMainWindowShown)
    {
        if (_isViewVisible && isMainWindowShown)
            Check();
        else
            _isOutdated = true;

        _dashboardView?.OnNetworkChanged(isMainWindowShown);
    }

    private void ExpanderDetails_OnExpanded(object sender, RoutedEventArgs e)
    {
        // Also raised by expanders inside the widgets
        if (!ReferenceEquals(e.OriginalSource, ExpanderDetails))
            return;

        if (_dashboardView == null)
            ContentControlDetails.Content = _dashboardView = new DashboardView();
        else
            _dashboardView.OnViewVisible();
    }

    private void ExpanderDetails_OnCollapsed(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ExpanderDetails))
            _dashboardView?.OnViewHide();
    }
}
