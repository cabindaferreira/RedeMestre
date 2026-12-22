using System.Windows.Input;

namespace NETworkManager.ViewModels;

/// <summary>
/// Problem found by a diagnosis with explanation and (if possible) a button to solve it.
/// </summary>
public class FindingViewModel(string title, string subject, string description, string fixText = null,
    ICommand fixCommand = null)
{
    public string Title { get; } = title;

    public string Subject { get; } = subject;

    public string Description { get; } = description;

    public string FixText { get; } = fixText;

    public ICommand FixCommand { get; } = fixCommand;
}
