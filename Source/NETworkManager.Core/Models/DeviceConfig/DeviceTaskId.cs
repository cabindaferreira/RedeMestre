namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Tasks that can be done on a device without knowing its commands.
/// </summary>
public enum DeviceTaskId
{
    // Set up
    SetHostname,
    SecureAccess,
    SetInterfaceAddress,
    DefaultGateway,
    StaticRoute,
    DhcpServer,
    DnsServers,
    TimeServer,
    Wifi,

    // Switch ports
    CreateVlan,
    AccessPort,
    TrunkPort,
    EnablePort,
    DisablePort,

    // Repair
    RestartPort,
    ClearArpCache,
    ClearMacTable,
    ClearDnsCache,
    ClearDhcpConflicts,
    FreeDiskSpace,
    RestartFailedServices,
    RestartDevice
}
