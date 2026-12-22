using NETworkManager.Models;

namespace NETworkManager.Navigation;

/// <summary>
///     Tool on the tools page and in the bar above an open tool.
/// </summary>
public record ToolInfo(ApplicationName Name, string Title, bool IsCurrent = false);
