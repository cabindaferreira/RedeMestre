using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using log4net;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Inventory;
using NETworkManager.Models.Network;
using NETworkManager.Navigation;
using NETworkManager.Notifications;
using NETworkManager.Settings;
using NETworkManager.Utilities;

namespace NETworkManager.Inventory;

/// <summary>
///     Inventory of the running application: loads and saves it, scans the network and monitors it in the background
///     (also while another tool is shown). Used on the UI thread only.
/// </summary>
public sealed class InventoryService : PropertyChangedBase
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(InventoryService));

    /// <summary>
    ///     Largest range that can be scanned (a /16 network).
    /// </summary>
    private const int MaxHosts = 65536;

    // While monitoring, a single lost scan (e.g. a device that restarts) is not reported
    private const int MissedScansUntilOfflineWhileMonitoring = 2;

    private const int NotificationCloseTime = 15;

    // Common services of network devices, printers, cameras, servers and computers (used to guess the type)
    private static readonly int[] Ports = [22, 23, 80, 443, 445, 515, 554, 3389, 8291, 9100];

    private readonly DispatcherTimer _monitoringTimer = new();
    private CancellationTokenSource _cancellationTokenSource;

    private InventoryService()
    {
        try
        {
            var data = InventoryFile.Load(FilePath, out var damagedFilePath);

            data.Devices.ForEach(Devices.Add);
            data.PatchPorts.ForEach(PatchPorts.Add);
            DeviceKeys = data.DeviceKeys;

            if (damagedFilePath != null)
                SetMessage(string.Format(Strings.InventoryDamagedMessage, damagedFilePath), StatusLevel.Warning);
        }
        catch (Exception ex)
        {
            // Not readable (e.g. a network drive that is not connected): never overwrite it in this session
            Log.Error("Could not load the inventory.", ex);

            _isReadOnly = true;
            SetMessage(ex.Message, StatusLevel.Error);
        }

        _monitoringTimer.Tick += async (_, _) => await ScanAsync(SettingsManager.Current.Inventory_ScanRange, true);
    }

    private readonly bool _isReadOnly;

    public static InventoryService Current { get; } = new();

    private static string FilePath => Path.Combine(SettingsManager.GetSettingsFolderLocation(), "Inventory.json");

    public ObservableCollection<DeviceInfo> Devices { get; } = [];

    public ObservableCollection<PatchPortInfo> PatchPorts { get; } = [];

    /// <summary>
    ///     Known SSH keys of the configured devices.
    /// </summary>
    public Dictionary<string, string> DeviceKeys { get; } = [];

    /// <summary>
    ///     Folder for the copies of the device configurations.
    /// </summary>
    public static string BackupFolder => Path.Combine(SettingsManager.GetSettingsFolderLocation(), "DeviceBackups");

    /// <summary>
    ///     Raised when the devices were changed by a scan.
    /// </summary>
    public event EventHandler DevicesUpdated;

    public bool IsScanning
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

    public int HostsScanned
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

    public int HostsToScan
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = 1;

    public string Message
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

    public StatusLevel MessageLevel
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

    private void SetMessage(string message, StatusLevel level)
    {
        MessageLevel = level;
        Message = message;
    }

    public void Save()
    {
        if (_isReadOnly)
            return;

        try
        {
            InventoryFile.Save(FilePath, new InventoryData { Devices = [.. Devices], PatchPorts = [.. PatchPorts], DeviceKeys = DeviceKeys });
        }
        catch (Exception ex)
        {
            Log.Error("Could not save the inventory.", ex);

            SetMessage(string.Format(Strings.InventoryNotSavedMessage, ex.Message), StatusLevel.Error);
        }
    }

    /// <summary>
    ///     Starts or stops the monitoring according to the settings.
    /// </summary>
    public void ApplyMonitoring()
    {
        _monitoringTimer.Stop();

        if (!SettingsManager.Current.Inventory_MonitoringEnabled)
            return;

        _monitoringTimer.Interval = TimeSpan.FromMinutes(Math.Clamp(SettingsManager.Current.Inventory_MonitoringInterval,
            1, 1440));
        _monitoringTimer.Start();
    }

    public void CancelScan()
    {
        _cancellationTokenSource?.Cancel();
    }

    /// <summary>
    ///     Scans the range and merges the result into the inventory.
    /// </summary>
    /// <param name="range">IP range(s), like the input of the IP Scanner.</param>
    /// <param name="isMonitoring">Scan of the monitoring: changes are shown as notification.</param>
    public async Task ScanAsync(string range, bool isMonitoring)
    {
        if (IsScanning || string.IsNullOrWhiteSpace(range))
            return;

        IsScanning = true;
        HostsScanned = 0;
        SetMessage(null, StatusLevel.None);

        _cancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = _cancellationTokenSource.Token;

        try
        {
            var inputs = HostRangeHelper.CreateListFromInput(range).ToList();

            if (HostRangeHelper.GetHostCount(inputs) > MaxHosts)
            {
                SetMessage(string.Format(Strings.InventoryRangeTooLargeMessage, MaxHosts), StatusLevel.Error);
                return;
            }

            var (hosts, _, _) = await HostRangeHelper.ResolveAsync(inputs,
                SettingsManager.Current.Network_ResolveHostnamePreferIPv4, false, cancellationToken);

            HostsToScan = Math.Max(1, hosts.Count);

            var found = await RunScannerAsync(hosts, cancellationToken);

            // This computer always answers. Without any other answer the network itself is probably not connected, the
            // devices would all be reported as offline
            if (found.All(x => x.Role.HasFlag(IPScannerHostRole.LocalComputer)))
            {
                SetMessage(Strings.InventoryNoAnswerMessage, StatusLevel.Warning);
                return;
            }

            var changes = InventoryMerger.Merge(Devices, found.Select(ToDiscoveredDevice),
                hosts.Select(x => x.ipAddress.ToString()).ToHashSet(), DateTime.Now,
                isMonitoring ? MissedScansUntilOfflineWhileMonitoring : 1);

            Save();

            SetMessage(string.Format(Strings.InventoryScanResultMessage, found.Count, changes.Added.Count,
                changes.BackOnline.Count, changes.WentOffline.Count), StatusLevel.Success);

            DevicesUpdated?.Invoke(this, EventArgs.Empty);

            if (isMonitoring)
                Notify(changes, range);
        }
        catch (OperationCanceledException)
        {
            // Canceled by the user: the inventory is unchanged
        }
        catch (Exception ex)
        {
            Log.Error("Error while scanning the network for the inventory.", ex);

            SetMessage(ex.Message, StatusLevel.Error);
        }
        finally
        {
            _cancellationTokenSource.Dispose();
            _cancellationTokenSource = null;

            IsScanning = false;
        }
    }

    private async Task<List<IPScannerHostInfo>> RunScannerAsync(List<(IPAddress ipAddress, string hostname)> hosts,
        CancellationToken cancellationToken)
    {
        var found = new List<IPScannerHostInfo>();
        var foundLock = new Lock();
        var completion = new TaskCompletionSource<ScanCompleteArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        var scanner = new IPScanner(CreateOptions());

        scanner.HostFound += (_, e) =>
        {
            lock (foundLock)
                found.Add(e.Host);
        };

        scanner.HostUpdated += (_, e) =>
        {
            lock (foundLock)
                e.Apply();
        };

        scanner.ScanComplete += (_, e) => completion.TrySetResult(e);

        var progressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        progressTimer.Tick += (_, _) => HostsScanned = scanner.HostsScanned;
        progressTimer.Start();

        try
        {
            scanner.ScanAsync(hosts, cancellationToken);

            var result = await completion.Task;

            if (result.IsCanceled)
                throw new OperationCanceledException(cancellationToken);

            if (result.Exception != null)
                throw result.Exception;
        }
        finally
        {
            progressTimer.Stop();
        }

        return [.. found.Where(x => x.IsReachable)];
    }

    /// <summary>
    ///     Timeouts and SNMP access are the ones of the IP Scanner settings, the checks are what the inventory needs.
    /// </summary>
    private static IPScannerOptions CreateOptions()
    {
        var settings = SettingsManager.Current;

        return new IPScannerOptions
        {
            MaxHostThreads = settings.IPScanner_MaxHostThreads,
            MaxPortThreads = settings.IPScanner_MaxPortThreads,
            MaxWindowsThreads = settings.IPScanner_MaxWindowsThreads,
            ICMPEnabled = true,
            OSGuessEnabled = false,
            ICMPAttempts = settings.IPScanner_ICMPAttempts,
            ICMPTimeout = settings.IPScanner_ICMPTimeout,
            ICMPBufferSize = GlobalStaticConfiguration.LimitICMPBuffer(settings.IPScanner_ICMPBuffer),
            ResolveHostname = true,
            PortScanEnabled = true,
            PortScanPorts = Ports,
            PortScanTimeout = settings.IPScanner_PortScanTimeout,
            PortScanAttempts = settings.IPScanner_PortScanAttempts,
            NetBIOSEnabled = settings.IPScanner_NetBIOSEnabled,
            NetBIOSTimeout = settings.IPScanner_NetBIOSTimeout,
            ARPEnabled = true,
            ResolveMACAddress = true,
            MDNSEnabled = settings.IPScanner_MDNSEnabled,
            MDNSTimeout = settings.IPScanner_MDNSTimeout,
            WebPageEnabled = false,
            WebPagePorts = [],
            WebPageTimeout = settings.IPScanner_WebPageTimeout,
            SNMPEnabled = settings.IPScanner_SNMPEnabled,
            SNMPCredentials = SNMPCredentials.FromCommunity(settings.IPScanner_SNMPVersion,
                settings.IPScanner_SNMPCommunity),
            SNMPTimeout = settings.IPScanner_SNMPTimeout,
            WindowsEnabled = false,
            WindowsTimeout = settings.IPScanner_WindowsTimeout,
            WindowsMaxLogonFailures = settings.IPScanner_WindowsMaxLogonFailures,
            ShowAllResults = false,
            ReportAllHosts = false
        };
    }

    private static DiscoveredDevice ToDiscoveredDevice(IPScannerHostInfo host)
    {
        return new DiscoveredDevice(host.IPAddress.ToString())
        {
            MACAddress = host.MACAddress,
            Hostname = !string.IsNullOrEmpty(host.Hostname) ? host.Hostname : host.SNMPName,
            Vendor = host.Vendor,
            Description = host.SNMPDescription,
            Location = host.SNMPLocation,
            IsGateway = host.Role.HasFlag(IPScannerHostRole.DefaultGateway),
            OpenPorts = [.. host.Ports.Where(x => x.State == PortState.Open).Select(x => x.Port)]
        };
    }

    private static void Notify(InventoryChanges changes, string range)
    {
        var offline = changes.WentOffline.Where(x => x.AlertWhenOffline).ToList();
        var online = changes.BackOnline.Where(x => x.AlertWhenOffline).ToList();
        var added = changes.Added.Where(x => !x.IsAuthorized).ToList();

        var lines = offline.Select(x => CreateLine(x, Strings.DeviceStatus_Offline, NotificationStatus.Down))
            .Concat(added.Select(x => CreateLine(x, Strings.NewDevice, NotificationStatus.Changed)))
            .Concat(online.Select(x => CreateLine(x, Strings.DeviceStatus_Online, NotificationStatus.Up)))
            .ToList();

        if (lines.Count == 0)
            return;

        NotificationManager.Show(new NotificationInfo(ApplicationName.Inventory,
            NotificationStatusHelper.FromChanges(online.Count, offline.Count, added.Count), range,
            NotificationManager.LimitLines(lines), NotificationCloseTime), true, true);
    }

    private static NotificationLine CreateLine(DeviceInfo device, string status, NotificationStatus statusKind)
    {
        var name = device.DisplayName == device.IPAddress ? null : device.DisplayName;

        return new NotificationLine(NotificationLine.JoinText(
            string.IsNullOrEmpty(name) ? device.IPAddress : $"{device.IPAddress} ({name})", device.Vendor), status,
            statusKind);
    }
}
