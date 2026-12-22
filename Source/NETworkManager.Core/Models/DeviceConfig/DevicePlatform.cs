namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Operating system of a device that can be configured.
/// </summary>
public enum DevicePlatform
{
    Unknown,

    /// <summary>
    ///     Cisco IOS / IOS XE.
    /// </summary>
    CiscoIOS,

    /// <summary>
    ///     MikroTik RouterOS.
    /// </summary>
    MikroTik,

    /// <summary>
    ///     Huawei VRP.
    /// </summary>
    Huawei,

    /// <summary>
    ///     HPE / Aruba ArubaOS-Switch (ProCurve).
    /// </summary>
    Aruba,

    /// <summary>
    ///     Linux server (systemd).
    /// </summary>
    Linux
}
