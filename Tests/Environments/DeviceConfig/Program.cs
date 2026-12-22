using System;
using System.Linq;
using NETworkManager.Models.DeviceConfig;
using P = NETworkManager.Models.DeviceConfig.DeviceTaskParameter;
using T = NETworkManager.Models.DeviceConfig.DeviceTaskId;

// host port username platform - the password is in the environment variable DEVICE_PASSWORD
var password = Environment.GetEnvironmentVariable("DEVICE_PASSWORD") ?? "";
var port = int.Parse(args[1]);
var expected = Enum.Parse<DevicePlatform>(args[3]);
var failed = 0;

using (var session = DeviceSession.ConnectSsh(args[0], port, args[2], password, null, null, default))
{
    Console.WriteLine($"{session.Facts}, {session.Fingerprint}");
    Check("platform", session.Facts.Platform == expected);

    var interfaces = session.GetInterfaces(default);
    interfaces.ForEach(Console.WriteLine);
    Check("interfaces", interfaces.Count > 0);

    session.Diagnose(default).ForEach(Console.WriteLine);

    foreach (var task in DeviceTasks.GetTasks(session.Facts).Where(x => x is not (T.RestartDevice or T.DefaultGateway)))
    {
        var values = DeviceTasks.GetParameters(task, expected).ToDictionary(x => x, x => x switch
        {
            P.Hostname => "TESTE-01",
            P.Interface => "ether2",
            P.IPAddress or P.Gateway when task != T.StaticRoute => "192.168.50.1",
            P.Gateway => "192.168.50.254",
            P.SubnetMask => "255.255.255.0",
            P.Network => "10.20.30.0",
            P.RangeStart => "192.168.50.100",
            P.RangeEnd => "192.168.50.199",
            P.DnsServer => "1.1.1.1",
            P.SecondDnsServer => "9.9.9.9",
            P.TimeServer => "pool.ntp.org",
            P.Username => "gestor",
            P.Ssid => "Rede Teste",
            _ => "Segredo#2026"
        });

        try
        {
            Console.WriteLine(session.Run(task, DeviceTasks.CreateCommands(task, session.Facts, values), default));
            Check($"{task}", true);
        }
        catch (DeviceConfigException ex)
        {
            Console.WriteLine(ex.Message);
            Check($"{task}", false);
        }
    }

    var configuration = session.GetConfiguration(default);
    Console.WriteLine(configuration);
    Check("configuration", configuration.Contains("TESTE-01"));

    if (expected == DevicePlatform.MikroTik)
        foreach (var text in new[] { "192.168.50.1/24", "10.20.30.0/24", "192.168.50.100-192.168.50.199", "1.1.1.1,9.9.9.9", "pool.ntp.org" })
            Check(text, configuration.Contains(text));

    try
    {
        session.Run(T.SetHostname, [new DeviceCommand("/isto-nao-existe")], default);
        Check("rejected command", false);
    }
    catch (DeviceConfigException ex)
    {
        Check($"rejected command ({ex.Message})", ex.Error == DeviceConfigError.CommandRejected);
    }
}

// The default user of RouterOS has no password and accepts every one
CheckError("wrong password", DeviceConfigError.LoginFailed, () => DeviceSession.ConnectSsh(args[0], port, expected == DevicePlatform.MikroTik ? "gestor" : args[2], "errada-123", null, null, default));
CheckError("changed key", DeviceConfigError.HostKeyChanged, () => DeviceSession.ConnectSsh(args[0], port, args[2], password, null, "outra", default));

return failed;

void Check(string name, bool ok)
{
    Console.WriteLine($"{(ok ? "OK" : "FALHOU")}  {name}");
    failed += ok ? 0 : 1;
}

void CheckError(string name, DeviceConfigError error, Action action)
{
    try
    {
        action();
        Check(name, false);
    }
    catch (DeviceConfigException ex)
    {
        Check($"{name} ({ex.Message})", ex.Error == error);
    }
}
