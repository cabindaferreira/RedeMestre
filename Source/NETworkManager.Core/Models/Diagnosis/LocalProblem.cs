namespace NETworkManager.Models.Diagnosis;

/// <summary>
///     Problem of the network connection of this computer. Explanation and solution are texts of the resources.
/// </summary>
public enum LocalProblem
{
    NoAdapter,
    CableDisconnected,
    DuplicateIPAddress,
    NoAddressFromDhcp,
    NoGateway,
    GatewayConflict,
    GatewayNotReachable,
    UnstableConnection,
    NoInternet,
    DnsNotWorking,
    DeviceIPAddressConflict
}

/// <summary>
///     Repair of the network connection of this computer.
/// </summary>
public enum LocalFix
{
    RenewAddress,
    RestartAdapter,
    FlushDns,
    ClearArpCache,
    ResetNetwork
}

/// <param name="Problem">Problem.</param>
/// <param name="Subject">What is affected, e.g. the IP address (can be null).</param>
/// <param name="Fix">Repair, null if somebody has to do something (e.g. plug in a cable).</param>
public record LocalFinding(LocalProblem Problem, string Subject = null, LocalFix? Fix = null);
