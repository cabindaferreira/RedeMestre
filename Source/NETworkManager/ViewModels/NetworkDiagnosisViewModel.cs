using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using log4net;
using NETworkManager.Dialogs;
using NETworkManager.Inventory;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Diagnosis;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

/// <summary>
/// View model of the diagnosis and repair of the network connection of this computer.
/// </summary>
public class NetworkDiagnosisViewModel : ViewModelBase
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(NetworkDiagnosisViewModel));

    private LocalNetworkState _state;

    /// <summary>
    /// Shared by the home page and the page of the diagnosis.
    /// </summary>
    public static NetworkDiagnosisViewModel Current { get; } = new();

    /// <summary>
    /// Way to the internet with the state of each step.
    /// </summary>
    public IReadOnlyList<ConnectionStepViewModel> Path
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = CreatePath(null);

    private static IReadOnlyList<ConnectionStepViewModel> CreatePath(LocalNetworkState state)
    {
        return [.. ConnectionPath.Create(state).Select(x => new ConnectionStepViewModel(x))];
    }

    /// <summary>
    /// Time of the last completed check, null before the first one.
    /// </summary>
    public DateTime? LastCheck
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
    /// Automatic check (e.g. at the start). The internet is only checked if the user allows it.
    /// </summary>
    public Task CheckAsync()
    {
        return IsRunning
            ? Task.CompletedTask
            : DiagnoseAsync(SettingsManager.Current.Dashboard_PingPublicIPAddress);
    }

    public bool IsRunning
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();

            // The buttons are otherwise only updated by the next input of the user
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public string StatusMessage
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

    public StatusLevel StatusMessageLevel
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

    public IReadOnlyList<FindingViewModel> Findings
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ICommand DiagnoseCommand => new RelayCommand(_ => { _ = DiagnoseAsync(); }, _ => !IsRunning);

    public ICommand RenewAddressCommand => CreateFixCommand(LocalFix.RenewAddress);

    public ICommand FlushDnsCommand => CreateFixCommand(LocalFix.FlushDns);

    public ICommand ClearArpCacheCommand => CreateFixCommand(LocalFix.ClearArpCache);

    public ICommand RestartAdapterCommand => CreateFixCommand(LocalFix.RestartAdapter);

    public ICommand ResetNetworkCommand => CreateFixCommand(LocalFix.ResetNetwork);

    public ICommand RestartAsAdminCommand => new RelayCommand(_ => { _ = RestartAsAdminAsync(); });

    private static async Task RestartAsAdminAsync()
    {
        try
        {
            (Application.Current.MainWindow as MainWindow)?.RestartApplication(true);
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);
        }
    }

    private ICommand CreateFixCommand(LocalFix fix)
    {
        return new RelayCommand(_ => { _ = FixAsync(fix); },
            _ => !IsRunning && ConfigurationManager.Current.IsAdmin && !DialogHelper.IsAnyDialogOpen());
    }

    private void SetStatus(string message, StatusLevel level)
    {
        StatusMessageLevel = level;
        StatusMessage = message;
    }

    private async Task DiagnoseAsync(bool checkInternet = true)
    {
        IsRunning = true;
        Findings = [];
        SetStatus(Strings.Diagnosing, StatusLevel.None);

        try
        {
            await DiagnoseCoreAsync(checkInternet);
        }
        catch (Exception ex)
        {
            Log.Error("Error in the diagnosis of the network connection.", ex);
            SetStatus(ex.Message, StatusLevel.Error);
        }
        finally
        {
            IsRunning = false;
        }
    }

    private async Task DiagnoseCoreAsync(bool checkInternet = true)
    {
        var conflicts = LocalDiagnosis.FindDeviceConflicts(InventoryService.Current.Devices, DateTime.Now);

        _state = await Task.Run(() => LocalDiagnosis.MeasureAsync(conflicts, CancellationToken.None,
            checkInternet));

        Path = CreatePath(_state);

        Findings = [.. LocalDiagnosis.Analyze(_state).Select(x => new FindingViewModel(
            ResourceTranslator.Translate(ResourceIdentifier.LocalProblem, x.Problem), x.Subject,
            ResourceTranslator.Translate(ResourceIdentifier.LocalProblemHelp, x.Problem),
            x.Fix is { } fix ? ResourceTranslator.Translate(ResourceIdentifier.LocalFix, fix) : null,
            x.Fix is { } fixId ? CreateFixCommand(fixId) : null))];

        LastCheck = DateTime.Now;

        if (Findings.Count == 0)
            SetStatus(Strings.NoProblemsFound, StatusLevel.Success);
        else
            SetStatus(string.Format(Strings.ProblemsFoundMessage, Findings.Count), StatusLevel.Warning);
    }

    private async Task FixAsync(LocalFix fix)
    {
        if (fix == LocalFix.ResetNetwork && !await DialogHelper.ShowConfirmationMessageAsync(
                Application.Current.MainWindow, ResourceTranslator.Translate(ResourceIdentifier.LocalFix, fix),
                Strings.ResetNetworkMessage, ChildWindowIcon.Info, Strings.Solve))
            return;

        IsRunning = true;
        SetStatus(ResourceTranslator.Translate(ResourceIdentifier.LocalFix, fix), StatusLevel.None);

        try
        {
            // The adapter is selected by the diagnosis
            _state ??= await Task.Run(() => LocalDiagnosis.MeasureAsync([], CancellationToken.None));

            await LocalDiagnosis.FixAsync(fix, _state.AdapterName);

            if (fix == LocalFix.ResetNetwork)
            {
                SetStatus(Strings.RestartWindowsMessage, StatusLevel.Warning);
                return;
            }

            // Did it help?
            await Task.Delay(TimeSpan.FromSeconds(3));
            await DiagnoseCoreAsync();

            SetStatus(string.Format(Strings.RepairDoneMessage,
                ResourceTranslator.Translate(ResourceIdentifier.LocalFix, fix)) + Environment.NewLine + StatusMessage,
                StatusMessageLevel);
        }
        catch (Exception ex)
        {
            Log.Error($"Error in the repair {fix}.", ex);
            SetStatus(ex.Message, StatusLevel.Error);
        }
        finally
        {
            IsRunning = false;
        }
    }
}
