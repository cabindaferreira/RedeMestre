using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Windows.Input;
using NETworkManager.Inventory;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Inventory;
using NETworkManager.Navigation;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

/// <summary>
/// Alert on the home page with the page that shows more about it.
/// </summary>
public record HomeAlert(string Title, string Detail, ICommand OpenCommand);

/// <summary>
/// View model of the home page: state of the network, alerts and the most common tasks.
/// </summary>
public class HomeViewModel : ViewModelBase
{
    // More are shown on the page of the devices
    private const int MaxAlerts = 6;

    public HomeViewModel()
    {
        Diagnosis.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(NetworkDiagnosisViewModel.IsRunning)
                or nameof(NetworkDiagnosisViewModel.Findings) or nameof(NetworkDiagnosisViewModel.LastCheck))
                Refresh();
        };

        InventoryService.Current.DevicesUpdated += (_, _) => Refresh();
        ((INotifyCollectionChanged)InventoryService.Current.Devices).CollectionChanged += (_, _) => Refresh();

        Refresh();
    }

    public NetworkDiagnosisViewModel Diagnosis => NetworkDiagnosisViewModel.Current;

    public string Title
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Subtitle
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<HomeAlert> Alerts
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ICommand OpenPageCommand { get; } = new RelayCommand(x => NavigationManager.OpenPage((MainPage)x));

    /// <summary>
    /// Opens the page of the diagnosis and starts it.
    /// </summary>
    public ICommand DiagnoseCommand => new RelayCommand(_ =>
    {
        NavigationManager.OpenPage(MainPage.Diagnose);

        if (Diagnosis.DiagnoseCommand.CanExecute(null))
            Diagnosis.DiagnoseCommand.Execute(null);
    });

    public void Refresh()
    {
        var alerts = Diagnosis.Findings
            .Select(x => new HomeAlert(x.Title, x.Subject, CreateOpenCommand(MainPage.Diagnose)))
            .Concat(InventoryService.Current.Devices
                .Where(x => x.Status == DeviceStatus.Offline && x.AlertWhenOffline)
                .Select(x => new HomeAlert(string.Format(Strings.DeviceIsOffline, x.DisplayName), GetPlace(x),
                    CreateOpenCommand(MainPage.Devices))))
            .Concat(InventoryService.Current.Devices.Where(x => !x.IsAuthorized)
                .Select(x => new HomeAlert(Strings.NewDevice, GetDetail(x), CreateOpenCommand(MainPage.Devices))))
            .ToList();

        Alerts = [.. alerts.Take(MaxAlerts)];

        if (Diagnosis.LastCheck == null)
        {
            Title = Strings.HomeChecking;
            Subtitle = null;
            return;
        }

        Title = Diagnosis.IsRunning ? Strings.HomeChecking :
            Diagnosis.Path.Any(x => x.Level == StatusLevel.Error) ? Strings.HomeInterrupted :
            alerts.Count > 0 ? string.Format(Strings.HomeConnectedWithAlerts, alerts.Count) : Strings.HomeConnected;
        Subtitle = string.Format(Strings.LastCheckAt, Diagnosis.LastCheck.Value.ToShortTimeString());
    }

    private static RelayCommand CreateOpenCommand(MainPage page)
    {
        return new RelayCommand(_ => NavigationManager.OpenPage(page));
    }

    private static string GetDetail(DeviceInfo device)
    {
        return device.DisplayName == device.IPAddress ? GetPlace(device) : $"{device.DisplayName}, {GetPlace(device)}";
    }

    private static string GetPlace(DeviceInfo device)
    {
        return string.Join(", ",
            new[] { device.IPAddress, device.Location }.Where(x => !string.IsNullOrEmpty(x)));
    }
}
