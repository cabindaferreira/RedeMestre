using System.Collections.Generic;

namespace NETworkManager.Models.Inventory;

/// <summary>
///     Changes of the inventory after a scan.
/// </summary>
public sealed class InventoryChanges
{
    /// <summary>
    ///     Devices added by the scan.
    /// </summary>
    public List<DeviceInfo> Added { get; } = [];

    /// <summary>
    ///     Devices that were offline and answered again.
    /// </summary>
    public List<DeviceInfo> BackOnline { get; } = [];

    /// <summary>
    ///     Devices that were online and are now considered offline.
    /// </summary>
    public List<DeviceInfo> WentOffline { get; } = [];
}
