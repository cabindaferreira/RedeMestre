using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Navigation;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

/// <summary>
/// Group of tools on the tools page.
/// </summary>
public record ToolGroup(string Name, IReadOnlyList<ToolInfo> Tools);

/// <summary>
/// View model of the page with all tools.
/// </summary>
public class ToolsViewModel : ViewModelBase
{
    public ToolsViewModel()
    {
        Refresh();
    }

    public string Search
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();

            Refresh();
        }
    }

    public IReadOnlyList<ToolGroup> Groups
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ICommand OpenToolCommand { get; } =
        new RelayCommand(x => NavigationManager.Open(new ApplicationRequest((ApplicationName)x)));

    /// <summary>
    /// Enter in the search: opens the first tool that was found.
    /// </summary>
    public ICommand OpenFirstToolCommand => new RelayCommand(_ =>
    {
        if (!string.IsNullOrWhiteSpace(Search) && Groups.Count > 0)
            OpenToolCommand.Execute(Groups[0].Tools[0].Name);
    });

    /// <summary>
    /// Creates the groups again: the tools can be hidden and sorted in the settings.
    /// </summary>
    public void Refresh()
    {
        Groups =
        [
            .. Enum.GetValues<ApplicationGroup>().Where(x => x != ApplicationGroup.None)
                .Select(x => new ToolGroup(GetName(x), [.. GetTools(x).Where(IsMatch)]))
                .Where(x => x.Tools.Count > 0)
        ];
    }

    /// <summary>
    /// Visible tools of a group.
    /// </summary>
    public static IEnumerable<ToolInfo> GetTools(ApplicationGroup group, ApplicationName current = ApplicationName.None)
    {
        return SettingsManager.Current.General_ApplicationList
            .Where(x => ApplicationManager.GetGroup(x.Name) == group && (x.IsVisible || x.Name == current))
            .Select(x => new ToolInfo(x.Name,
                ResourceTranslator.Translate(ResourceIdentifier.ApplicationName, x.Name), x.Name == current));
    }

    private bool IsMatch(ToolInfo tool)
    {
        var search = Normalize(Search);

        // Also by the English name
        return search.Length == 0 || Normalize(tool.Title).Contains(search, StringComparison.CurrentCultureIgnoreCase) ||
               tool.Name.ToString().Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string text)
    {
        return text?.Replace(" ", string.Empty).Replace("-", string.Empty) ?? string.Empty;
    }

    private static string GetName(ApplicationGroup group)
    {
        return group switch
        {
            ApplicationGroup.FindAndTest => Strings.ApplicationGroup_FindAndTest,
            ApplicationGroup.ThisComputer => Strings.ApplicationGroup_ThisComputer,
            ApplicationGroup.RemoteAccess => Strings.ApplicationGroup_RemoteAccess,
            _ => Strings.ApplicationGroup_LookUpAndCalculate
        };
    }
}
