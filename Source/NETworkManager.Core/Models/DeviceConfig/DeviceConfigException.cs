using System;

namespace NETworkManager.Models.DeviceConfig;

public enum DeviceConfigError
{
    /// <summary>
    ///     Wrong username or password.
    /// </summary>
    LoginFailed,

    /// <summary>
    ///     Wrong password of the privileged mode (enable).
    /// </summary>
    EnableFailed,

    /// <summary>
    ///     The key of the device is not the known one.
    /// </summary>
    HostKeyChanged,

    /// <summary>
    ///     The operating system of the device is not supported.
    /// </summary>
    NotSupported,

    /// <summary>
    ///     The device doesn't answer (anymore).
    /// </summary>
    NoAnswer,

    /// <summary>
    ///     The device rejected a command.
    /// </summary>
    CommandRejected
}

/// <summary>
///     Error while a device is configured. The text for the user is created in the view model.
/// </summary>
public class DeviceConfigException(DeviceConfigError error, string details = null, Exception innerException = null)
    : Exception($"{error}: {details}", innerException)
{
    public DeviceConfigError Error { get; } = error;

    /// <summary>
    ///     E.g. the command and the answer of the device.
    /// </summary>
    public string Details { get; } = details;
}
