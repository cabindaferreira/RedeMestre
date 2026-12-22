using System;
using System.Collections.Generic;
using System.Linq;

namespace NETworkManager.Models.Inventory;

/// <summary>
///     Place of a patch panel, <see cref="Info" /> is <see langword="null" /> if the port is not documented (free).
/// </summary>
public record PatchPanelSlot(string Port, PatchPortInfo Info);

/// <summary>
///     Front of a patch panel with all its places, also the free ones.
/// </summary>
public record PatchPanelLayout(string Name, IReadOnlyList<PatchPanelSlot> Slots)
{
    /// <summary>
    ///     Patch panels are built with a multiple of 24 ports.
    /// </summary>
    private const int PortsPerUnit = 24;

    // A higher number is a name (e.g. the number of the outlet), not the place in the panel
    private const int MaxPorts = 96;

    /// <summary>
    ///     Creates the fronts of all panels from the documented ports.
    /// </summary>
    public static List<PatchPanelLayout> Create(IEnumerable<PatchPortInfo> ports)
    {
        return
        [
            .. ports.GroupBy(x => x.Panel?.Trim() ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(x => x.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new PatchPanelLayout(x.Key, CreateSlots([.. x])))
        ];
    }

    private static List<PatchPanelSlot> CreateSlots(List<PatchPortInfo> ports)
    {
        var places = new SortedDictionary<int, PatchPortInfo>();
        var others = new List<PatchPortInfo>();

        foreach (var port in ports)
            if (!int.TryParse(port.Port, out var number) || number is < 1 or > MaxPorts || !places.TryAdd(number, port))
                others.Add(port);

        var count = places.Count == 0 ? 0 : (places.Keys.Last() + PortsPerUnit - 1) / PortsPerUnit * PortsPerUnit;

        return
        [
            .. Enumerable.Range(1, count).Select(x => new PatchPanelSlot(x.ToString(), places.GetValueOrDefault(x))),
            .. others.OrderBy(x => x.Port, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new PatchPanelSlot(x.Port, x))
        ];
    }
}
