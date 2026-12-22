using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Security;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.DeviceConfig;
using NETworkManager.Utilities;

namespace NETworkManager.ViewModels;

/// <summary>
/// Input of a task on a device.
/// </summary>
public class DeviceTaskParameterViewModel(DeviceTaskParameter parameter, IReadOnlyList<string> interfaces,
    Action valueChanged) : ViewModelBase, IDataErrorInfo
{
    public DeviceTaskParameter Parameter { get; } = parameter;

    public string Name { get; } = ResourceTranslator.Translate(ResourceIdentifier.DeviceTaskParameter, parameter);

    public bool IsSecret { get; } = DeviceTaskParameters.IsSecret(parameter);

    public bool IsInterface { get; } = parameter == DeviceTaskParameter.Interface;

    public IReadOnlyList<string> Interfaces { get; } = interfaces;

    public string Value
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
            valueChanged();
        }
    }

    public SecureString SecureValue
    {
        get;
        set
        {
            field = value;
            Value = SecureStringHelper.ConvertToString(value);
        }
    }

    public string Error => null;

    // An empty input is not marked, but the task can't be applied
    public string this[string columnName] =>
        columnName != nameof(Value) || string.IsNullOrEmpty(Value) || DeviceTaskParameters.IsValid(Parameter, Value.Trim())
            ? string.Empty
            : Strings.InvalidValue;
}
