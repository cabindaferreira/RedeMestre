namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Problem found on a device. Explanation and solution are texts of the resources.
/// </summary>
public enum DeviceProblem
{
    PortErrorDisabled,
    PortErrors,
    HalfDuplex,
    DuplexMismatch,
    NativeVlanMismatch,
    DuplicateIPAddress,
    NetworkLoop,
    DhcpConflicts,
    NoDefaultGateway,
    HighCpu,
    LowMemory,
    DiskFull,
    ServiceFailed,
    LoginAttempts
}

/// <summary>
///     Result of the diagnosis.
/// </summary>
/// <param name="Problem">Problem.</param>
/// <param name="Subject">What is affected, e.g. the port or IP address (can be null).</param>
/// <param name="Fix">Task that solves the problem, null if somebody has to do something (e.g. replace a cable).</param>
public record DeviceFinding(DeviceProblem Problem, string Subject = null, DeviceTaskId? Fix = null);
