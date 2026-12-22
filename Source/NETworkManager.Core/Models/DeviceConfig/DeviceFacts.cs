namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     What is known about a connected device.
/// </summary>
/// <param name="Platform">Operating system.</param>
/// <param name="Version">First line of the version, only for display.</param>
/// <param name="WirelessMenu">MikroTik: menu of the installed wireless package ("wifi" or "wireless"), otherwise null.</param>
/// <param name="IsRoot">Linux: the user is root (otherwise sudo is used).</param>
public record DeviceFacts(DevicePlatform Platform, string Version = null, string WirelessMenu = null, bool IsRoot = true);

/// <summary>
///     Port / interface of a device.
/// </summary>
public record DeviceInterface(string Name, bool IsUp);
