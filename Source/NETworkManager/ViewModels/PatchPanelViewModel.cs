using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Media;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Inventory;
using NETworkManager.Utilities;

namespace NETworkManager.ViewModels;

/// <summary>
/// Front of a patch panel.
/// </summary>
public record PatchPanelViewModel(string Name, IReadOnlyList<PatchSlotViewModel> Slots);

/// <summary>
/// Color of a VLAN on the patch panels.
/// </summary>
public record VlanLegend(string Name, Brush Brush);

/// <summary>
/// Place of a patch panel, a click selects the port or documents a free one.
/// </summary>
public class PatchSlotViewModel(string panel, PatchPanelSlot slot, Brush brush, ICommand command) : PropertyChangedBase
{
    public string Panel { get; } = panel;

    public string Port { get; } = slot.Port;

    public PatchPortInfo Info { get; } = slot.Info;

    public bool IsFree { get; } = slot.Info == null;

    public Brush Brush { get; } = brush;

    public ICommand Command { get; } = command;

    public string Description { get; } = slot.Info == null
        ? $"{slot.Port}: {Strings.FreePort}"
        : $"{slot.Port}: {slot.Info.Outlet}";

    public bool IsSelected
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }
}
