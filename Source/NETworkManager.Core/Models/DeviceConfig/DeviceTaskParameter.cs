using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Input of a task. The value is checked before it becomes part of a command.
/// </summary>
public enum DeviceTaskParameter
{
    Hostname,
    Interface,
    VlanId,
    VlanName,
    VlanList,
    IPAddress,
    SubnetMask,
    Network,
    Gateway,
    RangeStart,
    RangeEnd,
    DnsServer,
    SecondDnsServer,
    TimeServer,
    Ssid,
    WifiPassword,
    Username,
    Password
}

public static partial class DeviceTaskParameters
{
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9-]{0,62}$")]
    private static partial Regex HostnameRegex();

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9 /.:_-]{0,60}$")]
    private static partial Regex InterfaceRegex();

    [GeneratedRegex("^[A-Za-z0-9_-]{1,32}$")]
    private static partial Regex NameRegex();

    [GeneratedRegex("^[A-Za-z0-9]([A-Za-z0-9.:-]{0,250}[A-Za-z0-9])?$")]
    private static partial Regex ServerRegex();

    [GeneratedRegex("^[A-Za-z0-9]([A-Za-z0-9 ._-]{0,30}[A-Za-z0-9])?$")]
    private static partial Regex SsidRegex();

    // Without characters that have a special meaning in one of the command lines (space, quotes, \, ?, $, ;, ...)
    [GeneratedRegex("^[A-Za-z0-9!@#%*+=:.,_-]{8,63}$")]
    private static partial Regex PasswordRegex();

    public static bool IsOptional(DeviceTaskParameter parameter)
    {
        return parameter == DeviceTaskParameter.SecondDnsServer;
    }

    public static bool IsSecret(DeviceTaskParameter parameter)
    {
        return parameter is DeviceTaskParameter.Password or DeviceTaskParameter.WifiPassword;
    }

    public static bool IsValid(DeviceTaskParameter parameter, string value)
    {
        if (string.IsNullOrEmpty(value))
            return IsOptional(parameter);

        return parameter switch
        {
            DeviceTaskParameter.Hostname => HostnameRegex().IsMatch(value) && !value.EndsWith('-'),
            DeviceTaskParameter.Interface => InterfaceRegex().IsMatch(value),
            DeviceTaskParameter.VlanId => IsVlanId(value),
            DeviceTaskParameter.VlanName or DeviceTaskParameter.Username => NameRegex().IsMatch(value),
            DeviceTaskParameter.VlanList => ParseVlanList(value) != null,
            DeviceTaskParameter.SubnetMask => IPv4.TryParse(value, out var mask) && IPv4.IsSubnetMask(mask),
            DeviceTaskParameter.TimeServer => ServerRegex().IsMatch(value),
            DeviceTaskParameter.Ssid => SsidRegex().IsMatch(value),
            DeviceTaskParameter.Password or DeviceTaskParameter.WifiPassword => PasswordRegex().IsMatch(value),
            _ => IPv4.TryParse(value, out _)
        };
    }

    private static bool IsVlanId(string value)
    {
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id is >= 1 and <= 4094;
    }

    /// <summary>
    ///     Parses "10,20,30-35" to ranges, null if it isn't valid.
    /// </summary>
    public static List<(int First, int Last)> ParseVlanList(string value)
    {
        var result = new List<(int, int)>();

        foreach (var part in value.Split(','))
        {
            var ids = part.Trim().Split('-');

            if (ids.Length > 2 || !ids.All(IsVlanId))
                return null;

            var first = int.Parse(ids[0], CultureInfo.InvariantCulture);
            var last = int.Parse(ids[^1], CultureInfo.InvariantCulture);

            if (last < first)
                return null;

            result.Add((first, last));
        }

        return result;
    }
}
