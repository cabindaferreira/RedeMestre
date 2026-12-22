using System.Collections.Generic;

namespace NETworkManager.Models.Inventory;

/// <summary>
///     Host that answered a scan.
/// </summary>
public sealed record DiscoveredDevice(string IPAddress)
{
    public string MACAddress { get; init; }
    public string Hostname { get; init; }
    public string Vendor { get; init; }
    public string Description { get; init; }
    public string Location { get; init; }
    public bool IsGateway { get; init; }
    public IReadOnlyCollection<int> OpenPorts { get; init; } = [];
}
