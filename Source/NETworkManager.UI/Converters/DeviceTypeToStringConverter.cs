using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization;
using NETworkManager.Models.Inventory;

namespace NETworkManager.Converters;

/// <summary>
///     Convert <see cref="DeviceType" /> to a translated <see cref="string" />.
/// </summary>
public sealed class DeviceTypeToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is DeviceType type ? ResourceTranslator.Translate(ResourceIdentifier.DeviceType, type) : "-/-";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
