namespace NETworkManager.Models;

/// <summary>
///     Groups of the tools on the tools page: what the user wants to do.
/// </summary>
public enum ApplicationGroup
{
    /// <summary>
    ///     Not on the tools page: it has its own page (home, devices).
    /// </summary>
    None,

    /// <summary>
    ///     Find and test devices and services in the network.
    /// </summary>
    FindAndTest,

    /// <summary>
    ///     State and settings of this computer.
    /// </summary>
    ThisComputer,

    /// <summary>
    ///     Open or start another device.
    /// </summary>
    RemoteAccess,

    /// <summary>
    ///     Look up public information and calculate.
    /// </summary>
    LookUpAndCalculate
}
