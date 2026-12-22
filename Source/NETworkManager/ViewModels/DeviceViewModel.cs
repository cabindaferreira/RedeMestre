using System;
using System.Collections.Generic;
using System.Windows.Input;
using NETworkManager.Models.Inventory;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

/// <summary>
/// View model of the dialog to add or edit an entry (Device).
/// </summary>
public class DeviceViewModel : ViewModelBase
{
    public DeviceViewModel(Action<DeviceViewModel> saveCommand, Action<DeviceViewModel> cancelHandler, DeviceInfo info)
    {
        SaveCommand = new RelayCommand(_ => saveCommand(this));
        CancelCommand = new RelayCommand(_ => cancelHandler(this));

        Name = info.Name;
        IPAddress = info.IPAddress;
        MACAddress = info.MACAddress;
        Vendor = info.Vendor;
        Type = info.Type;
        Location = info.Location;
        Notes = info.Notes;
        IsAuthorized = info.IsAuthorized;
        AlertWhenOffline = info.AlertWhenOffline;
    }

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    public IEnumerable<DeviceType> Types { get; } = Enum.GetValues<DeviceType>();

    public string Name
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

    public string IPAddress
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

    public string MACAddress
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

    public string Vendor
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

    public DeviceType Type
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

    public string Location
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

    public bool IsAuthorized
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

    public bool AlertWhenOffline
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
    public void ApplyTo(DeviceInfo info)
    {
        info.Name = Name?.Trim();
        info.IPAddress = IPAddress?.Trim();
        info.MACAddress = MACAddress?.Trim();
        info.Vendor = Vendor?.Trim();
        info.Type = Type;
        info.Location = Location?.Trim();
        info.Notes = Notes?.Trim();
        info.IsAuthorized = IsAuthorized;
        info.AlertWhenOffline = AlertWhenOffline;
    }
}
