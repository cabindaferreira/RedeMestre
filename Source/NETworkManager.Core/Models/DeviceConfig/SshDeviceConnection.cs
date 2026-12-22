using System;
using System.Threading;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     SSH connection to a device.
/// </summary>
public sealed class SshDeviceConnection : IDeviceExecutor
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(60);

    private readonly SshClient _client;

    /// <param name="knownFingerprint">Known key of the device, null at the first connection.</param>
    public SshDeviceConnection(string host, int port, string username, string password, string knownFingerprint)
    {
        var passwordMethod = new PasswordAuthenticationMethod(username, password);
        var keyboardMethod = new KeyboardInteractiveAuthenticationMethod(username);

        keyboardMethod.AuthenticationPrompt += (_, e) =>
        {
            foreach (var prompt in e.Prompts)
                prompt.Response = password;
        };

        _client = new SshClient(new ConnectionInfo(host, port, username, passwordMethod, keyboardMethod)
        {
            Timeout = TimeSpan.FromSeconds(15)
        });

        var keyChanged = false;

        _client.HostKeyReceived += (_, e) =>
        {
            Fingerprint = e.FingerPrintSHA256;
            keyChanged = !string.IsNullOrEmpty(knownFingerprint) && knownFingerprint != Fingerprint;
            e.CanTrust = !keyChanged;
        };

        try
        {
            _client.Connect();
        }
        catch (Exception ex)
        {
            _client.Dispose();

            if (keyChanged)
                throw new DeviceConfigException(DeviceConfigError.HostKeyChanged, Fingerprint, ex);

            if (ex is SshAuthenticationException)
                throw new DeviceConfigException(DeviceConfigError.LoginFailed, null, ex);

            throw new DeviceConfigException(DeviceConfigError.NoAnswer, ex.Message, ex);
        }
    }

    /// <summary>
    ///     SHA-256 fingerprint of the key of the device.
    /// </summary>
    public string Fingerprint { get; private set; }

    /// <summary>
    ///     Software of the SSH server, e.g. "SSH-2.0-ROSSSH".
    /// </summary>
    public string ServerVersion => _client.ConnectionInfo.ServerVersion ?? string.Empty;

    public string Execute(DeviceCommand command, CancellationToken cancellationToken)
    {
        using var sshCommand = _client.CreateCommand(command.Text);
        sshCommand.CommandTimeout = CommandTimeout;

        using var registration = cancellationToken.Register(() => sshCommand.CancelAsync());

        try
        {
            var output = sshCommand.Execute();

            cancellationToken.ThrowIfCancellationRequested();

            output = DeviceShell.Clean(output + sshCommand.Error);

            return sshCommand.ExitStatus is null or 0 || command.IsOptional || command.ClosesConnection
                ? output
                : throw new DeviceConfigException(DeviceConfigError.CommandRejected,
                    $"{command.DisplayText}: {output.Trim()}");
        }
        catch (Exception ex) when (ex is SshException or SshOperationTimeoutException or ObjectDisposedException)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (command.ClosesConnection)
                return string.Empty;

            throw new DeviceConfigException(DeviceConfigError.NoAnswer, ex.Message, ex);
        }
    }

    /// <summary>
    ///     Opens the interactive command line (devices without support for single commands).
    /// </summary>
    public IDeviceChannel OpenShell()
    {
        return new ShellChannel(_client.CreateShellStream("vt100", 250, 200, 0, 0, 65536));
    }

    public void Dispose()
    {
        _client.Dispose();
    }

    private sealed class ShellChannel(ShellStream stream) : IDeviceChannel
    {
        public void Write(string text)
        {
            stream.Write(text);
            stream.Flush();
        }

        public string Read()
        {
            var text = stream.Read();

            return text.Length > 0 || stream.CanRead ? text : throw new SshConnectionException("Connection closed.");
        }

        public void Dispose()
        {
            stream.Dispose();
        }
    }
}
