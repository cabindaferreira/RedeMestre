using NETworkManager.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Diagnosis;
using NETworkManager.Utilities;

namespace NETworkManager.ViewModels;

/// <summary>
/// Step of the connection to the internet (cable, IP address, ...) with its state.
/// </summary>
public class ConnectionStepViewModel(ConnectionStepState state)
{
    public StatusLevel Level { get; } = state.Level;

    public bool IsFirst { get; } = state.Step == ConnectionStep.Cable;

    public bool IsLast { get; } = state.Step == ConnectionStep.Dns;

    public string Name { get; } = state.Step switch
    {
        ConnectionStep.Cable => Strings.Cable,
        ConnectionStep.IPAddress => Strings.IPAddress,
        ConnectionStep.Gateway => Strings.DeviceType_Router,
        ConnectionStep.Internet => Strings.Internet,
        _ => Strings.DNS
    };

    public LucideIconKind Icon { get; } = state.Step switch
    {
        ConnectionStep.Cable => LucideIconKind.EthernetPort,
        ConnectionStep.IPAddress => LucideIconKind.Monitor,
        ConnectionStep.Gateway => LucideIconKind.Router,
        ConnectionStep.Internet => LucideIconKind.Globe,
        _ => LucideIconKind.DatabaseSearch
    };

    public string Detail { get; } = GetDetail(state);

    private static string GetDetail(ConnectionStepState state)
    {
        if (state.Level == StatusLevel.None)
            return Strings.NotChecked;

        return state.Step switch
        {
            ConnectionStep.Cable => state.Level == StatusLevel.Success ? Strings.Connected : Strings.Disconnected,
            ConnectionStep.IPAddress or ConnectionStep.Gateway => state.Value ?? "-/-",
            _ => state.Level == StatusLevel.Success ? Strings.Responds : Strings.NoAnswer
        };
    }
}
