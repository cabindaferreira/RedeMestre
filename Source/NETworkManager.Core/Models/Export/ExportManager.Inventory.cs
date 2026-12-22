using System.Collections.Generic;
using NETworkManager.Models.Inventory;

namespace NETworkManager.Models.Export;

public static partial class ExportManager
{
    private static readonly ExportField<DeviceInfo>[] DeviceInfoExportFields =
    [
        new(nameof(DeviceInfo.Name), x => x.Name, true),
        new(nameof(DeviceInfo.Hostname), x => x.Hostname, true),
        new(nameof(DeviceInfo.IPAddress), x => x.IPAddress),
        new(nameof(DeviceInfo.MACAddress), x => x.MACAddress),
        new(nameof(DeviceInfo.Vendor), x => x.Vendor, true),
        new(nameof(DeviceInfo.Type), x => x.Type),
        new(nameof(DeviceInfo.Location), x => x.Location, true),
        new(nameof(DeviceInfo.Status), x => x.Status),
        new(nameof(DeviceInfo.IsAuthorized), x => x.IsAuthorized),
        new(nameof(DeviceInfo.AlertWhenOffline), x => x.AlertWhenOffline),
        new(nameof(DeviceInfo.FirstSeen), x => x.FirstSeen),
        new(nameof(DeviceInfo.LastSeen), x => x.LastSeen),
        new(nameof(DeviceInfo.Notes), x => x.Notes, true)
    ];

    /// <summary>
    ///     Method to export objects from type <see cref="DeviceInfo" /> to a file (CSV, XML or JSON).
    /// </summary>
    public static void Export(string filePath, ExportFileType fileType, IReadOnlyList<DeviceInfo> collection)
    {
        Export(filePath, fileType, collection, DeviceInfoExportFields, ApplicationName.Inventory);
    }

    private static readonly ExportField<PatchPortInfo>[] PatchPortInfoExportFields =
    [
        new(nameof(PatchPortInfo.Panel), x => x.Panel, true),
        new(nameof(PatchPortInfo.Port), x => x.Port, true),
        new(nameof(PatchPortInfo.Outlet), x => x.Outlet, true),
        new(nameof(PatchPortInfo.Switch), x => x.Switch, true),
        new(nameof(PatchPortInfo.SwitchPort), x => x.SwitchPort, true),
        new(nameof(PatchPortInfo.VLAN), x => x.VLAN, true),
        new(nameof(PatchPortInfo.Notes), x => x.Notes, true)
    ];

    /// <summary>
    ///     Method to export objects from type <see cref="PatchPortInfo" /> to a file (CSV, XML or JSON).
    /// </summary>
    public static void Export(string filePath, ExportFileType fileType, IReadOnlyList<PatchPortInfo> collection)
    {
        Export(filePath, fileType, collection, PatchPortInfoExportFields, ApplicationName.Inventory);
    }
}
