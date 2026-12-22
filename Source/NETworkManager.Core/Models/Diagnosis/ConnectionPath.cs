using System.Collections.Generic;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Diagnosis;

/// <summary>
///     Steps of the connection of this computer to the internet, in the order of the way.
/// </summary>
public enum ConnectionStep
{
    Cable,
    IPAddress,
    Gateway,
    Internet,
    Dns
}

/// <summary>
///     State of a step of the connection, <see cref="StatusLevel.None" /> if it wasn't checked.
/// </summary>
public record ConnectionStepState(ConnectionStep Step, StatusLevel Level, string Value = null);

/// <summary>
///     Shows where the connection of this computer to the internet is interrupted.
/// </summary>
public static class ConnectionPath
{
    /// <summary>
    ///     State of all steps. The steps behind an interruption are not checked: they can't work.
    /// </summary>
    public static List<ConnectionStepState> Create(LocalNetworkState state)
    {
        var steps = new List<ConnectionStepState>();
        var isInterrupted = state == null;

        Add(ConnectionStep.Cable, state is { HasAdapter: true, IsConnected: true } ? StatusLevel.Success : StatusLevel.Error,
            state?.AdapterName);
        Add(ConnectionStep.IPAddress,
            state?.IPAddress == null || state.IsLinkLocal || state.IsDuplicate ? StatusLevel.Error : StatusLevel.Success,
            state?.IPAddress);
        Add(ConnectionStep.Gateway, GetGatewayLevel(state), state?.Gateway);

        var isGatewayInterrupted = isInterrupted;

        AddInternet(ConnectionStep.Internet, state?.IsInternetReachable == true);

        // The DNS server can be in the local network
        isInterrupted = isGatewayInterrupted;

        AddInternet(ConnectionStep.Dns, state?.IsDnsWorking == true);

        return steps;

        void Add(ConnectionStep step, StatusLevel level, string value = null)
        {
            steps.Add(isInterrupted
                ? new ConnectionStepState(step, StatusLevel.None)
                : new ConnectionStepState(step, level, value));

            isInterrupted |= level == StatusLevel.Error;
        }

        void AddInternet(ConnectionStep step, bool isWorking)
        {
            Add(step, state?.IsInternetChecked != true ? StatusLevel.None :
                isWorking ? StatusLevel.Success : StatusLevel.Error);
        }
    }

    private static StatusLevel GetGatewayLevel(LocalNetworkState state)
    {
        if (state?.Gateway == null || state.GatewayMACAddresses.Count > 1 ||
            (state.GatewayAnswers == 0 && state.GatewayMACAddresses.Count == 0 && !state.IsInternetReachable))
            return StatusLevel.Error;

        return LocalDiagnosis.IsUnstable(state) ? StatusLevel.Warning : StatusLevel.Success;
    }
}
