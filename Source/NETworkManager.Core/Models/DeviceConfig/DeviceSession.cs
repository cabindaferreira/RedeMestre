using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Connection to a device: recognizes the operating system, runs tasks and the diagnosis. The methods block, call
///     them on a background thread.
/// </summary>
public sealed partial class DeviceSession : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly IDeviceExecutor _executor;
    private readonly SshDeviceConnection _ssh;

    private DeviceSession(IDeviceExecutor executor, DeviceFacts facts, SshDeviceConnection ssh = null)
    {
        _executor = executor;
        _ssh = ssh;
        Facts = facts;
    }

    public DeviceFacts Facts { get; }

    /// <summary>
    ///     Key of the device (SSH).
    /// </summary>
    public string Fingerprint => _ssh?.Fingerprint;

    // Errors of the command lines. They have no exit code
    [GeneratedRegex(@"^\s*(% ?(Invalid|Incomplete|Ambiguous|Unknown|Unrecognized|Bad|Cannot|Error|Not )|Error:|Invalid input|Incomplete input|Ambiguous input|Command rejected|failure:|syntax error|bad command name|expected |input does not match|invalid value|no such item|value of |ambiguous value|couldn't )[^\n]*",
        RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex ErrorRegex();

    /// <summary>
    ///     Connects over the network.
    /// </summary>
    public static DeviceSession ConnectSsh(string host, int port, string username, string password,
        string enablePassword, string knownFingerprint, CancellationToken cancellationToken)
    {
        var ssh = new SshDeviceConnection(host, port, username, password, knownFingerprint);

        try
        {
            // The interactive command line isn't needed
            if (ssh.ServerVersion.Contains("ROSSSH", StringComparison.OrdinalIgnoreCase))
                return new DeviceSession(ssh, GetMikroTikFacts(ssh, cancellationToken), ssh);

            if (IsLinuxServer(ssh, cancellationToken))
                return new DeviceSession(ssh, GetLinuxFacts(ssh, cancellationToken), ssh);

            // Many devices accept only one channel for each connection
            var shell = new DeviceShell(ssh.OpenShell(), Timeout);

            return new DeviceSession(shell, Prepare(shell, username, password, enablePassword, cancellationToken), ssh);
        }
        catch
        {
            ssh.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Connects over an open channel, e.g. a console cable.
    /// </summary>
    public static DeviceSession Connect(IDeviceChannel channel, string username, string password,
        string enablePassword, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        var shell = new DeviceShell(channel, timeout ?? Timeout);

        try
        {
            return new DeviceSession(shell, Prepare(shell, username, password, enablePassword, cancellationToken));
        }
        catch
        {
            shell.Dispose();
            throw;
        }
    }

    private static bool IsLinuxServer(SshDeviceConnection ssh, CancellationToken cancellationToken)
    {
        if (!ssh.ServerVersion.Contains("OpenSSH", StringComparison.OrdinalIgnoreCase) &&
            !ssh.ServerVersion.Contains("dropbear", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            return ssh.Execute(new DeviceCommand("uname -s") { IsOptional = true }, cancellationToken).Trim() == "Linux";
        }
        catch (DeviceConfigException)
        {
            return false;
        }
    }

    private static DeviceFacts Prepare(DeviceShell shell, string username, string password, string enablePassword,
        CancellationToken cancellationToken)
    {
        shell.Login(username, password, cancellationToken);

        // <HUAWEI>
        if (shell.Prompt.StartsWith('<') && shell.Prompt.EndsWith('>'))
        {
            shell.Execute(new DeviceCommand("screen-length 0 temporary"), cancellationToken);

            var version = shell.Execute(new DeviceCommand("display version"), cancellationToken);

            return version.Contains("Versatile Routing Platform", StringComparison.OrdinalIgnoreCase)
                ? new DeviceFacts(DevicePlatform.Huawei, FindLine(version, "HUAWEI", "VRP"))
                : throw new DeviceConfigException(DeviceConfigError.NotSupported, FirstLine(version));
        }

        // [admin@MikroTik] >
        if (shell.Prompt.StartsWith('[') && shell.Prompt.Contains('@'))
            return GetMikroTikFacts(shell, cancellationToken);

        shell.Enable(username, string.IsNullOrEmpty(enablePassword) ? password : enablePassword, cancellationToken);
        shell.Execute(new DeviceCommand("terminal length 0"), cancellationToken);

        var output = shell.Execute(new DeviceCommand("show version"), cancellationToken);

        if (output.Contains("Cisco IOS", StringComparison.OrdinalIgnoreCase))
            return new DeviceFacts(DevicePlatform.CiscoIOS, FindLine(output, "Cisco IOS"));

        if (output.Contains("Image stamp", StringComparison.OrdinalIgnoreCase))
        {
            shell.Execute(new DeviceCommand("no page"), cancellationToken);
            return new DeviceFacts(DevicePlatform.Aruba, FindLine(output, "WB.", "YA.", "YB.", "YC.", "KB.", "WC.", "RA."));
        }

        throw new DeviceConfigException(DeviceConfigError.NotSupported, FirstLine(output));
    }

    private static DeviceFacts GetMikroTikFacts(IDeviceExecutor executor, CancellationToken cancellationToken)
    {
        var version = executor.Execute(new DeviceCommand(
                ":put ([/system resource get board-name].\", RouterOS \".[/system resource get version])"),
            cancellationToken);

        // A menu that isn't installed is a syntax error, :parse reports it at runtime
        var wireless = executor.Execute(new DeviceCommand(
                ":do {[[:parse \"/interface wifi print count-only\"]]; :put \"menu-wifi\"} on-error={}; :do {[[:parse \"/interface wireless print count-only\"]]; :put \"menu-wireless\"} on-error={}")
            { IsOptional = true }, cancellationToken);

        return new DeviceFacts(DevicePlatform.MikroTik, FirstLine(version),
            Regex.Match(wireless, @"[1-9]\d*\s+menu-(wifi|wireless)\s") is { Success: true } menu
                ? menu.Groups[1].Value
                : null);
    }

    private static DeviceFacts GetLinuxFacts(IDeviceExecutor executor, CancellationToken cancellationToken)
    {
        var output = executor.Execute(new DeviceCommand(
                "id -u; . /etc/os-release 2>/dev/null; echo \"${PRETTY_NAME:-Linux}\"") { IsOptional = true },
            cancellationToken).Trim().Split('\n');

        return new DeviceFacts(DevicePlatform.Linux, output[^1].Trim(), null, output[0].Trim() == "0");
    }

    /// <summary>
    ///     Ports and interfaces of the device to select from.
    /// </summary>
    public List<DeviceInterface> GetInterfaces(CancellationToken cancellationToken)
    {
        var command = Facts.Platform switch
        {
            DevicePlatform.CiscoIOS => "show ip interface brief",
            DevicePlatform.Huawei => "display interface brief",
            DevicePlatform.Aruba => "show interfaces brief",
            DevicePlatform.MikroTik =>
                ":foreach i in=[/interface find] do={:put ([/interface get $i name].\";\".[/interface get $i running])}",
            _ => "ip -br link"
        };

        return ParseInterfaces(Facts.Platform,
            _executor.Execute(new DeviceCommand(command) { IsOptional = true }, cancellationToken));
    }

    public static List<DeviceInterface> ParseInterfaces(DevicePlatform platform, string output)
    {
        var result = new List<DeviceInterface>();

        foreach (var line in output.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            var columns = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

            switch (platform)
            {
                // Interface  IP-Address  OK? Method Status  Protocol
                case DevicePlatform.CiscoIOS when columns.Length >= 6 && columns[0] != "Interface":
                    result.Add(new DeviceInterface(columns[0], columns[^1] == "up"));
                    break;
                // Interface  PHY  Protocol  InUti ...
                case DevicePlatform.Huawei when columns.Length >= 3 && char.IsLetter(columns[0][0]) &&
                                                char.IsDigit(columns[0][^1]):
                    result.Add(new DeviceInterface(columns[0], columns[1] == "up"));
                    break;
                // Port  Type  | Intrusion  Enabled  Status ...
                case DevicePlatform.Aruba when line.Contains('|') && columns[0].Any(char.IsDigit):
                    result.Add(new DeviceInterface(columns[0].Split('-')[0], columns.Contains("Up")));
                    break;
                case DevicePlatform.MikroTik when line.Contains(';'):
                    result.Add(new DeviceInterface(line[..line.LastIndexOf(';')], line.EndsWith(";true")));
                    break;
                case DevicePlatform.Linux when columns.Length >= 2:
                    result.Add(new DeviceInterface(columns[0].Split('@')[0], columns[1] == "UP"));
                    break;
            }
        }

        return result;
    }

    /// <summary>
    ///     Whole configuration of the device as text.
    /// </summary>
    public string GetConfiguration(CancellationToken cancellationToken)
    {
        var configuration = Run(DeviceTasks.GetBackupCommand(Facts.Platform), cancellationToken);

        return configuration.Trim().Length > 0
            ? configuration
            : throw new DeviceConfigException(DeviceConfigError.NoAnswer, "Empty configuration");
    }

    /// <summary>
    ///     Runs the commands of a task. If a command is rejected, the following ones are not run and nothing is saved.
    /// </summary>
    public string Run(DeviceTaskId task, IReadOnlyList<DeviceCommand> commands, CancellationToken cancellationToken)
    {
        var output = new StringBuilder();
        var leave = DeviceTasks.GetLeaveCommand(Facts.Platform);

        try
        {
            foreach (var command in commands)
                output.Append("> ").AppendLine(command.DisplayText).AppendLine(Run(command, cancellationToken).Trim());
        }
        catch (DeviceConfigException ex) when (ex.Error == DeviceConfigError.CommandRejected && leave != null)
        {
            _executor.Execute(leave, cancellationToken);
            throw;
        }

        if (commands.Any(x => x.ClosesConnection))
            return output.ToString();

        if (leave != null)
            Run(leave, cancellationToken);

        var save = DeviceTasks.GetSaveCommand(Facts.Platform);

        if (save != null && DeviceTasks.ChangesConfiguration(task))
            output.Append("> ").AppendLine(save.DisplayText).AppendLine(Run(save, cancellationToken).Trim());

        return output.ToString();
    }

    public List<DeviceFinding> Diagnose(CancellationToken cancellationToken)
    {
        return DeviceDiagnosis.Analyze(Facts.Platform,
            [.. DeviceDiagnosis.GetCommands(Facts.Platform).Select(x => _executor.Execute(x, cancellationToken))]);
    }

    private string Run(DeviceCommand command, CancellationToken cancellationToken)
    {
        var output = _executor.Execute(command, cancellationToken);

        // A configuration can contain any text
        if (command.IsOptional || Facts.Platform == DevicePlatform.Linux ||
            command == DeviceTasks.GetBackupCommand(Facts.Platform))
            return output;

        var error = ErrorRegex().Match(output);

        return error.Success
            ? throw new DeviceConfigException(DeviceConfigError.CommandRejected,
                $"{command.DisplayText}: {error.Value.Trim()}")
            : output;
    }

    private static string FirstLine(string text)
    {
        return text.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Length > 0);
    }

    private static string FindLine(string text, params string[] values)
    {
        return text.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => values.Any(x.Contains)) ?? FirstLine(text);
    }

    public void Dispose()
    {
        _executor.Dispose();
        _ssh?.Dispose();
    }
}
