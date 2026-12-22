using System;
using System.Text.Json.Serialization;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Inventory;

/// <summary>
///     Device of the inventory (found by a scan or added by the user).
/// </summary>
public class DeviceInfo : PropertyChangedBase
{
    public Guid Id { get; set; } = Guid.NewGuid();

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

    public string Hostname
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
            OnPropertyChanged(nameof(OpenInTarget));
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

    /// <summary>
    ///     The user knows the device. A device found by a later scan is new until it is authorized.
    /// </summary>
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

    /// <summary>
    ///     Show a notification when the device goes offline or is back online while the network is monitored.
    /// </summary>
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

    public DeviceStatus Status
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
    ///     Number of scans in a row the device did not answer.
    /// </summary>
    public int MissedScans { get; set; }

    public DateTime FirstSeen { get; set; }

    public DateTime? LastSeen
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

    [JsonIgnore]
    public OpenInTarget OpenInTarget => OpenInTarget.FromHost(IPAddress);

    /// <summary>
    ///     Name shown to the user: the name, otherwise the hostname, otherwise the IP address.
    /// </summary>
    [JsonIgnore]
    public string DisplayName => !string.IsNullOrWhiteSpace(Name) ? Name :
        !string.IsNullOrWhiteSpace(Hostname) ? Hostname : IPAddress;
}
