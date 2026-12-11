using System;
using Newtonsoft.Json.Linq;

public static class MaintenanceWire
{
    public const string Resource = "/api/v1/maintenance/activities";

    public static string Assigned(string cursor) => Resource + "/assigned?page_size=10" +
        (string.IsNullOrEmpty(cursor) ? "" : "&after_ticket_id=" + Uri.EscapeDataString(cursor));

    public static string Ticket(long ticket, string cursor, int pageSize = 10) => Resource + "?ticket_id=" + ticket + "&page_size=" + pageSize +
        (string.IsNullOrEmpty(cursor) ? "" : "&cursor=" + Uri.EscapeDataString(cursor));

    public static string Detail(string id) => Resource + "/" + Uri.EscapeDataString(id);

    public static JObject Command(int version, JObject command) =>
        new() { ["expected_version"] = version, ["command"] = command };

    public static bool Targets(JToken item, string assetId)
    {
        if (string.IsNullOrWhiteSpace(assetId) || item?["asset_ids"] is not JArray assets) return false;
        foreach (var asset in assets)
            if (asset.Type == JTokenType.String && asset.Value<string>() == assetId) return true;
        return false;
    }

    public static bool IsActivity(JObject item, string id, string assetId) =>
        item != null && Guid.TryParse(id, out _) && item.Value<string>("activity_id") == id &&
        item["version"]?.Type == JTokenType.Integer && item.Value<int>("version") > 0 && Targets(item, assetId);
}
