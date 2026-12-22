using System;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Inventory;

/// <summary>
///     Port of a patch panel: where it goes (wall outlet) and the switch port it is patched to. A patch panel is
///     passive, this is documentation only.
/// </summary>
public class PatchPortInfo : PropertyChangedBase
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Panel
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Port
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Outlet
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Switch
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string SwitchPort
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string VLAN
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Notes
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }
}
