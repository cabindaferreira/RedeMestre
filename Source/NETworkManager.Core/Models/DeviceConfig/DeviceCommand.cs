namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     A command sent to a device.
/// </summary>
/// <param name="Text">Command.</param>
public record DeviceCommand(string Text)
{
    /// <summary>
    ///     The command as shown to the user (without passwords).
    /// </summary>
    public string DisplayText { get; init; } = Text;

    /// <summary>
    ///     An error is ignored, e.g. because only some models know the command.
    /// </summary>
    public bool IsOptional { get; init; }

    /// <summary>
    ///     Answer to a question of the device (e.g. "Continue? [Y/N]").
    /// </summary>
    public string Answer { get; init; }

    /// <summary>
    ///     The device closes the connection (restart).
    /// </summary>
    public bool ClosesConnection { get; init; }

    public override string ToString()
    {
        return DisplayText;
    }
}
