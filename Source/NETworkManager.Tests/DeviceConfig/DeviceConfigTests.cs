using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using NETworkManager.Models.DeviceConfig;
using Xunit;
using P = NETworkManager.Models.DeviceConfig.DeviceTaskParameter;

namespace NETworkManager.Tests.DeviceConfig;

public class DeviceConfigTests
{
    private static readonly CancellationToken Token = CancellationToken.None;

    /// <summary>
    ///     Command line of a device: echo, prompt, paged output, questions.
    /// </summary>
    private sealed class FakeDevice(string greeting, string prompt, Func<FakeDevice, string, string> run) : IDeviceChannel
    {
        private readonly StringBuilder _output = new(greeting);
        private string _pending = string.Empty;

        public string Prompt { get; set; } = prompt;
        public List<string> Received { get; } = [];

        public void Write(string text)
        {
            if (text == " ")
            {
                _output.Append("\r        \r" + _pending + "\r\n" + Prompt);
                return;
            }

            var command = text.TrimEnd('\r');
            Received.Add(command);

            var answer = run(this, command);

            if (answer.Contains("<PAGE>"))
            {
                _pending = answer.Split("<PAGE>")[1];
                _output.Append(command + "\r\n" + answer.Split("<PAGE>")[0] + " --More-- ");
            }
            else
            {
                // Password prompts have no echo of the input and no prompt
                _output.Append(command + "\r\n" + answer + (answer.EndsWith(": ") || answer.EndsWith("]") ? "" : "\r\n" + Prompt));
            }
        }

        public string Read()
        {
            var text = _output.ToString();
            _output.Clear();
            return text;
        }

        public void Dispose()
        {
        }
    }

    private static FakeDevice CreateCisco()
    {
        return new FakeDevice("\r\nUser Access Verification\r\n\r\nUsername: ", "SW-01>", (device, command) =>
        {
            switch (command)
            {
                case "admin":
                    return "Password: ";
                case "segredo":
                    return "";
                case "enable":
                    return "Password: ";
                case "enable-segredo":
                    device.Prompt = "SW-01#";
                    return "";
                case "show version":
                    return "Cisco IOS Software, C2960X Software, Version 15.2(7)E\r\n<PAGE>uptime is 3 weeks";
                case "show running-config":
                    return "hostname SW-01\r\n<PAGE>end";
                case "configure terminal":
                    device.Prompt = "SW-01(config)#";
                    return "Enter configuration commands, one per line.  End with CNTL/Z.";
                case "end":
                    device.Prompt = "SW-01#";
                    return "";
                case "switchport trunk encapsulation dot1q":
                case "vlan 999":
                    return "           ^\r\n% Invalid input detected at '^' marker.";
                case "reload":
                    return "Proceed with reload? [confirm]";
                default:
                    return "";
            }
        });
    }

    private static DeviceSession Connect(FakeDevice device)
    {
        return DeviceSession.Connect(device, "admin", "segredo", "enable-segredo", Token, TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void Cisco_LoginEnablePagedOutput()
    {
        using var session = Connect(CreateCisco());

        Assert.Equal(DevicePlatform.CiscoIOS, session.Facts.Platform);
        Assert.Contains("C2960X", session.Facts.Version);

        var configuration = session.GetConfiguration(Token);
        Assert.Contains("hostname SW-01", configuration);
        Assert.Contains("end", configuration);
        Assert.DoesNotContain("More", configuration);
    }

    [Fact]
    public void Cisco_TrunkPort_IgnoresOptionalCommand_AndSaves()
    {
        var device = CreateCisco();
        using var session = Connect(device);

        session.Run(DeviceTaskId.TrunkPort, DeviceTasks.CreateCommands(DeviceTaskId.TrunkPort, session.Facts,
            new Dictionary<P, string> { [P.Interface] = "Gi0/1", [P.VlanList] = "10, 20-22" }), Token);

        Assert.Contains("switchport trunk allowed vlan 10,20-22", device.Received);
        Assert.Equal(["end", "write memory"], device.Received[^2..]);
    }

    [Fact]
    public void Cisco_RejectedCommand_StopsAndIsNotSaved()
    {
        var device = CreateCisco();
        using var session = Connect(device);

        var exception = Assert.Throws<DeviceConfigException>(() => session.Run(DeviceTaskId.CreateVlan,
            DeviceTasks.CreateCommands(DeviceTaskId.CreateVlan, session.Facts,
                new Dictionary<P, string> { [P.VlanId] = "999", [P.VlanName] = "Teste" }), Token));

        Assert.Equal(DeviceConfigError.CommandRejected, exception.Error);
        Assert.DoesNotContain("name Teste", device.Received);
        Assert.DoesNotContain("write memory", device.Received);
        Assert.Equal("end", device.Received[^1]);
    }

    [Fact]
    public void WrongPassword_IsReported()
    {
        var device = new FakeDevice("Username: ", "SW>", (_, command) => command == "admin" ? "Password: "
            : "% Login invalid\r\n\r\nUsername: ");

        Assert.Equal(DeviceConfigError.LoginFailed,
            Assert.Throws<DeviceConfigException>(() => Connect(device)).Error);
    }

    [Fact]
    public void Huawei_IsRecognized_AndSaveIsConfirmed()
    {
        var device = new FakeDevice("\r\nInfo: The max number of VTY users is 10.\r\n<SW-HW>", "<SW-HW>", (device, command) =>
        {
            device.Prompt = command switch { "system-view" => "[SW-HW]", "return" => "<SW-HW>", _ => device.Prompt };

            return command switch
            {
                "display version" => "Huawei Versatile Routing Platform Software\r\nVRP (R) software, Version 5.170",
                "save" => "The current configuration will be written to the device.\r\nAre you sure to continue?[Y/N]",
                "y" => "Save the configuration successfully.",
                _ => ""
            };
        });

        using var session = Connect(device);
        Assert.Equal(DevicePlatform.Huawei, session.Facts.Platform);

        session.Run(DeviceTaskId.CreateVlan, DeviceTasks.CreateCommands(DeviceTaskId.CreateVlan, session.Facts,
            new Dictionary<P, string> { [P.VlanId] = "20", [P.VlanName] = "Voz" }), Token);

        Assert.Equal(["system-view", "vlan 20", "description Voz", "return", "save", "y"], device.Received[^6..]);
    }

    [Fact]
    public void DhcpServer_ExcludesAddressesOutsideOfTheRange()
    {
        var values = new Dictionary<P, string>
        {
            [P.Interface] = "Vlanif10", [P.Gateway] = "192.168.10.1", [P.SubnetMask] = "255.255.255.0",
            [P.RangeStart] = "192.168.10.100", [P.RangeEnd] = "192.168.10.200", [P.DnsServer] = "192.168.10.1"
        };

        var cisco = Texts(DevicePlatform.CiscoIOS);
        Assert.Contains("ip dhcp excluded-address 192.168.10.2 192.168.10.99", cisco);
        Assert.Contains("ip dhcp excluded-address 192.168.10.201 192.168.10.254", cisco);
        Assert.Contains("network 192.168.10.0 255.255.255.0", cisco);

        Assert.Contains("excluded-ip-address 192.168.10.2 192.168.10.99", Texts(DevicePlatform.Huawei));
        Assert.Contains("/ip pool add name=\"LAN_192.168.10.0\" ranges=192.168.10.100-192.168.10.200",
            Texts(DevicePlatform.MikroTik));

        values[P.RangeStart] = "192.168.10.1";
        Assert.False(DeviceTasks.AreValid(DeviceTaskId.DhcpServer, DevicePlatform.CiscoIOS, values));

        List<string> Texts(DevicePlatform platform) => [.. DeviceTasks.CreateCommands(DeviceTaskId.DhcpServer,
            new DeviceFacts(platform), values).Select(x => x.Text)];
    }

    [Theory]
    [InlineData(P.Hostname, "SW 01", false)]
    [InlineData(P.Hostname, "SW-01\nreload", false)]
    [InlineData(P.Interface, "GigabitEthernet0/0/1", true)]
    [InlineData(P.Interface, "ether1\" ; /system reset", false)]
    [InlineData(P.VlanId, "4095", false)]
    [InlineData(P.VlanList, "10,20-30", true)]
    [InlineData(P.VlanList, "30-20", false)]
    [InlineData(P.SubnetMask, "255.255.0.255", false)]
    [InlineData(P.IPAddress, "10.1", false)]
    [InlineData(P.Password, "abc?12345", false)]
    [InlineData(P.Password, "Forte#2026", true)]
    public void Parameters_AreChecked(P parameter, string value, bool valid)
    {
        Assert.Equal(valid, DeviceTaskParameters.IsValid(parameter, value));
    }

    [Fact]
    public void EveryTask_CreatesCommands_WithoutShowingPasswords()
    {
        foreach (var platform in Enum.GetValues<DevicePlatform>())
        {
            var facts = new DeviceFacts(platform, null, "wifi", false);

            foreach (var task in DeviceTasks.GetTasks(facts))
            {
                var values = DeviceTasks.GetParameters(task, platform).ToDictionary(x => x, x => x switch
                {
                    P.Hostname or P.VlanName or P.Username or P.Ssid => "Teste",
                    P.Interface => "1",
                    P.VlanId => "10",
                    P.VlanList => "10,20",
                    P.SubnetMask => "255.255.255.0",
                    P.Network => "10.0.0.0",
                    P.RangeStart => "10.0.0.10",
                    P.RangeEnd => "10.0.0.20",
                    P.Password or P.WifiPassword => "Segredo#2026",
                    _ => "10.0.0.1"
                });

                var commands = DeviceTasks.CreateCommands(task, facts, values);

                Assert.NotEmpty(commands);
                Assert.DoesNotContain(commands, x => x.DisplayText.Contains("Segredo"));
            }
        }
    }

    [Fact]
    public void Diagnosis_Cisco()
    {
        var findings = DeviceDiagnosis.Analyze(DevicePlatform.CiscoIOS,
        [
            "Port      Name               Status       Reason               Err-disabled Vlans\nGi0/7                        err-disabled bpduguard",
            "GigabitEthernet0/1 is up, line protocol is up (connected)\n  Half-duplex, 100Mb/s\n     5210 input errors, 5200 CRC, 0 frame\nGigabitEthernet0/2 is up, line protocol is up (connected)\n  Full-duplex, 1000Mb/s\n     3 input errors, 1 CRC, 0 frame",
            "CPU utilization for five seconds: 95%/10%; one minute: 91%; five minutes: 60%",
            "%IP-4-DUPADDR: Duplicate address 10.0.0.1 on Vlan1, sourced by 0011.2233.4455\n%SW_MATM-4-MACFLAP_NOTIF: Host 0011.2233.4455 in vlan 1 is flapping between port Gi0/3 and port Gi0/4",
            "", "% Network not in table", "ip default-gateway 10.0.0.254"
        ]);

        Assert.Equal(
        [
            new DeviceFinding(DeviceProblem.PortErrorDisabled, "Gi0/7", DeviceTaskId.RestartPort),
            new DeviceFinding(DeviceProblem.PortErrors, "GigabitEthernet0/1"),
            new DeviceFinding(DeviceProblem.HalfDuplex, "GigabitEthernet0/1"),
            new DeviceFinding(DeviceProblem.HighCpu, "91%"),
            new DeviceFinding(DeviceProblem.DuplicateIPAddress, "10.0.0.1", DeviceTaskId.ClearArpCache),
            new DeviceFinding(DeviceProblem.NetworkLoop, "Gi0/3, Gi0/4")
        ], findings);
    }

    [Fact]
    public void Diagnosis_Linux()
    {
        var findings = DeviceDiagnosis.Analyze(DevicePlatform.Linux,
        [
            "Filesystem 1024-blocks Used Available Capacity Mounted on\n/dev/sda1 100 95 5 95% /\n/dev/sdb1 100 20 80 20% /dados",
            "        total used free shared buff/cache available\nMem: 4000 3900 50 10 50 100\nSwap: 0 0 0",
            "2\n0.10 0.20 0.30 1/200 1234",
            "nginx.service loaded failed failed A high performance web server",
            "default via 10.0.0.1 dev eth0"
        ]);

        Assert.Equal([DeviceProblem.DiskFull, DeviceProblem.LowMemory, DeviceProblem.ServiceFailed],
            findings.Select(x => x.Problem));
        Assert.Equal("/ (95%)", findings[0].Subject);
    }
}
