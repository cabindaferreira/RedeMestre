using NETworkManager.Utilities;

namespace NETworkManager.Navigation;

/// <summary>
///     Page in the header of the main window.
/// </summary>
public class MainPageInfo(MainPage page, string name) : PropertyChangedBase
{
    public MainPage Page { get; } = page;

    public string Name { get; } = name;

    public bool IsCurrent
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }
}
