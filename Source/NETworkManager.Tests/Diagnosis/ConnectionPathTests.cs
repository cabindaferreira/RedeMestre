using System.Collections.Generic;
using System.Linq;
using NETworkManager.Models.Diagnosis;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Diagnosis;

public class ConnectionPathTests
{
    private const StatusLevel Ok = StatusLevel.Success;
    private const StatusLevel Bad = StatusLevel.Error;
    private const StatusLevel No = StatusLevel.None;

    private static LocalNetworkState Working => new()
    {
        HasAdapter = true, IsConnected = true, AdapterName = "Ethernet", IPAddress = "192.168.1.20",
        Gateway = "192.168.1.1", GatewayPings = 5, GatewayAnswers = 5, GatewayMACAddresses = ["00:11:22:33:44:55"],
        IsInternetReachable = true, IsDnsWorking = true
    };

    public static IEnumerable<object[]> States()
    {
        yield return [null, new[] { Bad, No, No, No, No }];
        yield return [Working, new[] { Ok, Ok, Ok, Ok, Ok }];
        yield return [Working with { IsConnected = false }, new[] { Bad, No, No, No, No }];
        yield return [Working with { IPAddress = null }, new[] { Ok, Bad, No, No, No }];
        yield return [Working with { IsLinkLocal = true }, new[] { Ok, Bad, No, No, No }];
        yield return [Working with { IsDuplicate = true }, new[] { Ok, Bad, No, No, No }];
        yield return [Working with { Gateway = null }, new[] { Ok, Ok, Bad, No, No }];
        yield return
        [
            Working with { GatewayAnswers = 0, GatewayMACAddresses = [], IsInternetReachable = false },
            new[] { Ok, Ok, Bad, No, No }
        ];
        // The gateway doesn't answer pings, but it works
        yield return [Working with { GatewayAnswers = 0 }, new[] { Ok, Ok, Ok, Ok, Ok }];
        yield return [Working with { GatewayAnswers = 3 }, new[] { Ok, Ok, StatusLevel.Warning, Ok, Ok }];
        yield return
        [
            Working with { IsInternetReachable = false, IsDnsWorking = false }, new[] { Ok, Ok, Ok, Bad, Bad }
        ];
        yield return [Working with { IsDnsWorking = false }, new[] { Ok, Ok, Ok, Ok, Bad }];
        yield return
        [
            Working with { IsInternetChecked = false, IsInternetReachable = false, IsDnsWorking = false },
            new[] { Ok, Ok, Ok, No, No }
        ];
    }

    [Theory]
    [MemberData(nameof(States))]
    public void Create_ShowsWhereTheConnectionIsInterrupted(LocalNetworkState state, StatusLevel[] expected)
    {
        Assert.Equal(expected, ConnectionPath.Create(state).Select(x => x.Level));
    }

    [Fact]
    public void Analyze_IgnoresTheInternetIfItWasNotChecked()
    {
        Assert.Empty(LocalDiagnosis.Analyze(Working with
        {
            IsInternetChecked = false, IsInternetReachable = false, IsDnsWorking = false
        }));
    }
}
