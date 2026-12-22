using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Reads the state of a device and finds common problems. The rules are part of the application, neither the
///     device nor this computer needs a connection to the internet.
/// </summary>
public static partial class DeviceDiagnosis
{
    private const int HighCpuPercent = 85;
    private const int LowMemoryPercent = 10;
    private const int DiskFullPercent = 90;

    // A few errors are normal, e.g. when a cable is plugged in
    private const long MinErrors = 100;

    [GeneratedRegex(@"^(\S+) is (?:administratively )?(?:up|down)", RegexOptions.Multiline)]
    private static partial Regex CiscoInterfaceRegex();

    [GeneratedRegex(@"(\d+) input errors, (\d+) CRC")]
    private static partial Regex CiscoErrorsRegex();

    [GeneratedRegex(@"one minute: (\d+)%")]
    private static partial Regex CiscoCpuRegex();

    [GeneratedRegex(@"DUPADDR: Duplicate address (\S+)|ARP_DUPLICATE_IPADDR.*?(\d+\.\d+\.\d+\.\d+)")]
    private static partial Regex DuplicateAddressRegex();

    [GeneratedRegex(@"MACFLAP_NOTIF.*?between port (\S+) and port (\S+)|(?:LOOPBACK|LOOPGUARD|BPDUGUARD)\S*:.*?((?:Gi|Fa|Te|Gigabit|Fast|Ten)\S*\d)",
        RegexOptions.IgnoreCase)]
    private static partial Regex LoopRegex();

    [GeneratedRegex(@"DUPLEX_MISMATCH: duplex mismatch discovered on (\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex DuplexMismatchRegex();

    [GeneratedRegex(@"NATIVE_VLAN_MISMATCH: Native VLAN mismatch discovered on (\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex NativeVlanRegex();

    [GeneratedRegex(@"CPU usage\s*:\s*(\d+)%|one minute\s*:\s*(\d+)%|1 minute[^\d\n]*(\d+)%", RegexOptions.IgnoreCase)]
    private static partial Regex HuaweiCpuRegex();

    [GeneratedRegex(@"^(\S*\d+/\d+/\d+\S*)\s+(\S+)\s+(\S+)\s+[\d.]+%\s+[\d.]+%\s+(\d+)\s+(\d+)", RegexOptions.Multiline)]
    private static partial Regex HuaweiInterfaceRegex();

    /// <summary>
    ///     Commands that read the state, they never change anything.
    /// </summary>
    public static IReadOnlyList<DeviceCommand> GetCommands(DevicePlatform platform)
    {
        string[] commands = platform switch
        {
            DevicePlatform.CiscoIOS =>
            [
                "show interfaces status err-disabled", "show interfaces", "show processes cpu | include CPU",
                "show logging", "show ip dhcp conflict", "show ip route 0.0.0.0", "show running-config | include ip default-gateway|ip routing"
            ],
            DevicePlatform.Huawei =>
            [
                "display interface brief", "display cpu-usage", "display logbuffer", "display error-down recovery",
                "display ip routing-table 0.0.0.0"
            ],
            DevicePlatform.Aruba => ["show interfaces brief", "show cpu", "show logging -r", "show ip"],
            DevicePlatform.MikroTik =>
            [
                ":put ([/system resource get cpu-load]); :put ([/system resource get free-memory] * 100 / [/system resource get total-memory]); :put ([/system resource get free-hdd-space] * 100 / [/system resource get total-hdd-space])",
                ":put [:len [/ip route find dst-address=0.0.0.0/0 active=yes]]",
                ":foreach i in=[/interface ethernet find] do={:put ([/interface get $i name].\";\".[/interface get $i rx-error])}",
                "/log print without-paging"
            ],
            DevicePlatform.Linux =>
            [
                "df -P -x tmpfs -x devtmpfs -x squashfs -x overlay -x iso9660", "free -m", "nproc; cat /proc/loadavg",
                "systemctl list-units --type=service --state=failed --no-legend --plain", "ip route show default"
            ],
            _ => []
        };

        return [.. commands.Select(x => new DeviceCommand(x) { IsOptional = true })];
    }

    /// <param name="platform">Operating system.</param>
    /// <param name="outputs">Outputs of <see cref="GetCommands" /> in the same order.</param>
    public static List<DeviceFinding> Analyze(DevicePlatform platform, IReadOnlyList<string> outputs)
    {
        var findings = platform switch
        {
            DevicePlatform.CiscoIOS => AnalyzeCisco(outputs),
            DevicePlatform.Huawei => AnalyzeHuawei(outputs),
            DevicePlatform.Aruba => AnalyzeAruba(outputs),
            DevicePlatform.MikroTik => AnalyzeMikroTik(outputs),
            DevicePlatform.Linux => AnalyzeLinux(outputs),
            _ => []
        };

        return [.. findings.Distinct()];
    }

    private static List<DeviceFinding> AnalyzeCisco(IReadOnlyList<string> outputs)
    {
        var findings = new List<DeviceFinding>();

        // Port      Name               Status       Reason               Err-disabled Vlans
        foreach (var line in Lines(outputs[0]).Where(x => x.Contains("err-disabled") && !x.StartsWith("Port")))
            findings.Add(new DeviceFinding(DeviceProblem.PortErrorDisabled, Columns(line)[0], DeviceTaskId.RestartPort));

        var interfaces = CiscoInterfaceRegex().Matches(outputs[1]);

        for (var i = 0; i < interfaces.Count; i++)
        {
            var end = i + 1 < interfaces.Count ? interfaces[i + 1].Index : outputs[1].Length;
            var block = outputs[1][interfaces[i].Index..end];
            var name = interfaces[i].Groups[1].Value;
            var errors = CiscoErrorsRegex().Match(block);

            if (errors.Success && long.Parse(errors.Groups[1].Value) >= MinErrors)
                findings.Add(new DeviceFinding(DeviceProblem.PortErrors, name));

            if (block.Contains("line protocol is up") && block.Contains("Half-duplex", StringComparison.OrdinalIgnoreCase))
                findings.Add(new DeviceFinding(DeviceProblem.HalfDuplex, name));
        }

        AddCpu(findings, CiscoCpuRegex().Match(outputs[2]));
        AddLog(findings, outputs[3]);

        if (Lines(outputs[4]).Any(x => IPv4.TryParse(Columns(x)[0], out _)))
            findings.Add(new DeviceFinding(DeviceProblem.DhcpConflicts, null, DeviceTaskId.ClearDhcpConflicts));

        if (!outputs[5].Contains("0.0.0.0/0") && !outputs[5].Contains("Default gateway is") &&
            !outputs[6].Contains("ip default-gateway"))
            findings.Add(new DeviceFinding(DeviceProblem.NoDefaultGateway, null, DeviceTaskId.DefaultGateway));

        return findings;
    }

    private static List<DeviceFinding> AnalyzeHuawei(IReadOnlyList<string> outputs)
    {
        var findings = new List<DeviceFinding>();

        // Interface                   PHY   Protocol InUti OutUti   inErrors  outErrors
        foreach (Match match in HuaweiInterfaceRegex().Matches(outputs[0]))
        {
            if (match.Groups[2].Value.Contains("ERROR DOWN", StringComparison.OrdinalIgnoreCase))
                continue;

            if (long.Parse(match.Groups[4].Value) >= MinErrors)
                findings.Add(new DeviceFinding(DeviceProblem.PortErrors, match.Groups[1].Value));
        }

        AddCpu(findings, HuaweiCpuRegex().Match(outputs[1]));
        AddLog(findings, outputs[2]);

        // interface                 error-down  error-down  ...
        foreach (var line in Lines(outputs[3]).Where(x => Columns(x)[0].Contains('/')))
            findings.Add(new DeviceFinding(DeviceProblem.PortErrorDisabled, Columns(line)[0], DeviceTaskId.RestartPort));

        if (!outputs[4].Contains("0.0.0.0/0"))
            findings.Add(new DeviceFinding(DeviceProblem.NoDefaultGateway, null, DeviceTaskId.DefaultGateway));

        return findings;
    }

    private static List<DeviceFinding> AnalyzeAruba(IReadOnlyList<string> outputs)
    {
        var findings = new List<DeviceFinding>();

        // Port  Type  | Intrusion Alert  Enabled  Status  Mode ...
        foreach (var line in Lines(outputs[0]).Where(x => x.Contains('|')))
        {
            var columns = Columns(line);

            if (columns.Contains("Up") && columns.Any(x => x.EndsWith("HDx", StringComparison.OrdinalIgnoreCase)))
                findings.Add(new DeviceFinding(DeviceProblem.HalfDuplex, columns[0]));
        }

        AddCpu(findings, Regex.Match(outputs[1], @"(\d+) percent busy"));

        foreach (var line in Lines(outputs[2]))
        {
            var port = Regex.Match(line, @"port (\S+?)[ -]", RegexOptions.IgnoreCase);

            if (line.Contains("Excessive CRC", StringComparison.OrdinalIgnoreCase) && port.Success)
                findings.Add(new DeviceFinding(DeviceProblem.PortErrors, port.Groups[1].Value));
            else if (line.Contains("loop detected", StringComparison.OrdinalIgnoreCase) ||
                     line.Contains("Excessive Broadcasts", StringComparison.OrdinalIgnoreCase))
                findings.Add(new DeviceFinding(DeviceProblem.NetworkLoop, port.Success ? port.Groups[1].Value : null));
            else if (line.Contains("Duplicate IP", StringComparison.OrdinalIgnoreCase))
                findings.Add(new DeviceFinding(DeviceProblem.DuplicateIPAddress,
                    Regex.Match(line, @"\d+\.\d+\.\d+\.\d+") is { Success: true } ip ? ip.Value : null,
                    DeviceTaskId.ClearArpCache));
        }

        if (Regex.IsMatch(outputs[3], @"Default Gateway\s*:\s*(\r?\n|$)"))
            findings.Add(new DeviceFinding(DeviceProblem.NoDefaultGateway, null, DeviceTaskId.DefaultGateway));

        return findings;
    }

    private static List<DeviceFinding> AnalyzeMikroTik(IReadOnlyList<string> outputs)
    {
        var findings = new List<DeviceFinding>();
        var values = Lines(outputs[0]).Select(x => int.TryParse(x.Trim(), out var value) ? value : -1).ToList();

        if (values.Count == 3)
        {
            if (values[0] >= HighCpuPercent)
                findings.Add(new DeviceFinding(DeviceProblem.HighCpu, $"{values[0]}%"));

            if (values[1] is >= 0 and < LowMemoryPercent)
                findings.Add(new DeviceFinding(DeviceProblem.LowMemory, $"{100 - values[1]}%", DeviceTaskId.RestartDevice));

            if (values[2] is >= 0 and < 100 - DiskFullPercent)
                findings.Add(new DeviceFinding(DeviceProblem.DiskFull, $"{100 - values[2]}%"));
        }

        if (outputs[1].Trim() == "0")
            findings.Add(new DeviceFinding(DeviceProblem.NoDefaultGateway, null, DeviceTaskId.DefaultGateway));

        foreach (var line in Lines(outputs[2]))
        {
            var separator = line.LastIndexOf(';');

            if (separator > 0 && long.TryParse(line[(separator + 1)..].Trim(), out var errors) && errors >= MinErrors)
                findings.Add(new DeviceFinding(DeviceProblem.PortErrors, line[..separator].Trim()));
        }

        var loginFailures = 0;

        foreach (var line in Lines(outputs[3]))
        {
            if (line.Contains("login failure", StringComparison.OrdinalIgnoreCase))
                loginFailures++;
            else if (line.Contains("looped packet", StringComparison.OrdinalIgnoreCase) ||
                     line.Contains("loop detected", StringComparison.OrdinalIgnoreCase) ||
                     line.Contains("own address as source", StringComparison.OrdinalIgnoreCase))
                findings.Add(new DeviceFinding(DeviceProblem.NetworkLoop,
                    Regex.Match(line, @"(\S+?):? (?:bridge port )?(?:received|loop)") is { Success: true } port
                        ? port.Groups[1].Value : null));
            else if (line.Contains("conflict", StringComparison.OrdinalIgnoreCase) &&
                     Regex.Match(line, @"\d+\.\d+\.\d+\.\d+") is { Success: true } ip)
                findings.Add(new DeviceFinding(DeviceProblem.DuplicateIPAddress, ip.Value, DeviceTaskId.ClearArpCache));
        }

        if (loginFailures >= 10)
            findings.Add(new DeviceFinding(DeviceProblem.LoginAttempts, $"{loginFailures}"));

        return findings;
    }

    private static List<DeviceFinding> AnalyzeLinux(IReadOnlyList<string> outputs)
    {
        var findings = new List<DeviceFinding>();

        // Filesystem     1024-blocks      Used Available Capacity Mounted on
        foreach (var columns in Lines(outputs[0]).Skip(1).Select(Columns).Where(x => x.Length >= 6))
            if (int.TryParse(columns[4].TrimEnd('%'), out var used) && used >= DiskFullPercent)
                findings.Add(new DeviceFinding(DeviceProblem.DiskFull, $"{columns[5]} ({used}%)", DeviceTaskId.FreeDiskSpace));

        // Mem:           total        used        free      shared  buff/cache   available
        var memory = Lines(outputs[1]).Select(Columns).FirstOrDefault(x => x[0] == "Mem:" && x.Length >= 7);

        if (memory != null && long.TryParse(memory[1], out var total) && long.TryParse(memory[6], out var available) &&
            total > 0 && available * 100 / total < LowMemoryPercent)
            findings.Add(new DeviceFinding(DeviceProblem.LowMemory, $"{100 - available * 100 / total}%"));

        var load = Lines(outputs[2]).ToList();

        // Average of 5 minutes, per processor
        if (load.Count == 2 && int.TryParse(load[0], out var processors) && processors > 0 &&
            double.TryParse(Columns(load[1])[1], CultureInfo.InvariantCulture, out var average) &&
            average / processors > 1.5)
            findings.Add(new DeviceFinding(DeviceProblem.HighCpu,
                $"{(average / processors * 100).ToString("0", CultureInfo.InvariantCulture)}%"));

        foreach (var line in Lines(outputs[3]).Where(x => x.Contains(".service")))
            findings.Add(new DeviceFinding(DeviceProblem.ServiceFailed,
                Columns(line).First(x => x.EndsWith(".service")), DeviceTaskId.RestartFailedServices));

        if (!outputs[4].Contains("default"))
            findings.Add(new DeviceFinding(DeviceProblem.NoDefaultGateway));

        return findings;
    }

    private static void AddCpu(List<DeviceFinding> findings, Match match)
    {
        var value = match.Groups.Cast<Group>().Skip(1).FirstOrDefault(x => x.Success)?.Value;

        if (int.TryParse(value, out var percent) && percent >= HighCpuPercent)
            findings.Add(new DeviceFinding(DeviceProblem.HighCpu, $"{percent}%"));
    }

    private static void AddLog(List<DeviceFinding> findings, string log)
    {
        foreach (Match match in DuplicateAddressRegex().Matches(log))
            findings.Add(new DeviceFinding(DeviceProblem.DuplicateIPAddress,
                (match.Groups[1].Success ? match.Groups[1] : match.Groups[2]).Value.TrimEnd(','),
                DeviceTaskId.ClearArpCache));

        foreach (Match match in LoopRegex().Matches(log))
            findings.Add(new DeviceFinding(DeviceProblem.NetworkLoop, match.Groups[1].Success
                ? $"{match.Groups[1].Value}, {match.Groups[2].Value}"
                : match.Groups[3].Value));

        foreach (Match match in DuplexMismatchRegex().Matches(log))
            findings.Add(new DeviceFinding(DeviceProblem.DuplexMismatch, match.Groups[1].Value));

        foreach (Match match in NativeVlanRegex().Matches(log))
            findings.Add(new DeviceFinding(DeviceProblem.NativeVlanMismatch, match.Groups[1].Value));
    }

    private static IEnumerable<string> Lines(string text)
    {
        return text.Split('\n').Select(x => x.TrimEnd()).Where(x => x.Trim().Length > 0);
    }

    private static string[] Columns(string line)
    {
        return line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
    }
}
