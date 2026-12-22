using System.Collections.Generic;

namespace NETworkManager.Models.Diagnosis;

/// <summary>
///     Measured state of the network connection of this computer.
/// </summary>
public record LocalNetworkState
{
    public bool HasAdapter { get; init; }

    public bool IsConnected { get; init; }

    public string AdapterName { get; init; }

    public string IPAddress { get; init; }

    /// <summary>
    ///     169.254.x.x: no DHCP server has answered.
    /// </summary>
    public bool IsLinkLocal { get; init; }

    /// <summary>
    ///     Windows found another device with the same IP address.
    /// </summary>
    public bool IsDuplicate { get; init; }

    public bool IsDhcpEnabled { get; init; }

    public string Gateway { get; init; }

    /// <summary>
    ///     MAC addresses that answered for the IP address of the gateway, more than one is a conflict.
    /// </summary>
    public IReadOnlyList<string> GatewayMACAddresses { get; init; } = [];

    /// <summary>
    ///     Answered pings to the gateway of <see cref="GatewayPings" />.
    /// </summary>
    public int GatewayAnswers { get; init; }

    public int GatewayPings { get; init; }

    /// <summary>
    ///     The internet and DNS were checked (the automatic check at the start can be disabled).
    /// </summary>
    public bool IsInternetChecked { get; init; } = true;

    public bool IsInternetReachable { get; init; }

    public bool IsDnsWorking { get; init; }

    /// <summary>
    ///     Devices of the inventory that share an IP address, e.g. "192.168.1.20 (Printer, Camera)".
    /// </summary>
    public IReadOnlyList<string> DeviceConflicts { get; init; } = [];
}
