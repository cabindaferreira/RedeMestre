using System;
using System.Threading;

namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Text connection to the command line of a device (SSH or console cable).
/// </summary>
public interface IDeviceChannel : IDisposable
{
    void Write(string text);

    /// <summary>
    ///     Text received since the last call, empty if there is none. Throws if the connection was closed.
    /// </summary>
    string Read();
}

/// <summary>
///     Runs commands on a device and returns the output.
/// </summary>
public interface IDeviceExecutor : IDisposable
{
    string Execute(DeviceCommand command, CancellationToken cancellationToken);
}
