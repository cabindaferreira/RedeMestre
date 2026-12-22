using System;
using System.Linq;
using NETworkManager.Models.Diagnosis;
using NETworkManager.Models.Inventory;
using Xunit;

namespace NETworkManager.Tests.Diagnosis;

public class LocalDiagnosisTests
{
    private static readonly LocalNetworkState Working = new()
    {
        HasAdapter = true, IsConnected = true, AdapterName = "Ethernet", IPAddress = "192.168.1.20",
        IsDhcpEnabled = true, Gateway = "192.168.1.1", GatewayMACAddresses = ["001122334401"], GatewayPings = 10,
        GatewayAnswers = 10, IsInternetReachable = true, IsDnsWorking = true
    };

    [Fact]
    public void WorkingNetwork_HasNoProblem()
    {
        Assert.Empty(LocalDiagnosis.Analyze(Working));
        // Router that blocks pings
        Assert.Empty(LocalDiagnosis.Analyze(Working with { GatewayAnswers = 0 }));
    }

    [Fact]
    public void OnlyTheCause_IsReported()
    {
        var broken = Working with { IsInternetReachable = false, IsDnsWorking = false };

        Check(LocalProblem.CableDisconnected, broken with { IsConnected = false }, null);
        Check(LocalProblem.NoAddressFromDhcp, broken with { IsLinkLocal = true, Gateway = null }, LocalFix.RenewAddress);
        Check(LocalProblem.DuplicateIPAddress, broken with { IsDuplicate = true }, LocalFix.RenewAddress);
        Check(LocalProblem.NoGateway, broken with { Gateway = null, IsDhcpEnabled = false }, null);
        Check(LocalProblem.GatewayNotReachable, broken with { GatewayAnswers = 0, GatewayMACAddresses = [] }, LocalFix.RestartAdapter);
        Check(LocalProblem.GatewayConflict, broken with { GatewayMACAddresses = ["001122334401", "001122334402"] }, LocalFix.ClearArpCache);
        Check(LocalProblem.UnstableConnection, broken with { GatewayAnswers = 6 }, null);
        Check(LocalProblem.NoInternet, broken, null);
        Check(LocalProblem.DnsNotWorking, Working with { IsDnsWorking = false }, LocalFix.FlushDns);
        return;

        static void Check(LocalProblem problem, LocalNetworkState state, LocalFix? fix)
        {
            var finding = Assert.Single(LocalDiagnosis.Analyze(state));
            Assert.Equal(problem, finding.Problem);
            Assert.Equal(fix, finding.Fix);
        }
    }

    [Fact]
    public void DeviceConflicts_NeedDifferentMACAddresses_AtTheSameTime()
    {
        var now = new DateTime(2026, 12, 22, 10, 0, 0);

        var conflict = Assert.Single(LocalDiagnosis.FindDeviceConflicts(
        [
            Device("10.0.0.5", "00:11:22:33:44:01", 5, "Impressora"), Device("10.0.0.5", "00:11:22:33:44:02", 2, null),
            // Replaced yesterday
            Device("10.0.0.6", "00:11:22:33:44:03", 2, null), Device("10.0.0.6", "00:11:22:33:44:04", 1440, null)
        ], now));

        Assert.Equal("10.0.0.5 (Impressora, 00:11:22:33:44:02)", conflict);
        return;

        DeviceInfo Device(string ip, string mac, int minutes, string name) => new()
        {
            IPAddress = ip, MACAddress = mac, LastSeen = now.AddMinutes(-minutes), Name = name
        };
    }
}
