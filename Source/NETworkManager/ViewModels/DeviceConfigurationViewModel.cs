using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using log4net;
using NETworkManager.Dialogs;
using NETworkManager.Inventory;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.DeviceConfig;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

/// <summary>
/// Task in the list, grouped by set up, ports and repair.
/// </summary>
public record DeviceTaskItem(DeviceTaskId Id, string Name, string Group)
{
    // Read by screen readers
    public override string ToString()
    {
        return Name;
    }
}

/// <summary>
/// View model to configure and repair routers, switches, access points and servers without commands.
/// </summary>
public class DeviceConfigurationViewModel : ViewModelBase
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(DeviceConfigurationViewModel));

    private DeviceSession _session;
    private CancellationTokenSource _cancellationTokenSource;
    private IReadOnlyList<string> _interfaces = [];

    #region Connection
    public bool UseConsoleCable
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();

            if (value)
                SerialPorts = SerialDeviceChannel.GetPortNames();
        }
    }

    public IReadOnlyList<string> SerialPorts
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
            SelectedSerialPort = value.FirstOrDefault();
        }
    } = [];

    public string SelectedSerialPort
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

    public int BaudRate
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = 9600;

    public string Host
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

    public int Port
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = 22;

    public string Username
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

    public IReadOnlyList<int> BaudRates { get; } = [9600, 19200, 38400, 57600, 115200];

    public SecureString Password { get; set; }

    public SecureString EnablePassword { get; set; }

    public bool IsBusy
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

    public bool IsConnected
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

    public string DeviceVersion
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

    #endregion

    #region Tasks
    public ICollectionView Tasks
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

    public DeviceTaskItem SelectedTask
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
            CreateParameters();
        }
    }

    public IReadOnlyList<DeviceTaskParameterViewModel> Parameters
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

    public string Preview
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

    public bool IsValid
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

    public string Output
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

    #endregion

    public ICommand ConnectCommand => new RelayCommand(_ => ConnectAction());

    public ICommand ApplyCommand => new RelayCommand(_ => { _ = ApplyAsync(); },
        _ => IsConnected && !IsBusy && IsValid && !DialogHelper.IsAnyDialogOpen());

    public ICommand DiagnoseCommand => new RelayCommand(_ => { _ = DiagnoseAsync(); }, _ => IsConnected && !IsBusy);

    public ICommand BackupCommand => new RelayCommand(_ => { _ = BackupAsync(); }, _ => IsConnected && !IsBusy);

    /// <summary>
    /// Host of the inventory to configure.
    /// </summary>
    public void SetHost(string host)
    {
        if (IsConnected || IsBusy)
            Disconnect();

        UseConsoleCable = false;
        Host = host;
        Port = 22;
        SetStatus(null, StatusLevel.None);
    }

    private void SetStatus(string message, StatusLevel level)
    {
        StatusMessageLevel = level;
        StatusMessage = message;
    }

    private void ConnectAction()
    {
        if (IsConnected || IsBusy)
            Disconnect();
        else
            _ = ConnectAsync();
    }

    private void Disconnect()
    {
        _cancellationTokenSource?.Cancel();

        var session = _session;
        _session = null;

        // Closing can wait for the device
        if (session != null)
            Task.Run(session.Dispose);

        IsConnected = false;
        DeviceVersion = null;
        Tasks = null;
        SelectedTask = null;
        Findings = [];
        Output = null;
        _interfaces = [];
    }

    private async Task ConnectAsync()
    {
        var host = Host?.Trim();
        var key = $"{host}:{Port}";
        var keys = InventoryService.Current.DeviceKeys;
        var password = Password == null ? string.Empty : SecureStringHelper.ConvertToString(Password);
        var enablePassword = EnablePassword == null ? null : SecureStringHelper.ConvertToString(EnablePassword);
        var username = Username?.Trim() ?? string.Empty;

        if (UseConsoleCable ? SelectedSerialPort == null : string.IsNullOrEmpty(host) || username.Length == 0)
            return;

        SetStatus(Strings.ConnectingToDevice, StatusLevel.None);

        while (true)
        {
            try
            {
                var useConsoleCable = UseConsoleCable;
                var serialPort = SelectedSerialPort;
                var baudRate = BaudRate;
                var port = Port;
                var knownKey = keys.GetValueOrDefault(key);

                var result = await RunAsync(token =>
                {
                    var session = useConsoleCable
                        ? DeviceSession.Connect(new SerialDeviceChannel(serialPort, baudRate), username, password,
                            enablePassword, token)
                        : DeviceSession.ConnectSsh(host, port, username, password, enablePassword, knownKey, token);

                    try
                    {
                        return (session, interfaces: session.GetInterfaces(token));
                    }
                    catch
                    {
                        session.Dispose();
                        throw;
                    }
                });

                _session = result.session;
                _interfaces = [.. result.interfaces.Select(x => x.Name)];

                if (!useConsoleCable && knownKey != _session.Fingerprint)
                {
                    keys[key] = _session.Fingerprint;
                    InventoryService.Current.Save();
                }

                DeviceVersion = _session.Facts.Version;
                Tasks = CreateTasks(_session.Facts);
                IsConnected = true;
                SetStatus(null, StatusLevel.None);

                return;
            }
            catch (DeviceConfigException ex) when (ex.Error == DeviceConfigError.HostKeyChanged)
            {
                if (!await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
                        ResourceTranslator.Translate(ResourceIdentifier.DeviceConfigError, ex.Error),
                        string.Format(Strings.HostKeyChangedMessage, host), ChildWindowIcon.Info,
                        Strings.TrustNewKey))
                {
                    ShowError(ex);
                    return;
                }

                keys.Remove(key);
            }
            catch (Exception ex)
            {
                ShowError(ex);
                return;
            }
        }
    }

    private static ListCollectionView CreateTasks(DeviceFacts facts)
    {
        var view = new ListCollectionView(DeviceTasks.GetTasks(facts).Select(x => new DeviceTaskItem(x,
            ResourceTranslator.Translate(ResourceIdentifier.DeviceTaskId, x),
            ResourceTranslator.Translate(ResourceIdentifier.DeviceTaskGroup, x switch
            {
                < DeviceTaskId.CreateVlan => "Setup",
                < DeviceTaskId.RestartPort => "Ports",
                _ => "Repair"
            }))).ToList());

        view.GroupDescriptions!.Add(new PropertyGroupDescription(nameof(DeviceTaskItem.Group)));
        view.MoveCurrentToPosition(-1);

        return view;
    }

    private void CreateParameters()
    {
        Output = null;
        Parameters = SelectedTask == null || _session == null
            ? []
            : [.. DeviceTasks.GetParameters(SelectedTask.Id, _session.Facts.Platform)
                .Select(x => new DeviceTaskParameterViewModel(x, _interfaces, UpdatePreview))];

        UpdatePreview();
    }

    private Dictionary<DeviceTaskParameter, string> GetValues()
    {
        return Parameters.ToDictionary(x => x.Parameter, x => x.Value?.Trim() ?? string.Empty);
    }

    private void UpdatePreview()
    {
        var values = GetValues();

        IsValid = SelectedTask != null && _session != null &&
                  DeviceTasks.AreValid(SelectedTask.Id, _session.Facts.Platform, values);
        Preview = IsValid
            ? string.Join(Environment.NewLine, DeviceTasks.CreateCommands(SelectedTask.Id, _session.Facts, values))
            : null;
    }

    private async Task ApplyAsync()
    {
        var task = SelectedTask;
        var session = _session;
        var commands = DeviceTasks.CreateCommands(task.Id, session.Facts, GetValues());

        if (DeviceTasks.MayInterruptConnection(task.Id) && !await DialogHelper.ShowConfirmationMessageAsync(
                Application.Current.MainWindow, task.Name, Strings.MayInterruptMessage, ChildWindowIcon.Info,
                Strings.ApplyToDevice))
            return;

        SetStatus(Strings.Applying, StatusLevel.None);

        try
        {
            string backupPath = null;

            var output = await RunAsync(token =>
            {
                // Without a copy nothing is changed
                if (DeviceTasks.ChangesConfiguration(task.Id))
                    backupPath = SaveBackup(session, token);

                return session.Run(task.Id, commands, token);
            });

            if (task.Id == DeviceTaskId.RestartDevice)
                Disconnect();

            Output = output;
            SetStatus(string.Format(Strings.TaskDoneMessage, task.Name) + (backupPath == null
                ? string.Empty
                : Environment.NewLine + string.Format(Strings.ConfigurationSavedMessage, backupPath)), StatusLevel.Success);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private string SaveBackup(DeviceSession session, CancellationToken cancellationToken)
    {
        var configuration = session.GetConfiguration(cancellationToken);
        var name = string.Concat((UseConsoleCable ? SelectedSerialPort : Host.Trim()).Select(x =>
            Path.GetInvalidFileNameChars().Contains(x) ? '_' : x));
        var path = Path.Combine(InventoryService.BackupFolder, $"{name}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");

        Directory.CreateDirectory(InventoryService.BackupFolder);
        File.WriteAllText(path, configuration);

        return path;
    }

    private async Task BackupAsync()
    {
        var session = _session;
        SetStatus(Strings.Applying, StatusLevel.None);

        try
        {
            var path = await RunAsync(token => SaveBackup(session, token));

            SetStatus(string.Format(Strings.ConfigurationSavedMessage, path), StatusLevel.Success);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private async Task DiagnoseAsync()
    {
        var session = _session;
        SetStatus(Strings.Applying, StatusLevel.None);

        try
        {
            var findings = await RunAsync(session.Diagnose);

            Findings = [.. findings.Select(x => new FindingViewModel(
                ResourceTranslator.Translate(ResourceIdentifier.DeviceProblem, x.Problem), x.Subject,
                ResourceTranslator.Translate(ResourceIdentifier.DeviceProblemHelp, x.Problem),
                x.Fix is { } fix ? ResourceTranslator.Translate(ResourceIdentifier.DeviceTaskId, fix) : null,
                x.Fix == null ? null : new RelayCommand(_ => SelectFix(x), _ => !IsBusy)))];

            if (findings.Count == 0)
                SetStatus(Strings.NoDeviceProblemsFound, StatusLevel.Success);
            else
                SetStatus(string.Format(Strings.ProblemsFoundMessage, findings.Count), StatusLevel.Warning);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    /// <summary>
    /// Opens the task that solves the problem with the values filled in.
    /// </summary>
    private void SelectFix(DeviceFinding finding)
    {
        SelectedTask = Tasks?.Cast<DeviceTaskItem>().FirstOrDefault(x => x.Id == finding.Fix);

        if (Parameters.FirstOrDefault(x => x.IsInterface) is { } parameter)
            parameter.Value = finding.Subject;
    }

    private async Task<T> RunAsync<T>(Func<CancellationToken, T> action)
    {
        IsBusy = true;
        var cancellationTokenSource = _cancellationTokenSource = new CancellationTokenSource();

        try
        {
            var result = await Task.Run(() => action(cancellationTokenSource.Token));

            // Disconnected by the user in the meantime
            if (cancellationTokenSource.IsCancellationRequested)
            {
                if (result is ValueTuple<DeviceSession, List<DeviceInterface>> connection)
                    connection.Item1.Dispose();

                throw new OperationCanceledException();
            }

            return result;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowError(Exception exception)
    {
        switch (exception)
        {
            case OperationCanceledException:
                SetStatus(null, StatusLevel.None);
                return;
            case DeviceConfigException ex:
                Log.Warn("Error while configuring a device: " + ex.Error);

                if (ex.Error == DeviceConfigError.NoAnswer)
                    Disconnect();

                SetStatus(ResourceTranslator.Translate(ResourceIdentifier.DeviceConfigError, ex.Error) +
                          (string.IsNullOrWhiteSpace(ex.Details) ? string.Empty : Environment.NewLine + ex.Details.Trim()),
                    StatusLevel.Error);
                return;
            default:
                Log.Error("Error while configuring a device.", exception);
                SetStatus(exception.Message, StatusLevel.Error);
                return;
        }
    }
}
