using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;

namespace NETworkManager.Models.Inventory;

/// <summary>
///     Creates a printable report (HTML) of the inventory.
/// </summary>
public static class InventoryReport
{
    public static string CreateHtml(IReadOnlyCollection<DeviceInfo> devices, IReadOnlyCollection<PatchPortInfo> ports,
        DateTime now)
    {
        var html = new StringBuilder();

        html.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>RedeMestre</title><style>")
            .Append("body{font:13px 'Segoe UI',sans-serif;margin:24px;color:#1b1b1b}h1{font-size:22px;margin:0}")
            .Append("h2{font-size:16px;margin:24px 0 8px}p{color:#555}table{border-collapse:collapse;width:100%}")
            .Append("th,td{border:1px solid #ccc;padding:4px 6px;text-align:left}th{background:#0d2b45;color:#fff}")
            .Append("tr{break-inside:avoid}@media print{body{margin:0}th{print-color-adjust:exact}}</style></head><body>")
            .Append("<h1>RedeMestre</h1><p>").Append(Encode($"{now:g}")).Append(" · ")
            .Append(Encode($"{Strings.Devices}: {devices.Count}")).Append(" · ")
            .Append(Encode($"{Strings.DeviceStatus_Online}: {devices.Count(x => x.Status == DeviceStatus.Online)}"))
            .Append(" · ")
            .Append(Encode($"{Strings.DeviceStatus_Offline}: {devices.Count(x => x.Status == DeviceStatus.Offline)}"))
            .Append("</p>");

        AddTable(html, Strings.Devices,
        [
            Strings.Status, Strings.Name, Strings.IPAddress, Strings.MACAddress, Strings.Vendor, Strings.Type,
            Strings.Location, Strings.LastSeen, Strings.Notes
        ], devices.Select(x => new[]
        {
            ResourceTranslator.Translate(ResourceIdentifier.DeviceStatus, x.Status), x.DisplayName, x.IPAddress,
            x.MACAddress, x.Vendor, ResourceTranslator.Translate(ResourceIdentifier.DeviceType, x.Type), x.Location,
            x.LastSeen?.ToString("g"), x.Notes
        }));

        if (ports.Count > 0)
            AddTable(html, Strings.PatchPanels,
            [
                Strings.PatchPanel, Strings.Port, Strings.Outlet, Strings.Switch, Strings.SwitchPort, Strings.VLAN,
                Strings.Notes
            ], ports.Select(x => new[] { x.Panel, x.Port, x.Outlet, x.Switch, x.SwitchPort, x.VLAN, x.Notes }));

        return html.Append("</body></html>").ToString();
    }

    private static void AddTable(StringBuilder html, string title, string[] headers, IEnumerable<string[]> rows)
    {
        html.Append("<h2>").Append(Encode(title)).Append("</h2><table><thead><tr>");

        foreach (var header in headers)
            html.Append("<th>").Append(Encode(header)).Append("</th>");

        html.Append("</tr></thead><tbody>");

        foreach (var row in rows)
        {
            html.Append("<tr>");

            foreach (var value in row)
                html.Append("<td>").Append(Encode(value)).Append("</td>");

            html.Append("</tr>");
        }

        html.Append("</tbody></table>");
    }

    // Names come from the network (e.g. a hostname), so everything is encoded
    private static string Encode(string value)
    {
        return WebUtility.HtmlEncode(value ?? string.Empty);
    }
}
