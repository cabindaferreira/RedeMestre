using System;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Dialog with the command line of a device: waits for the prompt, continues paged output, answers questions.
/// </summary>
public sealed partial class DeviceShell(IDeviceChannel channel, TimeSpan timeout) : IDeviceExecutor
{
    // The prompt is the last text and nothing follows
    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(200);

    /// <summary>
    ///     Last prompt, e.g. "SW-01(config)#".
    /// </summary>
    public string Prompt { get; private set; } = string.Empty;

    [GeneratedRegex(@"^[\w.\-@:~()/\[\]<>+* ]{0,80}\w[\w.\-@:~()/\[\]<>+* ]{0,80}[>#\]] ?$")]
    private static partial Regex PromptRegex();

    [GeneratedRegex(@"-+ ?\(?more\)? ?-+[^\n]*$", RegexOptions.IgnoreCase)]
    private static partial Regex PagerRegex();

    [GeneratedRegex(@"press (any key|return|enter)[^\n]*$", RegexOptions.IgnoreCase)]
    private static partial Regex PressKeyRegex();

    [GeneratedRegex(@"(user ?name|login|user) ?: ?$", RegexOptions.IgnoreCase)]
    private static partial Regex UsernameRegex();

    [GeneratedRegex(@"password[^\n:]*: ?$", RegexOptions.IgnoreCase)]
    private static partial Regex PasswordRegex();

    [GeneratedRegex(@"(\[(y(es)?/no?)\]|\(y(es)?/no?\)|\[confirm\]|\?)( ?\[\w+\])? ?:? ?$", RegexOptions.IgnoreCase)]
    private static partial Regex QuestionRegex();

    [GeneratedRegex(@"\x1B(\[[0-?]*[ -/]*[@-~]|[()][A-Z0-9]|[=>78DEHMc])")]
    private static partial Regex AnsiRegex();

    /// <summary>
    ///     Waits for the first prompt. On a console cable the device asks for the username and password.
    /// </summary>
    public string Login(string username, string password, CancellationToken cancellationToken)
    {
        var passwordSent = false;

        return ReadUntilPrompt(line =>
        {
            if (line.Contains("initial configuration dialog", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("terminate autoinstall", StringComparison.OrdinalIgnoreCase))
                return line.Contains("terminate", StringComparison.OrdinalIgnoreCase) ? "yes" : "no";

            // Asked again: the username or password is wrong
            if (UsernameRegex().IsMatch(line))
                return passwordSent
                    ? throw new DeviceConfigException(DeviceConfigError.LoginFailed)
                    : username ?? string.Empty;

            if (!PasswordRegex().IsMatch(line))
                return null;

            if (passwordSent)
                throw new DeviceConfigException(DeviceConfigError.LoginFailed);

            passwordSent = true;
            return password ?? string.Empty;
        }, cancellationToken);
    }

    /// <summary>
    ///     Changes to the privileged mode ("SW-01>" to "SW-01#").
    /// </summary>
    public void Enable(string username, string password, CancellationToken cancellationToken)
    {
        if (!Prompt.TrimEnd().EndsWith('>'))
            return;

        var passwordSent = false;

        channel.Write("enable\r");

        ReadUntilPrompt(line =>
        {
            if (UsernameRegex().IsMatch(line))
                return username ?? string.Empty;

            if (!PasswordRegex().IsMatch(line))
                return null;

            if (passwordSent)
                throw new DeviceConfigException(DeviceConfigError.EnableFailed);

            passwordSent = true;
            return password ?? string.Empty;
        }, cancellationToken);

        if (Prompt.TrimEnd().EndsWith('>'))
            throw new DeviceConfigException(DeviceConfigError.EnableFailed);
    }

    public string Execute(DeviceCommand command, CancellationToken cancellationToken)
    {
        channel.Write(command.Text + "\r");

        string output;

        try
        {
            output = ReadUntilPrompt(line => QuestionRegex().IsMatch(line)
                ? command.Answer ?? throw new DeviceConfigException(DeviceConfigError.CommandRejected,
                    $"{command.DisplayText}: {line.Trim()}")
                : null, cancellationToken, command.ClosesConnection);
        }
        catch (DeviceConfigException ex) when (command.ClosesConnection && ex.Error == DeviceConfigError.NoAnswer)
        {
            return string.Empty;
        }

        // The device repeats the command in the first line
        var lineEnd = output.IndexOf('\n');

        return lineEnd >= 0 && output[..lineEnd].Contains(command.Text.Trim()[..Math.Min(10, command.Text.Trim().Length)],
            StringComparison.Ordinal)
            ? output[(lineEnd + 1)..]
            : output;
    }

    /// <summary>
    ///     Reads until the prompt is shown and returns the text before it.
    /// </summary>
    /// <param name="answer">Returns the answer to the last line, or null if it isn't a question.</param>
    private string ReadUntilPrompt(Func<string, string> answer, CancellationToken cancellationToken,
        bool closesConnection = false)
    {
        var received = new StringBuilder();
        var pages = new StringBuilder();
        var lastReceived = Stopwatch.StartNew();

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string text;

            try
            {
                text = channel.Read();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new DeviceConfigException(DeviceConfigError.NoAnswer, ex.Message, ex);
            }

            if (text.Length > 0)
            {
                received.Append(text);
                lastReceived.Restart();
                continue;
            }

            if (lastReceived.Elapsed > (closesConnection ? TimeSpan.FromSeconds(5) : timeout))
                throw new DeviceConfigException(DeviceConfigError.NoAnswer, Clean(received.ToString()).Trim());

            if (received.Length == 0 || lastReceived.Elapsed < QuietTime)
            {
                Thread.Sleep(20);
                continue;
            }

            var current = Clean(received.ToString());
            var line = current[(current.LastIndexOf('\n') + 1)..];
            var pager = PagerRegex().Match(line);

            string reply = null;

            if (pager.Success)
            {
                pages.Append(current, 0, current.Length - pager.Length);
                received.Clear();
                channel.Write(" ");
                lastReceived.Restart();
                continue;
            }

            // "Press RETURN to get started." is followed by empty lines
            if (PressKeyRegex().IsMatch(current.TrimEnd()))
                reply = string.Empty;
            else if (line.Trim().Length > 0)
                reply = answer(line);

            if (reply != null)
            {
                pages.Append(current).Append('\n');
                received.Clear();
                channel.Write(reply + "\r");
                lastReceived.Restart();
                continue;
            }

            if (PromptRegex().IsMatch(line))
            {
                Prompt = line.Trim();
                return pages.Append(current, 0, current.Length - line.Length).ToString();
            }

            Thread.Sleep(20);
        }
    }

    /// <summary>
    ///     Removes the control characters of the terminal (colors, overwritten text).
    /// </summary>
    public static string Clean(string text)
    {
        text = AnsiRegex().Replace(text, string.Empty).Replace("\0", string.Empty).Replace("\a", string.Empty);

        var result = new StringBuilder(text.Length);
        var lines = text.Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
                result.Append('\n');

            // "abc\rdef" is shown as "def"
            var line = lines[i].TrimEnd('\r');
            line = line[(line.LastIndexOf('\r') + 1)..];

            var lineStart = result.Length;

            foreach (var c in line)
            {
                if (c != '\b')
                    result.Append(c);
                else if (result.Length > lineStart)
                    result.Length--;
            }
        }

        return result.ToString();
    }

    public void Dispose()
    {
        channel.Dispose();
    }
}
