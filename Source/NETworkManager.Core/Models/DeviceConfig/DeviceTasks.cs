using System;
using System.Collections.Generic;
using System.Linq;

namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Creates the commands of the tasks for the platforms.
/// </summary>
public static class DeviceTasks
{
    private const DeviceTaskParameter Port = DeviceTaskParameter.Interface;

    /// <summary>
    ///     Tasks available for the device.
    /// </summary>
    public static IReadOnlyList<DeviceTaskId> GetTasks(DeviceFacts facts)
    {
        return facts.Platform switch
        {
            DevicePlatform.CiscoIOS => [.. Enum.GetValues<DeviceTaskId>().Except([DeviceTaskId.Wifi,
                DeviceTaskId.ClearDnsCache, DeviceTaskId.FreeDiskSpace, DeviceTaskId.RestartFailedServices])],
            DevicePlatform.Huawei => [.. Enum.GetValues<DeviceTaskId>().Except([DeviceTaskId.Wifi,
                DeviceTaskId.ClearDnsCache, DeviceTaskId.ClearDhcpConflicts, DeviceTaskId.FreeDiskSpace,
                DeviceTaskId.RestartFailedServices])],
            DevicePlatform.Aruba => [DeviceTaskId.SetHostname, DeviceTaskId.SecureAccess,
                DeviceTaskId.SetInterfaceAddress, DeviceTaskId.DefaultGateway, DeviceTaskId.StaticRoute,
                DeviceTaskId.DnsServers, DeviceTaskId.TimeServer, DeviceTaskId.CreateVlan, DeviceTaskId.AccessPort,
                DeviceTaskId.TrunkPort, DeviceTaskId.EnablePort, DeviceTaskId.DisablePort, DeviceTaskId.RestartPort,
                DeviceTaskId.ClearArpCache, DeviceTaskId.ClearMacTable, DeviceTaskId.RestartDevice],
            DevicePlatform.MikroTik => [.. new[] { DeviceTaskId.SetHostname, DeviceTaskId.SecureAccess,
                DeviceTaskId.SetInterfaceAddress, DeviceTaskId.DefaultGateway, DeviceTaskId.StaticRoute,
                DeviceTaskId.DhcpServer, DeviceTaskId.DnsServers, DeviceTaskId.TimeServer, DeviceTaskId.Wifi,
                DeviceTaskId.EnablePort, DeviceTaskId.DisablePort, DeviceTaskId.RestartPort,
                DeviceTaskId.ClearArpCache, DeviceTaskId.ClearDnsCache, DeviceTaskId.RestartDevice
            }.Where(x => x != DeviceTaskId.Wifi || facts.WirelessMenu != null)],
            DevicePlatform.Linux => [DeviceTaskId.SetHostname, DeviceTaskId.TimeServer, DeviceTaskId.ClearArpCache,
                DeviceTaskId.ClearDnsCache, DeviceTaskId.FreeDiskSpace, DeviceTaskId.RestartFailedServices,
                DeviceTaskId.RestartDevice],
            _ => []
        };
    }

    public static IReadOnlyList<DeviceTaskParameter> GetParameters(DeviceTaskId task, DevicePlatform platform)
    {
        return task switch
        {
            DeviceTaskId.SetHostname => [DeviceTaskParameter.Hostname],
            DeviceTaskId.SecureAccess => [DeviceTaskParameter.Username, DeviceTaskParameter.Password],
            DeviceTaskId.SetInterfaceAddress => [Port, DeviceTaskParameter.IPAddress, DeviceTaskParameter.SubnetMask],
            DeviceTaskId.DefaultGateway => [DeviceTaskParameter.Gateway],
            DeviceTaskId.StaticRoute => [DeviceTaskParameter.Network, DeviceTaskParameter.SubnetMask,
                DeviceTaskParameter.Gateway],
            DeviceTaskId.DhcpServer => platform == DevicePlatform.CiscoIOS
                ? DhcpParameters
                : [Port, .. DhcpParameters],
            DeviceTaskId.DnsServers => [DeviceTaskParameter.DnsServer, DeviceTaskParameter.SecondDnsServer],
            DeviceTaskId.TimeServer => platform == DevicePlatform.Linux ? [] : [DeviceTaskParameter.TimeServer],
            DeviceTaskId.Wifi => [DeviceTaskParameter.Ssid, DeviceTaskParameter.WifiPassword],
            DeviceTaskId.CreateVlan => [DeviceTaskParameter.VlanId, DeviceTaskParameter.VlanName],
            DeviceTaskId.AccessPort => [Port, DeviceTaskParameter.VlanId],
            DeviceTaskId.TrunkPort => [Port, DeviceTaskParameter.VlanList],
            DeviceTaskId.EnablePort or DeviceTaskId.DisablePort or DeviceTaskId.RestartPort => [Port],
            _ => []
        };
    }

    private static readonly DeviceTaskParameter[] DhcpParameters =
    [
        DeviceTaskParameter.Gateway, DeviceTaskParameter.SubnetMask, DeviceTaskParameter.RangeStart,
        DeviceTaskParameter.RangeEnd, DeviceTaskParameter.DnsServer
    ];

    /// <summary>
    ///     The connection to the device (or of its users) can be interrupted.
    /// </summary>
    public static bool MayInterruptConnection(DeviceTaskId task)
    {
        return task is DeviceTaskId.SetInterfaceAddress or DeviceTaskId.DefaultGateway or DeviceTaskId.SecureAccess
            or DeviceTaskId.AccessPort or DeviceTaskId.TrunkPort or DeviceTaskId.DisablePort
            or DeviceTaskId.RestartPort or DeviceTaskId.Wifi or DeviceTaskId.RestartDevice
            or DeviceTaskId.RestartFailedServices;
    }

    /// <summary>
    ///     The task changes the configuration: it is backed up before and saved afterwards.
    /// </summary>
    public static bool ChangesConfiguration(DeviceTaskId task)
    {
        return task < DeviceTaskId.RestartPort;
    }

    /// <summary>
    ///     Checks values that depend on each other. Each value alone is checked by <see cref="DeviceTaskParameters" />.
    /// </summary>
    public static bool AreValid(DeviceTaskId task, DevicePlatform platform,
        IReadOnlyDictionary<DeviceTaskParameter, string> values)
    {
        if (GetParameters(task, platform).Any(x => !DeviceTaskParameters.IsValid(x, values.GetValueOrDefault(x))))
            return false;

        switch (task)
        {
            case DeviceTaskId.DhcpServer:
            {
                var gateway = IPv4.Parse(values[DeviceTaskParameter.Gateway]);
                var mask = IPv4.Parse(values[DeviceTaskParameter.SubnetMask]);
                var start = IPv4.Parse(values[DeviceTaskParameter.RangeStart]);
                var end = IPv4.Parse(values[DeviceTaskParameter.RangeEnd]);
                var network = gateway & mask;

                // The gateway must not be assigned to a client
                return IPv4.PrefixLength(mask) is >= 8 and <= 30 && start <= end && start > network &&
                       end < (network | ~mask) && gateway != network && gateway != (network | ~mask) &&
                       (gateway < start || gateway > end);
            }
            case DeviceTaskId.SetInterfaceAddress:
            {
                var address = IPv4.Parse(values[DeviceTaskParameter.IPAddress]);
                var mask = IPv4.Parse(values[DeviceTaskParameter.SubnetMask]);

                return IPv4.PrefixLength(mask) > 30 || ((address & ~mask) != 0 && (address | mask) != uint.MaxValue);
            }
            case DeviceTaskId.StaticRoute:
                return (IPv4.Parse(values[DeviceTaskParameter.Network]) &
                        ~IPv4.Parse(values[DeviceTaskParameter.SubnetMask])) == 0;
            default:
                return true;
        }
    }

    /// <summary>
    ///     Commands of the task, without saving the configuration.
    /// </summary>
    public static IReadOnlyList<DeviceCommand> CreateCommands(DeviceTaskId task, DeviceFacts facts,
        IReadOnlyDictionary<DeviceTaskParameter, string> values)
    {
        if (!GetTasks(facts).Contains(task))
            throw new NotSupportedException($"{task} on {facts.Platform}");

        if (!AreValid(task, facts.Platform, values))
            throw new ArgumentException($"Invalid values for {task}.", nameof(values));

        var commands = facts.Platform switch
        {
            DevicePlatform.CiscoIOS => Cisco(task, x => values[x]),
            DevicePlatform.Huawei => Huawei(task, x => values[x]),
            DevicePlatform.Aruba => Aruba(task, x => values[x]),
            DevicePlatform.MikroTik => MikroTik(task, facts, x => values[x]),
            _ => Linux(task, facts, x => values[x])
        };

        if (values.TryGetValue(DeviceTaskParameter.SecondDnsServer, out var secondDnsServer) &&
            task == DeviceTaskId.DnsServers && !string.IsNullOrEmpty(secondDnsServer))
            commands = AddSecondDnsServer(commands, facts.Platform, secondDnsServer);

        // Passwords are not shown
        var secrets = values.Where(x => DeviceTaskParameters.IsSecret(x.Key) && !string.IsNullOrEmpty(x.Value))
            .Select(x => x.Value).ToList();

        return [.. commands.Select(x => x with
        {
            DisplayText = secrets.Aggregate(x.Text, (text, secret) => text.Replace(secret, "********"))
        })];
    }

    /// <summary>
    ///     Commands that leave the configuration mode.
    /// </summary>
    public static DeviceCommand GetLeaveCommand(DevicePlatform platform)
    {
        return platform switch
        {
            DevicePlatform.CiscoIOS or DevicePlatform.Aruba => new DeviceCommand("end") { IsOptional = true },
            DevicePlatform.Huawei => new DeviceCommand("return") { IsOptional = true },
            _ => null
        };
    }

    /// <summary>
    ///     Command that keeps the configuration after a restart, null if the device saves every change itself.
    /// </summary>
    public static DeviceCommand GetSaveCommand(DevicePlatform platform)
    {
        return platform switch
        {
            DevicePlatform.CiscoIOS or DevicePlatform.Aruba => new DeviceCommand("write memory") { Answer = string.Empty },
            DevicePlatform.Huawei => new DeviceCommand("save") { Answer = "y" },
            _ => null
        };
    }

    /// <summary>
    ///     Command that shows the whole configuration.
    /// </summary>
    public static DeviceCommand GetBackupCommand(DevicePlatform platform)
    {
        return new DeviceCommand(platform switch
        {
            DevicePlatform.Huawei => "display current-configuration",
            DevicePlatform.MikroTik => "/export",
            DevicePlatform.Linux => "hostname; ip address; ip route; cat /etc/resolv.conf /etc/hosts",
            _ => "show running-config"
        });
    }

    private static DeviceCommand Optional(string text)
    {
        return new DeviceCommand(text) { IsOptional = true };
    }

    private static List<DeviceCommand> Commands(params string[] commands)
    {
        return [.. commands.Select(x => new DeviceCommand(x))];
    }

    private static List<DeviceCommand> Cisco(DeviceTaskId task, Func<DeviceTaskParameter, string> value)
    {
        const string configure = "configure terminal";

        switch (task)
        {
            case DeviceTaskId.SetHostname:
                return Commands(configure, $"hostname {value(DeviceTaskParameter.Hostname)}");
            case DeviceTaskId.SecureAccess:
                return
                [
                    .. Commands(configure,
                        $"username {value(DeviceTaskParameter.Username)} privilege 15 secret {value(DeviceTaskParameter.Password)}"),
                    Optional("ip domain-name rede.local"),
                    // Keeps an existing key
                    new DeviceCommand("crypto key generate rsa modulus 2048") { Answer = "no", IsOptional = true },
                    .. Commands("ip ssh version 2", "line vty 0 4", "login local", "transport input ssh", "exit"),
                    Optional("line vty 5 15"), Optional("login local"), Optional("transport input ssh")
                ];
            case DeviceTaskId.SetInterfaceAddress:
                return Commands(configure, $"interface {value(Port)}",
                    $"ip address {value(DeviceTaskParameter.IPAddress)} {value(DeviceTaskParameter.SubnetMask)}",
                    "no shutdown");
            case DeviceTaskId.DefaultGateway:
                // The first one is used by switches without routing
                return
                [
                    new DeviceCommand(configure),
                    new DeviceCommand($"ip default-gateway {value(DeviceTaskParameter.Gateway)}"),
                    Optional($"ip route 0.0.0.0 0.0.0.0 {value(DeviceTaskParameter.Gateway)}")
                ];
            case DeviceTaskId.StaticRoute:
                return Commands(configure,
                    $"ip route {value(DeviceTaskParameter.Network)} {value(DeviceTaskParameter.SubnetMask)} {value(DeviceTaskParameter.Gateway)}");
            case DeviceTaskId.DhcpServer:
            {
                var gateway = IPv4.Parse(value(DeviceTaskParameter.Gateway));
                var mask = IPv4.Parse(value(DeviceTaskParameter.SubnetMask));
                var network = IPv4.ToString(gateway & mask);

                return Commands([
                    configure,
                    .. IPv4.GetExcluded(gateway, mask, IPv4.Parse(value(DeviceTaskParameter.RangeStart)),
                            IPv4.Parse(value(DeviceTaskParameter.RangeEnd)))
                        .Select(x => $"ip dhcp excluded-address {IPv4.ToString(x.First)} {IPv4.ToString(x.Last)}"),
                    $"ip dhcp pool LAN_{network}", $"network {network} {IPv4.ToString(mask)}",
                    $"default-router {IPv4.ToString(gateway)}", $"dns-server {value(DeviceTaskParameter.DnsServer)}"
                ]);
            }
            case DeviceTaskId.DnsServers:
                return Commands(configure, $"ip name-server {value(DeviceTaskParameter.DnsServer)}");
            case DeviceTaskId.TimeServer:
                return Commands(configure, $"ntp server {value(DeviceTaskParameter.TimeServer)}");
            case DeviceTaskId.CreateVlan:
                return Commands(configure, $"vlan {value(DeviceTaskParameter.VlanId)}",
                    $"name {value(DeviceTaskParameter.VlanName)}");
            case DeviceTaskId.AccessPort:
                return Commands(configure, $"interface {value(Port)}", "switchport mode access",
                    $"switchport access vlan {value(DeviceTaskParameter.VlanId)}", "no shutdown");
            case DeviceTaskId.TrunkPort:
                return
                [
                    .. Commands(configure, $"interface {value(Port)}"),
                    // Only switches that also support ISL
                    Optional("switchport trunk encapsulation dot1q"),
                    .. Commands("switchport mode trunk",
                        $"switchport trunk allowed vlan {VlanList(value, "-", ",")}", "no shutdown")
                ];
            case DeviceTaskId.EnablePort:
                return Commands(configure, $"interface {value(Port)}", "no shutdown");
            case DeviceTaskId.DisablePort:
                return Commands(configure, $"interface {value(Port)}", "shutdown");
            case DeviceTaskId.RestartPort:
                return Commands(configure, $"interface {value(Port)}", "shutdown", "no shutdown");
            case DeviceTaskId.ClearArpCache:
                return Commands("clear arp-cache");
            case DeviceTaskId.ClearMacTable:
                return Commands("clear mac address-table dynamic");
            case DeviceTaskId.ClearDhcpConflicts:
                return Commands("clear ip dhcp conflict *");
            case DeviceTaskId.RestartDevice:
                return
                [
                    new DeviceCommand("write memory") { Answer = string.Empty },
                    new DeviceCommand("reload") { Answer = string.Empty, ClosesConnection = true }
                ];
            default:
                throw new NotSupportedException(task.ToString());
        }
    }

    private static List<DeviceCommand> Huawei(DeviceTaskId task, Func<DeviceTaskParameter, string> value)
    {
        const string configure = "system-view";

        switch (task)
        {
            case DeviceTaskId.SetHostname:
                return Commands(configure, $"sysname {value(DeviceTaskParameter.Hostname)}");
            case DeviceTaskId.SecureAccess:
            {
                var username = value(DeviceTaskParameter.Username);

                return
                [
                    .. Commands(configure, "aaa",
                        $"local-user {username} password irreversible-cipher {value(DeviceTaskParameter.Password)}",
                        $"local-user {username} privilege level 15",
                        $"local-user {username} service-type ssh terminal", "quit"),
                    // Keeps an existing key
                    new DeviceCommand("rsa local-key-pair create") { Answer = "n", IsOptional = true },
                    .. Commands("stelnet server enable", $"ssh user {username} authentication-type password",
                        $"ssh user {username} service-type stelnet", "user-interface vty 0 4",
                        "authentication-mode aaa", "protocol inbound ssh")
                ];
            }
            case DeviceTaskId.SetInterfaceAddress:
                return
                [
                    .. Commands(configure, $"interface {value(Port)}",
                        $"ip address {value(DeviceTaskParameter.IPAddress)} {value(DeviceTaskParameter.SubnetMask)}"),
                    Optional("undo shutdown")
                ];
            case DeviceTaskId.DefaultGateway:
                return Commands(configure, $"ip route-static 0.0.0.0 0.0.0.0 {value(DeviceTaskParameter.Gateway)}");
            case DeviceTaskId.StaticRoute:
                return Commands(configure,
                    $"ip route-static {value(DeviceTaskParameter.Network)} {value(DeviceTaskParameter.SubnetMask)} {value(DeviceTaskParameter.Gateway)}");
            case DeviceTaskId.DhcpServer:
            {
                var gateway = IPv4.Parse(value(DeviceTaskParameter.Gateway));
                var mask = IPv4.Parse(value(DeviceTaskParameter.SubnetMask));
                var network = IPv4.ToString(gateway & mask);

                return Commands([
                    configure, "dhcp enable", $"ip pool LAN_{network.Replace('.', '_')}",
                    $"network {network} mask {IPv4.ToString(mask)}", $"gateway-list {IPv4.ToString(gateway)}",
                    // The gateway itself can't be excluded
                    .. IPv4.GetExcluded(gateway, mask, IPv4.Parse(value(DeviceTaskParameter.RangeStart)),
                            IPv4.Parse(value(DeviceTaskParameter.RangeEnd)))
                        .Select(x => $"excluded-ip-address {IPv4.ToString(x.First)} {IPv4.ToString(x.Last)}"),
                    $"dns-list {value(DeviceTaskParameter.DnsServer)}", "quit", $"interface {value(Port)}",
                    "dhcp select global"
                ]);
            }
            case DeviceTaskId.DnsServers:
                return Commands(configure, "dns resolve", $"dns server {value(DeviceTaskParameter.DnsServer)}");
            case DeviceTaskId.TimeServer:
                return Commands(configure, $"ntp-service unicast-server {value(DeviceTaskParameter.TimeServer)}");
            case DeviceTaskId.CreateVlan:
                return Commands(configure, $"vlan {value(DeviceTaskParameter.VlanId)}",
                    $"description {value(DeviceTaskParameter.VlanName)}");
            case DeviceTaskId.AccessPort:
                return
                [
                    .. Commands(configure, $"interface {value(Port)}", "port link-type access",
                        $"port default vlan {value(DeviceTaskParameter.VlanId)}"),
                    Optional("undo shutdown")
                ];
            case DeviceTaskId.TrunkPort:
                return
                [
                    .. Commands(configure, $"interface {value(Port)}", "port link-type trunk",
                        $"port trunk allow-pass vlan {VlanList(value, " to ", " ")}"),
                    Optional("undo shutdown")
                ];
            case DeviceTaskId.EnablePort:
                return [.. Commands(configure, $"interface {value(Port)}"), Optional("undo shutdown")];
            case DeviceTaskId.DisablePort:
                return Commands(configure, $"interface {value(Port)}", "shutdown");
            case DeviceTaskId.RestartPort:
                return Commands(configure, $"interface {value(Port)}", "shutdown", "undo shutdown");
            case DeviceTaskId.ClearArpCache:
                return [new DeviceCommand("reset arp dynamic") { Answer = "y" }];
            case DeviceTaskId.ClearMacTable:
                return Commands(configure, "undo mac-address dynamic");
            case DeviceTaskId.RestartDevice:
                return
                [
                    new DeviceCommand("save") { Answer = "y" },
                    new DeviceCommand("reboot") { Answer = "y", ClosesConnection = true }
                ];
            default:
                throw new NotSupportedException(task.ToString());
        }
    }

    private static List<DeviceCommand> Aruba(DeviceTaskId task, Func<DeviceTaskParameter, string> value)
    {
        const string configure = "configure terminal";

        switch (task)
        {
            case DeviceTaskId.SetHostname:
                return Commands(configure, $"hostname \"{value(DeviceTaskParameter.Hostname)}\"");
            case DeviceTaskId.SecureAccess:
                return
                [
                    .. Commands(configure,
                        $"password manager user-name {value(DeviceTaskParameter.Username)} plaintext {value(DeviceTaskParameter.Password)}"),
                    new DeviceCommand("crypto key generate ssh") { Answer = "n", IsOptional = true },
                    new DeviceCommand("ip ssh")
                ];
            case DeviceTaskId.SetInterfaceAddress:
                return Commands(configure, $"interface {value(Port)}",
                    $"ip address {value(DeviceTaskParameter.IPAddress)} {value(DeviceTaskParameter.SubnetMask)}");
            case DeviceTaskId.DefaultGateway:
                return Commands(configure, $"ip default-gateway {value(DeviceTaskParameter.Gateway)}");
            case DeviceTaskId.StaticRoute:
                return Commands(configure,
                    $"ip route {value(DeviceTaskParameter.Network)} {value(DeviceTaskParameter.SubnetMask)} {value(DeviceTaskParameter.Gateway)}");
            case DeviceTaskId.DnsServers:
                return Commands(configure, $"ip dns server-address priority 1 {value(DeviceTaskParameter.DnsServer)}");
            case DeviceTaskId.TimeServer:
                return Commands(configure, "timesync sntp", "sntp unicast",
                    $"sntp server priority 1 {value(DeviceTaskParameter.TimeServer)}");
            case DeviceTaskId.CreateVlan:
                return Commands(configure, $"vlan {value(DeviceTaskParameter.VlanId)}",
                    $"name \"{value(DeviceTaskParameter.VlanName)}\"");
            case DeviceTaskId.AccessPort:
                return Commands(configure, $"vlan {value(DeviceTaskParameter.VlanId)}", $"untagged {value(Port)}");
            case DeviceTaskId.TrunkPort:
                return Commands([
                    configure,
                    .. DeviceTaskParameters.ParseVlanList(value(DeviceTaskParameter.VlanList))
                        .SelectMany(x => Enumerable.Range(x.First, x.Last - x.First + 1)).Distinct()
                        .Select(x => $"vlan {x} tagged {value(Port)}")
                ]);
            case DeviceTaskId.EnablePort:
                return Commands(configure, $"interface {value(Port)}", "enable");
            case DeviceTaskId.DisablePort:
                return Commands(configure, $"interface {value(Port)}", "disable");
            case DeviceTaskId.RestartPort:
                return Commands(configure, $"interface {value(Port)}", "disable", "enable");
            case DeviceTaskId.ClearArpCache:
                return Commands("clear arp");
            case DeviceTaskId.ClearMacTable:
                return Commands("clear mac-address");
            case DeviceTaskId.RestartDevice:
                return
                [
                    new DeviceCommand("write memory") { Answer = string.Empty },
                    new DeviceCommand("reload") { Answer = "y", ClosesConnection = true }
                ];
            default:
                throw new NotSupportedException(task.ToString());
        }
    }

    private static List<DeviceCommand> MikroTik(DeviceTaskId task, DeviceFacts facts,
        Func<DeviceTaskParameter, string> value)
    {
        switch (task)
        {
            case DeviceTaskId.SetHostname:
                return Commands($"/system identity set name=\"{value(DeviceTaskParameter.Hostname)}\"");
            case DeviceTaskId.SecureAccess:
                return Commands(
                    $"/user add name=\"{value(DeviceTaskParameter.Username)}\" password=\"{value(DeviceTaskParameter.Password)}\" group=full",
                    "/ip service enable ssh", "/ip service disable telnet");
            case DeviceTaskId.SetInterfaceAddress:
                return Commands(
                    $"/ip address add address={value(DeviceTaskParameter.IPAddress)}/{Prefix(value)} interface=\"{value(Port)}\"");
            case DeviceTaskId.DefaultGateway:
                return Commands($"/ip route add dst-address=0.0.0.0/0 gateway={value(DeviceTaskParameter.Gateway)}");
            case DeviceTaskId.StaticRoute:
                return Commands(
                    $"/ip route add dst-address={value(DeviceTaskParameter.Network)}/{Prefix(value)} gateway={value(DeviceTaskParameter.Gateway)}");
            case DeviceTaskId.DhcpServer:
            {
                var gateway = IPv4.Parse(value(DeviceTaskParameter.Gateway));
                var network = IPv4.ToString(gateway & IPv4.Parse(value(DeviceTaskParameter.SubnetMask)));

                return Commands(
                    $"/ip pool add name=\"LAN_{network}\" ranges={value(DeviceTaskParameter.RangeStart)}-{value(DeviceTaskParameter.RangeEnd)}",
                    $"/ip dhcp-server network add address={network}/{Prefix(value)} gateway={IPv4.ToString(gateway)} dns-server={value(DeviceTaskParameter.DnsServer)}",
                    $"/ip dhcp-server add name=\"LAN_{network}\" interface=\"{value(Port)}\" address-pool=\"LAN_{network}\" disabled=no");
            }
            case DeviceTaskId.DnsServers:
                return Commands($"/ip dns set servers={value(DeviceTaskParameter.DnsServer)}");
            case DeviceTaskId.TimeServer:
                // RouterOS 7 and 6
                return Commands(
                    $":do {{ [[:parse \"/system ntp client servers add address={value(DeviceTaskParameter.TimeServer)}\"]]; /system ntp client set enabled=yes }} on-error={{ [[:parse \"/system ntp client set enabled=yes server-dns-names={value(DeviceTaskParameter.TimeServer)}\"]] }}");
            case DeviceTaskId.Wifi:
            {
                var ssid = value(DeviceTaskParameter.Ssid);
                var password = value(DeviceTaskParameter.WifiPassword);

                return facts.WirelessMenu == "wifi"
                    ? Commands(
                        $"/interface wifi set [find default-name~\"wifi\"] configuration.ssid=\"{ssid}\" security.authentication-types=wpa2-psk,wpa3-psk security.passphrase=\"{password}\" disabled=no")
                    : Commands(
                        $"/interface wireless security-profiles set [find default=yes] mode=dynamic-keys authentication-types=wpa2-psk unicast-ciphers=aes-ccm group-ciphers=aes-ccm wpa2-pre-shared-key=\"{password}\"",
                        $"/interface wireless set [find default-name~\"wlan\"] ssid=\"{ssid}\" security-profile=default disabled=no");
            }
            case DeviceTaskId.EnablePort:
                return Commands($"/interface enable \"{value(Port)}\"");
            case DeviceTaskId.DisablePort:
                return Commands($"/interface disable \"{value(Port)}\"");
            case DeviceTaskId.RestartPort:
                // One command: it is completed even if this port carries the connection
                return Commands(
                    $"/interface disable \"{value(Port)}\"; :delay 2s; /interface enable \"{value(Port)}\"");
            case DeviceTaskId.ClearArpCache:
                return Commands("/ip arp remove [find dynamic=yes]");
            case DeviceTaskId.ClearDnsCache:
                return Commands("/ip dns cache flush");
            case DeviceTaskId.RestartDevice:
                return [new DeviceCommand(":execute {/system reboot}") { Answer = "y", ClosesConnection = true }];
            default:
                throw new NotSupportedException(task.ToString());
        }
    }

    private static List<DeviceCommand> Linux(DeviceTaskId task, DeviceFacts facts,
        Func<DeviceTaskParameter, string> value)
    {
        var sudo = facts.IsRoot ? string.Empty : "sudo -n ";

        return task switch
        {
            DeviceTaskId.SetHostname => Commands(
                $"{sudo}hostnamectl set-hostname {value(DeviceTaskParameter.Hostname)}"),
            DeviceTaskId.TimeServer => Commands($"{sudo}timedatectl set-ntp true"),
            DeviceTaskId.ClearArpCache => Commands($"{sudo}ip neigh flush all"),
            DeviceTaskId.ClearDnsCache => Commands(
                $"{sudo}resolvectl flush-caches || {sudo}systemd-resolve --flush-caches"),
            // Old logs and downloaded packages only
            DeviceTaskId.FreeDiskSpace =>
            [
                new DeviceCommand($"{sudo}journalctl --vacuum-time=7d"),
                Optional($"if command -v apt-get >/dev/null; then {sudo}apt-get clean; elif command -v dnf >/dev/null; then {sudo}dnf clean packages; elif command -v yum >/dev/null; then {sudo}yum clean packages; fi")
            ],
            DeviceTaskId.RestartFailedServices => Commands(
                $"systemctl list-units --type=service --state=failed --no-legend --plain | awk '{{print $1}}' | xargs -r {sudo}systemctl restart"),
            DeviceTaskId.RestartDevice => [new DeviceCommand($"{sudo}systemctl reboot") { ClosesConnection = true }],
            _ => throw new NotSupportedException(task.ToString())
        };
    }

    private static List<DeviceCommand> AddSecondDnsServer(List<DeviceCommand> commands, DevicePlatform platform,
        string server)
    {
        return platform switch
        {
            DevicePlatform.CiscoIOS => [.. commands, new DeviceCommand($"ip name-server {server}")],
            DevicePlatform.Huawei => [.. commands, new DeviceCommand($"dns server {server}")],
            DevicePlatform.Aruba => [.. commands, new DeviceCommand($"ip dns server-address priority 2 {server}")],
            _ => [new DeviceCommand($"{commands[0].Text},{server}")]
        };
    }

    private static int Prefix(Func<DeviceTaskParameter, string> value)
    {
        return IPv4.PrefixLength(IPv4.Parse(value(DeviceTaskParameter.SubnetMask)));
    }

    private static string VlanList(Func<DeviceTaskParameter, string> value, string to, string separator)
    {
        return string.Join(separator, DeviceTaskParameters.ParseVlanList(value(DeviceTaskParameter.VlanList))
            .Select(x => x.First == x.Last ? $"{x.First}" : $"{x.First}{to}{x.Last}"));
    }
}
