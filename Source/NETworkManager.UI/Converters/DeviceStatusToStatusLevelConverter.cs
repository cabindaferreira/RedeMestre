using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Models.Inventory;
using NETworkManager.Utilities;

namespace NETworkManager.Converters;

/// <summary>
///     Convert <see cref="DeviceStatus" /> to a <see cref="StatusLevel" /> (color of the status dot).
/// </summary>
public sealed class DeviceStatusToStatusLevelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            DeviceStatus.Online => StatusLevel.Success,
            DeviceStatus.Offline => StatusLevel.Error,
            _ => StatusLevel.None
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
