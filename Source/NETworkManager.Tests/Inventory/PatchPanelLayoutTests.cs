using System.Linq;
using NETworkManager.Models;
using NETworkManager.Models.Inventory;
using Xunit;

namespace NETworkManager.Tests.Inventory;

public class PatchPanelLayoutTests
{
    private static PatchPortInfo Port(string panel, string port) => new() { Panel = panel, Port = port };

    [Theory]
    [InlineData("1", 24)]
    [InlineData("24", 24)]
    [InlineData("25", 48)]
    [InlineData("96", 96)]
    public void Create_ShowsAllPlacesOfThePanel(string port, int expected)
    {
        var panel = Assert.Single(PatchPanelLayout.Create([Port("A", port)]));

        Assert.Equal(expected, panel.Slots.Count);
        Assert.Equal(port, Assert.Single(panel.Slots, x => x.Info != null).Port);
    }

    [Fact]
    public void Create_AppendsNamesHighNumbersAndDuplicates()
    {
        var panel = Assert.Single(PatchPanelLayout.Create(
            [Port("A", "2"), Port("a ", "2"), Port("A", "1204"), Port("A", "B7")]));

        Assert.Equal(27, panel.Slots.Count);
        Assert.Equal(["1204", "2", "B7"], panel.Slots.Skip(24).Select(x => x.Port));
    }

    [Fact]
    public void Create_OnlyNames()
    {
        Assert.Equal(2, Assert.Single(PatchPanelLayout.Create([Port("A", "x"), Port("A", "y")])).Slots.Count);
    }

    [Fact]
    public void Create_SortsThePanels()
    {
        Assert.Equal(["A", "B"], PatchPanelLayout.Create([Port("B", "1"), Port("A", "1")]).Select(x => x.Name));
    }

    [Fact]
    public void GetGroup_EveryToolIsOnTheToolsPage()
    {
        foreach (var application in ApplicationManager.GetDefaultList())
            Assert.Equal(application.Name is ApplicationName.Dashboard or ApplicationName.Inventory,
                ApplicationManager.GetGroup(application.Name) == ApplicationGroup.None);
    }
}
