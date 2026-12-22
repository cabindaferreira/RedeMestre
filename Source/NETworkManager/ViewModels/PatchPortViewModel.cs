using System;
using System.Windows.Input;
using NETworkManager.Models.Inventory;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

/// <summary>
/// View model of the dialog to add or edit an entry (PatchPort).
/// </summary>
public class PatchPortViewModel : ViewModelBase
{
    public PatchPortViewModel(Action<PatchPortViewModel> saveCommand, Action<PatchPortViewModel> cancelHandler, PatchPortInfo info)
    {
        SaveCommand = new RelayCommand(_ => saveCommand(this));
        CancelCommand = new RelayCommand(_ => cancelHandler(this));

        Panel = info.Panel;
        Port = info.Port;
        Outlet = info.Outlet;
        Switch = info.Switch;
        SwitchPort = info.SwitchPort;
        VLAN = info.VLAN;
        Notes = info.Notes;
    }

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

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

    /// <summary>
    /// Writes the values of the dialog to the entry.
    /// </summary>
    public void ApplyTo(PatchPortInfo info)
    {
        info.Panel = Panel?.Trim();
        info.Port = Port?.Trim();
        info.Outlet = Outlet?.Trim();
        info.Switch = Switch?.Trim();
        info.SwitchPort = SwitchPort?.Trim();
        info.VLAN = VLAN?.Trim();
        info.Notes = Notes?.Trim();
    }
}
