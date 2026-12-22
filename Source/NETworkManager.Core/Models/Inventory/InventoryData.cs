using System.Collections.Generic;

namespace NETworkManager.Models.Inventory;

/// <summary>
///     Content of the inventory file.
/// </summary>
public class InventoryData
{
    public int FormatVersion { get; set; } = 1;

    public List<DeviceInfo> Devices { get; set; } = [];

    public List<PatchPortInfo> PatchPorts { get; set; } = [];

    /// <summary>
    ///     SSH keys (SHA-256 fingerprints) of the configured devices by "host:port".
    /// </summary>
    public Dictionary<string, string> DeviceKeys { get; set; } = [];
}
