using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Inventory;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Export;
using NETworkManager.Models.Inventory;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;

namespace NETworkManager.ViewModels;

/// <summary>
/// View model of the device inventory and the ports of the patch panels.
/// </summary>
public class InventoryViewModel : ViewModelBase
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(InventoryViewModel));

    private readonly SearchDelay _deviceSearchDelay;
    private readonly SearchDelay _portSearchDelay;
    private readonly bool _isLoading;

    public InventoryViewModel()
    {
        _isLoading = true;

        DevicesView = CollectionViewSource.GetDefaultView(Service.Devices);
        ((ListCollectionView)DevicesView).CustomSort = Comparer<DeviceInfo>.Create((x, y) =>
            CompareIPAddresses(x.IPAddress, y.IPAddress));
        DevicesView.Filter = x => x is DeviceInfo device && Matches(DeviceSearch, device.Name, device.Hostname,
            device.IPAddress, device.MACAddress, device.Vendor, device.Location, device.Notes,
            ResourceTranslator.Translate(ResourceIdentifier.DeviceType, device.Type),
            ResourceTranslator.Translate(ResourceIdentifier.DeviceStatus, device.Status),
            device.IsAuthorized ? null : Strings.NewDevice);

        PortsView = CollectionViewSource.GetDefaultView(Service.PatchPorts);
        ((ListCollectionView)PortsView).CustomSort = Comparer<PatchPortInfo>.Create(ComparePorts);
        PortsView.Filter = x => x is PatchPortInfo port && Matches(PortSearch, port.Panel, port.Port, port.Outlet,
            port.Switch, port.SwitchPort, port.VLAN, port.Notes);

        _deviceSearchDelay = new SearchDelay(GlobalStaticConfiguration.SearchDispatcherTimerTimeSpan, DevicesView.Refresh);
        _portSearchDelay = new SearchDelay(GlobalStaticConfiguration.SearchDispatcherTimerTimeSpan, PortsView.Refresh);

        Service.DevicesUpdated += (_, _) => DevicesView.Refresh();
        DevicesView.CollectionChanged += (_, _) => OnPropertyChanged(nameof(DevicesSummary));
        Service.PatchPorts.CollectionChanged += (_, _) => UpdatePatchPanels();

        UpdatePatchPanels();

        Range = SettingsManager.Current.Inventory_ScanRange;
        MonitoringEnabled = SettingsManager.Current.Inventory_MonitoringEnabled;
        SelectedMonitoringInterval = MonitoringIntervals.FirstOrDefault(x =>
            x.Key == SettingsManager.Current.Inventory_MonitoringInterval, MonitoringIntervals[1]);

        _isLoading = false;

        if (string.IsNullOrEmpty(Range))
            _ = DetectSubnetAsync();
    }

    public InventoryService Service => InventoryService.Current;

    public NetworkDiagnosisViewModel Diagnosis => NetworkDiagnosisViewModel.Current;

    public DeviceConfigurationViewModel Configuration { get; } = new();

    public int SelectedTabIndex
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

    private const int ConfigurationTabIndex = 2;

    /// <summary>
    /// Opens the configuration of the selected device.
    /// </summary>
    public ICommand ConfigureDeviceCommand => new RelayCommand(_ =>
    {
        Configuration.SetHost(SelectedDevice.IPAddress);
        SelectedTabIndex = ConfigurationTabIndex;
    }, _ => SelectedDevice != null && SelectedDevices.Count == 1);

    public ICollectionView DevicesView { get; }

    public string DevicesSummary => string.Format(Strings.DevicesSummaryMessage, Service.Devices.Count,
        Service.Devices.Count(x => x.Status == DeviceStatus.Offline), Service.Devices.Count(x => !x.IsAuthorized));

    // Colors of the VLANs on the dark panel, used again if there are more VLANs
    private static readonly Brush[] VlanBrushes =
    [
        .. new[] { 0x16CDFF, 0xFFBD66, 0x5FD598, 0xC9A6FF, 0xFF8A8A, 0xF4E06D }.Select(x =>
            CreateBrush(Color.FromRgb((byte)(x >> 16), (byte)(x >> 8), (byte)x)))
    ];

    private static readonly Brush FreePortBrush = CreateBrush(Color.FromRgb(0x3C, 0x55, 0x77));

    private static readonly Brush NoVlanBrush = CreateBrush(Color.FromRgb(0xC3, 0xD3, 0xE0));

    private static SolidColorBrush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();

        return brush;
    }

    public IReadOnlyList<PatchPanelViewModel> PatchPanels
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

    public IReadOnlyList<VlanLegend> VlanLegends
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

    private void UpdatePatchPanels()
    {
        VlanLegends =
        [
            .. Service.PatchPorts.Select(x => x.VLAN?.Trim()).Where(x => !string.IsNullOrEmpty(x)).Distinct()
                .OrderBy(x => x.Length).ThenBy(x => x, StringComparer.OrdinalIgnoreCase)
                .Select((x, i) => new VlanLegend(x, VlanBrushes[i % VlanBrushes.Length]))
        ];

        PatchPanels =
        [
            .. PatchPanelLayout.Create(Service.PatchPorts).Select(panel => new PatchPanelViewModel(panel.Name,
                [.. panel.Slots.Select(slot => CreateSlot(panel.Name, slot))]))
        ];

        UpdateSelectedSlot();
    }

    private PatchSlotViewModel CreateSlot(string panel, PatchPanelSlot slot)
    {
        var brush = slot.Info == null
            ? FreePortBrush
            : VlanLegends.FirstOrDefault(x => x.Name == slot.Info.VLAN?.Trim())?.Brush ?? NoVlanBrush;

        return new PatchSlotViewModel(panel, slot, brush, slot.Info == null
            ? new RelayCommand(_ => { _ = ShowPortDialogAsync(null, new PatchPortInfo { Panel = panel, Port = slot.Port }); },
                _ => !DialogHelper.IsAnyDialogOpen())
            : new RelayCommand(_ =>
            {
                // The port may be hidden by the search
                PortSearch = string.Empty;
                ApplyPortSearchCommand.Execute(null);
                SelectedPort = slot.Info;
            }));
    }

    private void UpdateSelectedSlot()
    {
        foreach (var slot in PatchPanels.SelectMany(x => x.Slots))
            slot.IsSelected = slot.Info != null && ReferenceEquals(slot.Info, SelectedPort);
    }

    public ICollectionView PortsView { get; }

    public string Range
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();

            if (!_isLoading)
                SettingsManager.Current.Inventory_ScanRange = value;
        }
    }

    public bool MonitoringEnabled
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();

            if (_isLoading)
                return;

            SettingsManager.Current.Inventory_MonitoringEnabled = value;
            Service.ApplyMonitoring();
        }
    }

    public List<KeyValuePair<int, string>> MonitoringIntervals { get; } =
        [.. new[] { 1, 5, 15, 30, 60 }.Select(x => KeyValuePair.Create(x, string.Format(Strings.EveryXMinutes, x)))];

    public KeyValuePair<int, string> SelectedMonitoringInterval
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();

            if (_isLoading)
                return;

            SettingsManager.Current.Inventory_MonitoringInterval = value.Key;
            Service.ApplyMonitoring();
        }
    }

    public string DeviceSearch
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();

            _deviceSearchDelay.Restart();
        }
    }

    public string PortSearch
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();

            _portSearchDelay.Restart();
        }
    }

    public ICommand ApplyDeviceSearchCommand => _deviceSearchDelay.ApplyCommand;

    public ICommand ApplyPortSearchCommand => _portSearchDelay.ApplyCommand;

    public DeviceInfo SelectedDevice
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

    public IList SelectedDevices
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new ArrayList();

    public PatchPortInfo SelectedPort
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();

            UpdateSelectedSlot();
        }
    }

    public IList SelectedPorts
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new ArrayList();

    public ICommand ScanCommand => new RelayCommand(_ => ScanAction());

    private void ScanAction()
    {
        if (Service.IsScanning)
            Service.CancelScan();
        else
            _ = Service.ScanAsync(Range, false);
    }

    public ICommand DetectSubnetCommand => new RelayCommand(_ => { _ = DetectSubnetAsync(); }, _ => !Service.IsScanning);

    private async Task DetectSubnetAsync()
    {
        try
        {
            var subnet = NetworkInterface.GetLocalSubnets(await NetworkInterface.GetNetworkInterfacesAsync())
                .FirstOrDefault(x => !x.IsLinkLocal);

            if (subnet != null)
                Range = subnet.Subnet;
        }
        catch (Exception ex)
        {
            Log.Error("Could not detect the local subnet.", ex);
        }
    }

    public ICommand AuthorizeCommand => new RelayCommand(_ => AuthorizeAction(), _ => SelectedDevices.Count > 0);

    private void AuthorizeAction()
    {
        foreach (var device in SelectedDevices.Cast<DeviceInfo>())
            device.IsAuthorized = true;

        OnPropertyChanged(nameof(DevicesSummary));
        Service.Save();
    }

    public ICommand AddDeviceCommand => new RelayCommand(_ => { _ = ShowDeviceDialogAsync(null); }, _ => !DialogHelper.IsAnyDialogOpen());

    public ICommand EditDeviceCommand => new RelayCommand(_ => { _ = ShowDeviceDialogAsync(SelectedDevice); },
        _ => SelectedDevice != null && SelectedDevices.Count == 1 && !DialogHelper.IsAnyDialogOpen());

    private Task ShowDeviceDialogAsync(DeviceInfo info)
    {
        var isNew = info == null;

        info ??= new DeviceInfo { FirstSeen = DateTime.Now, IsAuthorized = true };

        var childWindow = new DeviceChildWindow { Title = isNew ? Strings.AddDevice : Strings.EditDevice };

        childWindow.DataContext = new DeviceViewModel(instance =>
        {
            CloseDialog(childWindow);

            instance.ApplyTo(info);

            if (isNew)
                Service.Devices.Add(info);

            Service.Save();
            DevicesView.Refresh();
        }, _ => CloseDialog(childWindow), info);

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    public ICommand DeleteDevicesCommand => new RelayCommand(_ => { _ = DeleteDevicesAsync(); },
        _ => SelectedDevices.Count > 0 && !DialogHelper.IsAnyDialogOpen());

    private async Task DeleteDevicesAsync()
    {
        var items = SelectedDevices.Cast<DeviceInfo>().ToList();

        if (!await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow, Strings.DeleteDevices,
                Strings.DeleteDevicesMessage + Environment.NewLine + Environment.NewLine +
                DialogHelper.FormatItemList(items.Select(x => x.DisplayName)), ChildWindowIcon.Info, Strings.Delete))
            return;

        foreach (var item in items)
            Service.Devices.Remove(item);

        Service.Save();
    }

    public ICommand ExportDevicesCommand => new RelayCommand(_ => { _ = ExportDevicesAsync(); },
        _ => Service.Devices.Count > 0 && !DialogHelper.IsAnyDialogOpen());

    private Task ExportDevicesAsync()
    {
        return ExportAsync(instance => DevicesView.GetItemsInViewOrder<DeviceInfo>(instance.ExportAll, SelectedDevices),
            ExportManager.Export, SelectedDevices.Count > 0);
    }

    public ICommand AddPortCommand => new RelayCommand(_ => { _ = ShowPortDialogAsync(null); }, _ => !DialogHelper.IsAnyDialogOpen());

    public ICommand EditPortCommand => new RelayCommand(_ => { _ = ShowPortDialogAsync(SelectedPort); },
        _ => SelectedPort != null && SelectedPorts.Count == 1 && !DialogHelper.IsAnyDialogOpen());

    private Task ShowPortDialogAsync(PatchPortInfo info, PatchPortInfo template = null)
    {
        var isNew = info == null;

        info ??= template ?? new PatchPortInfo { Panel = SelectedPort?.Panel, Switch = SelectedPort?.Switch };

        var childWindow = new PatchPortChildWindow { Title = isNew ? Strings.AddPort : Strings.EditPort };

        childWindow.DataContext = new PatchPortViewModel(instance =>
        {
            CloseDialog(childWindow);

            instance.ApplyTo(info);

            if (isNew)
                Service.PatchPorts.Add(info);

            Service.Save();
            PortsView.Refresh();
            UpdatePatchPanels();
        }, _ => CloseDialog(childWindow), info);

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    public ICommand DeletePortsCommand => new RelayCommand(_ => { _ = DeletePortsAsync(); },
        _ => SelectedPorts.Count > 0 && !DialogHelper.IsAnyDialogOpen());

    private async Task DeletePortsAsync()
    {
        var items = SelectedPorts.Cast<PatchPortInfo>().ToList();

        if (!await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow, Strings.DeletePorts,
                Strings.DeletePortsMessage + Environment.NewLine + Environment.NewLine +
                DialogHelper.FormatItemList(items.Select(x => $"{x.Panel} / {x.Port}")), ChildWindowIcon.Info, Strings.Delete))
            return;

        foreach (var item in items)
            Service.PatchPorts.Remove(item);

        Service.Save();
    }

    public ICommand ExportPortsCommand => new RelayCommand(_ => { _ = ExportPortsAsync(); },
        _ => Service.PatchPorts.Count > 0 && !DialogHelper.IsAnyDialogOpen());

    private Task ExportPortsAsync()
    {
        return ExportAsync(instance => PortsView.GetItemsInViewOrder<PatchPortInfo>(instance.ExportAll, SelectedPorts),
            ExportManager.Export, SelectedPorts.Count > 0);
    }

    public ICommand ReportCommand => new RelayCommand(_ => { _ = ReportAsync(); },
        _ => Service.Devices.Count + Service.PatchPorts.Count > 0 && !DialogHelper.IsAnyDialogOpen());

    /// <summary>
    /// Saves the report as HTML file and opens it in the browser, which can print it or save it as PDF.
    /// </summary>
    private async Task ReportAsync()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "HTML | *.html",
            FileName = $"RedeMestre-{DateTime.Now:yyyy-MM-dd}.html"
        };

        if (dialog.ShowDialog(Application.Current.MainWindow) != true)
            return;

        try
        {
            await File.WriteAllTextAsync(dialog.FileName, InventoryReport.CreateHtml(
                [.. Service.Devices.OrderBy(x => x.IPAddress, Comparer<string>.Create(CompareIPAddresses))],
                [.. Service.PatchPorts.Order(Comparer<PatchPortInfo>.Create(ComparePorts))], DateTime.Now));

            ExternalProcessStarter.RunProcess(dialog.FileName);
        }
        catch (Exception ex)
        {
            Log.Error("Could not create the report.", ex);

            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);
        }
    }

    private static Task ExportAsync<T>(Func<ExportViewModel, IReadOnlyList<T>> getItems,
        Action<string, ExportFileType, IReadOnlyList<T>> export, bool hasSelection)
    {
        var childWindow = new ExportChildWindow { Title = Strings.Export };

        childWindow.DataContext = new ExportViewModel(async instance =>
            {
                CloseDialog(childWindow);

                try
                {
                    var items = getItems(instance);

                    await Task.Run(() => export(instance.FilePath, instance.FileType, items));
                }
                catch (Exception ex)
                {
                    Log.Error("Error while exporting data as " + instance.FileType, ex);

                    await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                        Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine + Environment.NewLine +
                        ex.Message, ChildWindowIcon.Error);
                }

                SettingsManager.Current.Inventory_ExportFileType = instance.FileType;
                SettingsManager.Current.Inventory_ExportFilePath = instance.FilePath;
            }, _ => CloseDialog(childWindow), [ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json], hasSelection,
            SettingsManager.Current.Inventory_ExportFileType, SettingsManager.Current.Inventory_ExportFilePath);

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    private static void CloseDialog(ChildWindow childWindow)
    {
        childWindow.IsOpen = false;
        ConfigurationManager.Current.IsChildWindowOpen = false;
    }

    private static bool Matches(string search, params string[] values)
    {
        return string.IsNullOrWhiteSpace(search) ||
               values.Any(x => x?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true);
    }

    private static int CompareIPAddresses(string x, string y)
    {
        return IPAddress.TryParse(x, out var first) && IPAddress.TryParse(y, out var second)
            ? IPAddressHelper.CompareIPAddresses(first, second)
            : string.CompareOrdinal(x, y);
    }

    private static int ComparePorts(PatchPortInfo x, PatchPortInfo y)
    {
        var panel = string.Compare(x.Panel, y.Panel, StringComparison.CurrentCultureIgnoreCase);

        if (panel != 0)
            return panel;

        // "2" before "10"
        return int.TryParse(x.Port, out var first) && int.TryParse(y.Port, out var second)
            ? first.CompareTo(second)
            : string.Compare(x.Port, y.Port, StringComparison.CurrentCultureIgnoreCase);
    }
}
