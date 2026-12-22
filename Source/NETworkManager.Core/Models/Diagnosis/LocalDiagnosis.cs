using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Inventory;
using NETworkManager.Models.Network;
using SystemNetworkInterface = System.Net.NetworkInformation.NetworkInterface;

namespace NETworkManager.Models.Diagnosis;

/// <summary>
///     Finds out why the network of this computer doesn't work: from the cable to the internet. The rules are part of the
///     application, it works without internet connection.
/// </summary>
public static class LocalDiagnosis
{
    private const int Pings = 10;

    // Two devices with the same IP address answer in random order
    private const int ArpRequests = 5;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    // Servers with a well-known IP address (no DNS needed). One answer is enough
    private static readonly string[] InternetHosts = ["1.1.1.1", "8.8.8.8", "9.9.9.9"];

    private const string DnsTestHost = "www.msftconnecttest.com";

    /// <summary>
    ///     Finds the cause. Consequences of a problem are not listed (e.g. no DNS without a cable).
    /// </summary>
    public static List<LocalFinding> Analyze(LocalNetworkState state)
    {
        var findings = state.DeviceConflicts
            .Select(x => new LocalFinding(LocalProblem.DeviceIPAddressConflict, x)).ToList();

        var cause = FindCause(state);

        if (cause != null)
            findings.Insert(0, cause);

        return findings;
    }

    private static LocalFinding FindCause(LocalNetworkState state)
    {
        if (!state.HasAdapter)
            return new LocalFinding(LocalProblem.NoAdapter);

        if (!state.IsConnected)
            return new LocalFinding(LocalProblem.CableDisconnected, state.AdapterName);

        if (state.IsDuplicate)
            return new LocalFinding(LocalProblem.DuplicateIPAddress, state.IPAddress,
                state.IsDhcpEnabled ? LocalFix.RenewAddress : null);

        if (state.IsLinkLocal || state.IPAddress == null)
            return new LocalFinding(LocalProblem.NoAddressFromDhcp, state.AdapterName, LocalFix.RenewAddress);

        if (state.Gateway == null)
            return new LocalFinding(LocalProblem.NoGateway, state.AdapterName,
                state.IsDhcpEnabled ? LocalFix.RenewAddress : null);

        if (state.GatewayMACAddresses.Count > 1)
            return new LocalFinding(LocalProblem.GatewayConflict,
                $"{state.Gateway} ({string.Join(", ", state.GatewayMACAddresses)})", LocalFix.ClearArpCache);

        // Some gateways don't answer to pings, but always to ARP
        if (state.GatewayAnswers == 0 && state.GatewayMACAddresses.Count == 0 && !state.IsInternetReachable)
            return new LocalFinding(LocalProblem.GatewayNotReachable, state.Gateway, LocalFix.RestartAdapter);

        if (IsUnstable(state))
            return new LocalFinding(LocalProblem.UnstableConnection,
                $"{(state.GatewayPings - state.GatewayAnswers) * 100 / state.GatewayPings}%");

        if (!state.IsInternetChecked)
            return null;

        if (!state.IsInternetReachable)
            return new LocalFinding(LocalProblem.NoInternet, state.Gateway);

        return state.IsDnsWorking ? null : new LocalFinding(LocalProblem.DnsNotWorking, null, LocalFix.FlushDns);
    }

    /// <summary>
    ///     The gateway answers, but at least every fifth ping is lost.
    /// </summary>
    public static bool IsUnstable(LocalNetworkState state)
    {
        return state.GatewayAnswers > 0 && state.GatewayAnswers * 10 <= state.GatewayPings * 8;
    }

    /// <summary>
    ///     Devices of the inventory that were seen with the same IP address but different MAC addresses a short time ago.
    /// </summary>
    public static List<string> FindDeviceConflicts(IEnumerable<DeviceInfo> devices, DateTime now)
    {
        return
        [
            .. devices.Where(x => !string.IsNullOrEmpty(x.IPAddress) && !string.IsNullOrEmpty(x.MACAddress) &&
                                  x.LastSeen > now.AddHours(-1))
                .GroupBy(x => x.IPAddress)
                .Where(x => x.Select(y => y.MACAddress).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
                .Select(x => $"{x.Key} ({string.Join(", ", x.Select(y => y.DisplayName == y.IPAddress ? y.MACAddress : y.DisplayName))})")
        ];
    }

    public static async Task<LocalNetworkState> MeasureAsync(IReadOnlyList<string> deviceConflicts,
        CancellationToken cancellationToken, bool checkInternet = true)
    {
        var adapter = SelectAdapter(SystemNetworkInterface.GetAllNetworkInterfaces());

        if (adapter == null)
            return new LocalNetworkState { DeviceConflicts = deviceConflicts };

        var state = new LocalNetworkState
        {
            HasAdapter = true,
            AdapterName = adapter.Name,
            IsConnected = adapter.OperationalStatus == OperationalStatus.Up,
            IsInternetChecked = checkInternet,
            DeviceConflicts = deviceConflicts
        };

        if (!state.IsConnected)
            return state;

        var properties = adapter.GetIPProperties();
        var addresses = properties.UnicastAddresses
            .Where(x => x.Address.AddressFamily == AddressFamily.InterNetwork).ToList();
        var address = addresses.FirstOrDefault(x => !IsLinkLocal(x.Address)) ?? addresses.FirstOrDefault();
        var gateway = properties.GatewayAddresses.Select(x => x.Address).FirstOrDefault(IsUsableGateway);

        state = state with
        {
            IPAddress = address?.Address.ToString(),
            IsLinkLocal = address != null && IsLinkLocal(address.Address),
            IsDuplicate = addresses.Any(x =>
                x.DuplicateAddressDetectionState == DuplicateAddressDetectionState.Duplicate),
            IsDhcpEnabled = properties.GetIPv4Properties()?.IsDhcpEnabled == true,
            Gateway = gateway?.ToString()
        };

        var internet = checkInternet ? IsInternetReachableAsync(cancellationToken) : Task.FromResult(false);
        var dns = checkInternet ? IsDnsWorkingAsync(cancellationToken) : Task.FromResult(false);

        if (gateway != null)
        {
            var interfaceIndex = properties.GetIPv4Properties().Index;
            var macAddresses = Task.Run(() => Enumerable.Range(0, ArpRequests)
                .Select(_ => NeighborTable.ResolveEntry(gateway, interfaceIndex))
                .Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList(), cancellationToken);
            var answers = 0;

            for (var i = 0; i < Pings; i++)
                if (await PingAsync(gateway, cancellationToken))
                    answers++;
                // Pings are probably blocked or nobody is there: don't wait for all
                else if (i == 2 && answers == 0)
                    break;

            state = state with
            {
                GatewayPings = Pings,
                GatewayAnswers = answers,
                GatewayMACAddresses = await macAddresses
            };
        }

        return state with { IsInternetReachable = await internet, IsDnsWorking = await dns };
    }

    private static SystemNetworkInterface SelectAdapter(IEnumerable<SystemNetworkInterface> adapters)
    {
        return adapters
            .Where(x => x.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) &&
                        x.Supports(NetworkInterfaceComponent.IPv4))
            .OrderByDescending(x => x.OperationalStatus == OperationalStatus.Up)
            .ThenByDescending(x => x.GetIPProperties().GatewayAddresses.Any(y => IsUsableGateway(y.Address)))
            // Adapters of virtual machines and VPNs are never the cause
            .ThenBy(x => new[] { "Virtual", "VPN", "TAP-", "Bluetooth", "WireGuard" }.Any(y =>
                x.Description.Contains(y, StringComparison.OrdinalIgnoreCase)))
            .FirstOrDefault();
    }

    private static bool IsLinkLocal(IPAddress address)
    {
        var bytes = address.GetAddressBytes();

        return bytes[0] == 169 && bytes[1] == 254;
    }

    private static bool IsUsableGateway(IPAddress address)
    {
        return address.AddressFamily == AddressFamily.InterNetwork && !address.Equals(IPAddress.Any);
    }

    private static async Task<bool> PingAsync(IPAddress address, CancellationToken cancellationToken)
    {
        try
        {
            using var ping = new System.Net.NetworkInformation.Ping();

            return (await ping.SendPingAsync(address, TimeSpan.FromSeconds(1), new byte[32], null, cancellationToken))
                .Status == IPStatus.Success;
        }
        catch (PingException)
        {
            return false;
        }
    }

    private static async Task<bool> IsInternetReachableAsync(CancellationToken cancellationToken)
    {
        var results = await Task.WhenAll(InternetHosts.Select(async host =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);

            try
            {
                using var client = new TcpClient();
                await client.ConnectAsync(IPAddress.Parse(host), 443, timeout.Token);
                return true;
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return false;
            }
        }));

        return results.Contains(true);
    }

    private static async Task<bool> IsDnsWorkingAsync(CancellationToken cancellationToken)
    {
        try
        {
            return (await Dns.GetHostAddressesAsync(DnsTestHost, cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(6), cancellationToken)).Length > 0;
        }
        catch (Exception ex) when (ex is SocketException or TimeoutException)
        {
            return false;
        }
    }

    public static Task FixAsync(LocalFix fix, string adapterName)
    {
        return fix switch
        {
            LocalFix.RenewAddress => Network.NetworkInterface.ReleaseRenewAsync(IPConfigReleaseRenewMode.ReleaseRenew,
                adapterName),
            LocalFix.RestartAdapter => Network.NetworkInterface.RestartAdapterAsync(adapterName),
            LocalFix.FlushDns => Network.NetworkInterface.FlushDnsAsync(),
            LocalFix.ClearArpCache => NeighborTable.DeleteTableAsync(),
            _ => Network.NetworkInterface.ResetNetworkAsync()
        };
    }
}
