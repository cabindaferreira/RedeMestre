using System;
using System.Collections.Generic;
using System.Linq;

namespace NETworkManager.Models.Inventory;

/// <summary>
///     Merges the result of a scan into the inventory.
/// </summary>
public static class InventoryMerger
{
    /// <summary>
    ///     Merges the hosts that answered a scan into the devices. A device is recognized by its MAC address, or by its
    ///     IP address if one of the two has no MAC address (e.g. hosts behind a router). What the user entered is never
    ///     replaced. Devices outside of the scanned addresses are not touched.
    /// </summary>
    /// <param name="devices">Devices of the inventory, new devices are added.</param>
    /// <param name="found">Hosts that answered.</param>
    /// <param name="scannedAddresses">All scanned IP addresses.</param>
    /// <param name="now">Time of the scan.</param>
    /// <param name="missedScansUntilOffline">Scans in a row without an answer until a device is offline.</param>
    /// <returns>Changes of the inventory.</returns>
    public static InventoryChanges Merge(ICollection<DeviceInfo> devices, IEnumerable<DiscoveredDevice> found,
        IReadOnlySet<string> scannedAddresses, DateTime now, int missedScansUntilOffline = 1)
    {
        var changes = new InventoryChanges();
        var seen = new HashSet<Guid>();

        // The devices of the first scan are the known state of the network, only later ones are reported as new
        var isFirstScan = devices.Count == 0;

        // Hosts with a MAC address first: a device that moved to another IP address is not taken by a host without one
        foreach (var host in found.OrderBy(x => string.IsNullOrEmpty(NormalizeMAC(x.MACAddress))))
        {
            var device = Find(devices, host, seen);

            if (device == null)
            {
                device = new DeviceInfo { FirstSeen = now, IsAuthorized = isFirstScan };

                Update(device, host);

                device.AlertWhenOffline = IsAlertedByDefault(device.Type);

                devices.Add(device);
                changes.Added.Add(device);
            }
            else
            {
                if (device.Status == DeviceStatus.Offline)
                    changes.BackOnline.Add(device);

                Update(device, host);
            }

            seen.Add(device.Id);

            device.Status = DeviceStatus.Online;
            device.MissedScans = 0;
            device.LastSeen = now;
        }

        foreach (var device in devices)
        {
            if (seen.Contains(device.Id) || string.IsNullOrEmpty(device.IPAddress) ||
                !scannedAddresses.Contains(device.IPAddress))
                continue;

            device.MissedScans++;

            if (device.Status == DeviceStatus.Offline || device.MissedScans < missedScansUntilOffline)
                continue;

            if (device.Status == DeviceStatus.Online)
                changes.WentOffline.Add(device);

            device.Status = DeviceStatus.Offline;
        }

        return changes;
    }

    private static DeviceInfo Find(ICollection<DeviceInfo> devices, DiscoveredDevice host, HashSet<Guid> seen)
    {
        var mac = NormalizeMAC(host.MACAddress);

        if (mac.Length > 0)
        {
            var byMAC = devices.FirstOrDefault(x => !seen.Contains(x.Id) && NormalizeMAC(x.MACAddress) == mac);

            if (byMAC != null)
                return byMAC;
        }

        // The same IP address with another MAC address is another device
        return devices.FirstOrDefault(x => !seen.Contains(x.Id) && x.IPAddress == host.IPAddress &&
                                           (mac.Length == 0 || NormalizeMAC(x.MACAddress).Length == 0));
    }

    private static void Update(DeviceInfo device, DiscoveredDevice host)
    {
        device.IPAddress = host.IPAddress;

        if (!string.IsNullOrEmpty(host.MACAddress))
            device.MACAddress = host.MACAddress;

        if (!string.IsNullOrEmpty(host.Hostname))
            device.Hostname = host.Hostname;

        if (string.IsNullOrEmpty(device.Vendor))
            device.Vendor = host.Vendor;

        if (string.IsNullOrEmpty(device.Location))
            device.Location = host.Location;

        if (device.Type == DeviceType.Unknown)
            device.Type = GuessType(host);
    }

    /// <summary>
    ///     Guesses the type of a device from what it answered. Unknown if there is no clear sign.
    /// </summary>
    public static DeviceType GuessType(DiscoveredDevice host)
    {
        var description = host.Description ?? string.Empty;
        var vendor = host.Vendor ?? string.Empty;
        var ports = host.OpenPorts ?? [];

        if (host.IsGateway)
            return DeviceType.Router;

        if (ContainsAny(description, "firewall", "fortigate", "pfsense", "opnsense", "sophos"))
            return DeviceType.Firewall;

        if (ContainsAny(description, "access point", "unifi ap", "wireless ap"))
            return DeviceType.AccessPoint;

        if (ContainsAny(description, "switch", "catalyst", "procurve"))
            return DeviceType.Switch;

        if (ContainsAny(description, "routeros", "router"))
            return DeviceType.Router;

        if (ports.Contains(9100) || ports.Contains(515) || ContainsAny(description, "printer", "jetdirect", "laserjet"))
            return DeviceType.Printer;

        if (ContainsAny(vendor, "hikvision", "dahua", "axis communications") || ports.Contains(554))
            return DeviceType.Camera;

        // MikroTik management
        if (ports.Contains(8291))
            return DeviceType.Router;

        if (ContainsAny(description, "windows server"))
            return DeviceType.Server;

        return ports.Contains(3389) || ports.Contains(445) ? DeviceType.Computer : DeviceType.Unknown;
    }

    /// <summary>
    ///     Devices that are expected to be always on are alerted by default, computers and phones are not.
    /// </summary>
    public static bool IsAlertedByDefault(DeviceType type)
    {
        return type is DeviceType.Router or DeviceType.Switch or DeviceType.AccessPoint or DeviceType.Firewall
            or DeviceType.Server or DeviceType.Camera;
    }

    private static string NormalizeMAC(string macAddress)
    {
        return string.IsNullOrEmpty(macAddress)
            ? string.Empty
            : new string([.. macAddress.Where(char.IsAsciiHexDigit)]).ToUpperInvariant();
    }

    private static bool ContainsAny(string text, params string[] values)
    {
        return values.Any(x => text.Contains(x, StringComparison.OrdinalIgnoreCase));
    }
}
