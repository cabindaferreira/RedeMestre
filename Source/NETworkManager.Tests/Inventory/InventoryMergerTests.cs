using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NETworkManager.Models.Inventory;
using Xunit;

namespace NETworkManager.Tests.Inventory;

public class InventoryMergerTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 10, 0, 0);
    private static readonly HashSet<string> Scanned = [.. Enumerable.Range(1, 254).Select(x => $"10.0.0.{x}")];

    private static DiscoveredDevice Host(int id, string mac = null) => new($"10.0.0.{id}") { MACAddress = mac };

    private static InventoryChanges Merge(List<DeviceInfo> devices, int missed, params DiscoveredDevice[] hosts) =>
        InventoryMerger.Merge(devices, hosts, Scanned, Now, missed);

    [Fact]
    public void FirstScan_IsAuthorized_LaterDevices_AreNew()
    {
        var devices = new List<DeviceInfo>();

        Merge(devices, 1, Host(1, "00:11:22:33:44:01"), Host(2, "00:11:22:33:44:02"));
        Assert.All(devices, x => Assert.True(x.IsAuthorized));

        var changes = Merge(devices, 1, Host(1, "00:11:22:33:44:01"), Host(2, "00:11:22:33:44:02"),
            Host(3, "00:11:22:33:44:03"));

        Assert.Equal("10.0.0.3", Assert.Single(changes.Added).IPAddress);
        Assert.False(changes.Added[0].IsAuthorized);
        Assert.Equal(3, devices.Count);
    }

    [Fact]
    public void ChangedIPAddress_KeepsDevice_AndUserInput()
    {
        var devices = new List<DeviceInfo>();

        Merge(devices, 1, Host(1, "00:11:22:33:44:01"));
        devices[0].Name = "Router";
        devices[0].Type = DeviceType.Switch;

        // Another notation of the same MAC address
        Merge(devices, 1, Host(9, "00-11-22-33-44-01") with { IsGateway = true });

        var device = Assert.Single(devices);
        Assert.Equal("10.0.0.9", device.IPAddress);
        Assert.Equal("Router", device.Name);
        Assert.Equal(DeviceType.Switch, device.Type);
    }

    [Fact]
    public void SwappedIPAddresses_AreNotMixed()
    {
        var devices = new List<DeviceInfo>();

        Merge(devices, 1, Host(1, "00:11:22:33:44:01"), Host(2, "00:11:22:33:44:02"));
        var changes = Merge(devices, 1, Host(1, "00:11:22:33:44:02"), Host(2, "00:11:22:33:44:01"));

        Assert.Empty(changes.Added);
        Assert.Empty(changes.WentOffline);
        Assert.Equal("10.0.0.2", devices.Single(x => x.MACAddress.EndsWith("01")).IPAddress);
    }

    [Fact]
    public void SameIPAddress_OtherMACAddress_IsNewDevice()
    {
        var devices = new List<DeviceInfo>();

        Merge(devices, 1, Host(1, "00:11:22:33:44:01"));
        var changes = Merge(devices, 1, Host(1, "00:11:22:33:44:99"));

        Assert.Single(changes.Added);
        Assert.Single(changes.WentOffline);
    }

    [Fact]
    public void Offline_IsReportedOnce_AfterTheMissedScans_AndBackOnline()
    {
        var devices = new List<DeviceInfo>();

        Merge(devices, 2, Host(1), Host(2));

        Assert.Empty(Merge(devices, 2, Host(1)).WentOffline);
        Assert.Equal("10.0.0.2", Assert.Single(Merge(devices, 2, Host(1)).WentOffline).IPAddress);
        Assert.Empty(Merge(devices, 2, Host(1)).WentOffline);
        Assert.Equal("10.0.0.2", Assert.Single(Merge(devices, 2, Host(1), Host(2)).BackOnline).IPAddress);
    }

    [Fact]
    public void DevicesOutsideOfTheScannedRange_AreNotChanged()
    {
        var devices = new List<DeviceInfo>
        {
            new() { IPAddress = "192.168.5.1", Status = DeviceStatus.Online }
        };

        Merge(devices, 1, Host(1));

        Assert.Equal(DeviceStatus.Online, devices[0].Status);
    }

    [Theory]
    [InlineData("Cisco IOS Software, C2960 Switch Software", null, 22, DeviceType.Switch)]
    [InlineData("RouterOS RB750", null, 22, DeviceType.Router)]
    [InlineData(null, "HP Inc.", 9100, DeviceType.Printer)]
    [InlineData(null, "Hangzhou Hikvision Digital Technology", 80, DeviceType.Camera)]
    [InlineData(null, "Dell Inc.", 3389, DeviceType.Computer)]
    [InlineData(null, "Dell Inc.", 80, DeviceType.Unknown)]
    public void GuessType(string description, string vendor, int port, DeviceType expected)
    {
        Assert.Equal(expected, InventoryMerger.GuessType(new DiscoveredDevice("10.0.0.1")
        {
            Description = description, Vendor = vendor, OpenPorts = [port]
        }));
    }

    [Fact]
    public void File_RoundTrip_AndDamagedFile_IsKept()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"RedeMestre.Tests.{Guid.NewGuid()}");
        var path = Path.Combine(folder, "Inventory.json");

        try
        {
            Assert.Empty(InventoryFile.Load(path, out _).Devices);

            InventoryFile.Save(path, new InventoryData
            {
                Devices = [new DeviceInfo { Name = "Impressora 1º andar", Type = DeviceType.Printer, LastSeen = Now }],
                PatchPorts = [new PatchPortInfo { Panel = "A", Port = "12", SwitchPort = "Gi0/12" }]
            });

            var data = InventoryFile.Load(path, out var damaged);
            Assert.Null(damaged);
            Assert.Equal("Impressora 1º andar", data.Devices[0].Name);
            Assert.Equal(DeviceType.Printer, data.Devices[0].Type);
            Assert.Equal("Gi0/12", data.PatchPorts[0].SwitchPort);

            File.WriteAllText(path, "{ \"Devices\": [");
            Assert.Empty(InventoryFile.Load(path, out damaged).Devices);
            Assert.True(File.Exists(damaged));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Report_EncodesNames()
    {
        var html = InventoryReport.CreateHtml([], [new PatchPortInfo { Panel = "<script>alert(1)</script>" }], Now);

        Assert.DoesNotContain("<script>", html);
        Assert.Contains("&lt;script&gt;", html);
    }
}
