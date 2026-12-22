using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization;
using NETworkManager.Models.Inventory;

namespace NETworkManager.Converters;

/// <summary>
///     Convert <see cref="DeviceStatus" /> to a translated <see cref="string" />.
/// </summary>
public sealed class DeviceStatusToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is DeviceStatus status ? ResourceTranslator.Translate(ResourceIdentifier.DeviceStatus, status) : "-/-";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
