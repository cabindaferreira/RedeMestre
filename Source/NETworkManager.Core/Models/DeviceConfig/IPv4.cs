using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Numerics;

namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Calculations with IPv4 addresses.
/// </summary>
public static class IPv4
{
    public static bool TryParse(string value, out uint address)
    {
        address = 0;

        // IPAddress.TryParse also accepts "10.1" or "010.0.0.1"
        if (!IPAddress.TryParse(value, out var ipAddress) || ipAddress.AddressFamily != AddressFamily.InterNetwork ||
            ipAddress.ToString() != value)
            return false;

        address = BinaryPrimitives.ReadUInt32BigEndian(ipAddress.GetAddressBytes());
        return true;
    }

    public static uint Parse(string value)
    {
        return TryParse(value, out var address) ? address : throw new FormatException(value);
    }

    public static string ToString(uint address)
    {
        return $"{address >> 24}.{(address >> 16) & 255}.{(address >> 8) & 255}.{address & 255}";
    }

    public static bool IsSubnetMask(uint mask)
    {
        return mask != 0 && (~mask & (~mask + 1)) == 0;
    }

    public static int PrefixLength(uint mask)
    {
        return BitOperations.PopCount(mask);
    }

    /// <summary>
    ///     Usable addresses of the network that are not part of the range, without the gateway.
    /// </summary>
    public static List<(uint First, uint Last)> GetExcluded(uint gateway, uint mask, uint start, uint end)
    {
        var first = (gateway & mask) + 1;
        var last = (gateway | ~mask) - 1;
        var result = new List<(uint, uint)>();

        Add(first, start - 1);
        Add(end + 1, last);

        return result;

        void Add(uint from, uint to)
        {
            if (gateway >= from && gateway <= to)
            {
                Add(from, gateway - 1);
                Add(gateway + 1, to);
            }
            else if (from <= to)
            {
                result.Add((from, to));
            }
        }
    }
}
