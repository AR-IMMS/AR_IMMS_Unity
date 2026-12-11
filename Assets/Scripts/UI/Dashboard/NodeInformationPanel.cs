using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class NodeInformationPanel : MonoBehaviour
{
    private enum Section { Mechanical, Tickets, Incidents, Maintenance }
    private sealed class LinkedTicket
    {
        public long Id;
        public string Number, Title, Updated, Incident;
    }

    private ServerNode node;
    private RackQrStartup rack;
    private Action requestAccess;
    private Func<long, bool> openInvestigation;
    private Section section;
    private UnityWebRequest pending;
    private readonly List<LinkedTicket> tickets = new();
    private readonly List<JObject> activities = new();
    private readonly HashSet<string> ticketCursors = new(StringComparer.Ordinal);
    private readonly HashSet<string> activityCursors = new(StringComparer.Ordinal);
    private string ticketCursor, activityCursor, notice;
    private int ticketIndex, incidentIndex, activityIndex, eventIndex;
    private bool busy, archived, loadedTickets, loadedActivities;
    private JObject activity;
    private int sessionRevision;

    public static NodeInformationPanel Open(ServerDashboardView view, RackQrStartup rack, bool history,
        Action requestAccess, Func<long, bool> openInvestigation)
    {
        var rect = ArPanelControls.Rectangle(view.WindowRect, "Node Information", 12, 102, 896, 451);
        ArPanelTheme.SurfaceStyle(rect.gameObject.AddComponent<Image>(), ArPanelTheme.Card, true);
        var panel = rect.gameObject.AddComponent<NodeInformationPanel>();
        panel.node = view.Node;
        panel.rack = rack;
        panel.sessionRevision = rack ? rack.WorkSessionRevision : 0;
        panel.requestAccess = requestAccess;
        panel.openInvestigation = openInvestigation;
        panel.Select(history ? Section.Tickets : Section.Mechanical);
        return panel;
    }

    public void Close()
    {
        if (!gameObject.activeSelf) return;
        pending?.Abort();
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDestroy() => pending?.Abort();

    private void Select(Section value)
    {
        if (busy) return;
        section = value;
        notice = null;
        activity = null;
        Draw();
        if (value != Section.Mechanical && !loadedTickets && HasSession()) StartCoroutine(LoadTickets());
        else if (value == Section.Maintenance && !loadedActivities && tickets.Count > 0)
            StartCoroutine(LoadActivities());
    }

    private bool HasSession() => rack && rack.WorkSessionRevision == sessionRevision &&
        rack.TryGetWorkSession(node.NodeId, out _, out _, out _);

    private void Draw()
    {
        foreach (Transform child in transform) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        Label("Node information", 24, 14, 550, 40, 29).fontStyle = FontStyles.Bold;
        Label($"{node.Hostname}  ·  {node.NodeId}", 24, 57, 700, 32, 20, ArPanelTheme.Muted);
        ArPanelControls.Button(transform, "Close", 754, 16, 114, Close);
        Tab(Section.Mechanical, 24, 151);
        Tab(Section.Tickets, 187, 125);
        Tab(Section.Incidents, 324, 128);
        Tab(Section.Maintenance, 464, 157);

        if (section == Section.Mechanical) DrawMechanical();
        else if (!HasSession())
        {
            Label("Verify this rack and sign in to view node history.", 24, 170, 830, 64, 24);
            if (requestAccess != null) ActionButton("Sign in / verify", 24, 255, 170, () => { Close(); requestAccess(); }, ArPanelTheme.Cyan);
        }
        else if (section == Section.Maintenance) DrawMaintenance();
        else DrawTicketOrIncident();

        if (!string.IsNullOrEmpty(notice)) Label(notice, 24, 399, 842, 42, 18, ArPanelTheme.Ice);
    }

    private void DrawMechanical()
    {
        var asset = rack ? rack.GetVerifiedAsset(node.NodeId) : null;
        var placement = asset?["current_placement"] as JObject;
        var size = node.GetModelSize();
        Label("ASSET AND MOUNTING", 24, 149, 400, 30, 17, ArPanelTheme.Cyan).fontStyle = FontStyles.Bold;
        Label($"Asset  {Field(asset, "name")}\nModel ID  {Field(asset, "model_id")}\nSerial number  {Field(asset, "manufacturer_serial_number")}\nRack  {Field(placement, "rack_id")}\nMount position  {(placement == null ? "—" : "U" + Field(placement, "u_position"))}",
            24, 187, 465, 190, 20);
        Label("CHASSIS AND CONNECTIONS", 499, 149, 365, 30, 17, ArPanelTheme.Cyan).fontStyle = FontStyles.Bold;
        var dimensions = size == Vector3.zero ? "—" : $"{size.x * 1000:0} × {size.y * 1000:0} × {size.z * 1000:0} mm";
        Label($"3D model W × H × D\n{dimensions}\nNetwork  {node.NetworkSwitch} / {node.NetworkPort}\nPower  {node.PowerSource} / {node.PowerOutlet}",
            499, 187, 365, 190, 20);
        Label(asset == null ? "Sign in to load registered asset details." : $"Registered Asset ID  {Field(asset, "id")}",
            24, 399, 842, 38, 18, ArPanelTheme.Muted);
    }

    private void DrawTicketOrIncident()
    {
        bool incidents = section == Section.Incidents;
        var visible = incidents ? tickets.Where(item => !string.IsNullOrEmpty(item.Incident)).ToList() : tickets;
        if (visible.Count > 0)
        {
            var item = visible[(incidents ? incidentIndex : ticketIndex) % visible.Count];
            Label(incidents ? $"Linked incident  {item.Incident}" : $"Ticket  {item.Number}", 24, 151, 824, 42, 26);
            Label(item.Title, 24, 199, 824, 57, 22);
            Label($"{(incidents ? "Linked Ticket " + item.Number + "  ·  " : "")}Updated {item.Updated}",
                24, 259, 824, 36, 18, ArPanelTheme.Muted);
            RecordButtons(visible.Count, direction =>
            {
                if (incidents)
                {
                    incidentIndex = Wrap(incidentIndex % visible.Count + direction, visible.Count);
                    ticketIndex = tickets.IndexOf(visible[incidentIndex]);
                }
                else ticketIndex = Wrap(ticketIndex % visible.Count + direction, visible.Count);
                ResetActivities();
            }, 320);
            ActionButton("Open investigation", 320, 320, 198, () =>
            {
                if (openInvestigation == null || !openInvestigation(item.Id))
                {
                    notice = "The investigation URL has not been configured for this environment.";
                    Draw();
                }
            });
        }
        else Label(incidents ? "No linked incidents on the pages loaded so far." : "No tickets for this node on the pages loaded so far.",
            24, 164, 840, 98, 24);
        ActionButton(archived ? "Ticket list" : "Archived", 533, 320, 130, ToggleArchived);
        if (!loadedTickets || ticketCursor != null) ActionButton("More tickets", 678, 320, 173, () => StartCoroutine(LoadTickets()));
    }

    private void DrawMaintenance()
    {
        if (tickets.Count == 0)
        {
            Label("Load tickets linked to this node to browse their maintenance records.", 24, 160, 838, 72, 24);
            if (!loadedTickets || ticketCursor != null) ActionButton("More tickets", 24, 320, 173, () => StartCoroutine(LoadTickets()));
            return;
        }

        var ticket = tickets[ticketIndex % tickets.Count];
        Label($"Ticket {ticket.Number}  ·  {ticket.Title}", 24, 149, 838, 40, 23);
        if (activity != null)
        {
            var events = activity["history"] as JArray ?? new JArray();
            if (events.Count > 0 && events[eventIndex] is JObject entry)
            {
                var note = entry.Value<string>("outcome") ?? entry.Value<string>("note") ??
                    entry["observation"]?["note"]?.ToString() ?? entry["observation"]?["reference"]?.ToString() ?? entry.Value<string>("reason");
                Label($"{Field(entry, "type").Replace('_', ' ')}  ·  {eventIndex + 1}/{events.Count}\n{Field(entry, "occurred_at")}\n{note}",
                    24, 198, 838, 109, 22);
                RecordButtons(events.Count, direction => eventIndex = Wrap(eventIndex + direction, events.Count), 330);
            }
            else Label("This activity has no recorded events.", 24, 208, 832, 65, 22);
            ActionButton("Back to activities", 316, 330, 201, () => { activity = null; Draw(); });
            return;
        }

        if (activities.Count > 0)
        {
            var current = activities[activityIndex];
            Label($"{Field(current, "state")}  ·  Activity {activityIndex + 1}/{activities.Count}\n{Field(current, "activity_id")}",
                24, 197, 838, 76, 22);
            RecordButtons(activities.Count, direction => activityIndex = Wrap(activityIndex + direction, activities.Count), 330);
            ActionButton("Activity history", 319, 330, 177,
                () => StartCoroutine(LoadActivity(current.Value<string>("activity_id"))));
        }
        else Label("No matching maintenance records on the pages loaded so far.", 24, 203, 832, 64, 22);
        if (!loadedActivities || activityCursor != null) ActionButton("More activities", 510, 330, 140, () => StartCoroutine(LoadActivities()));
        if (tickets.Count > 1)
            ActionButton("Next ticket", 663, 330, 127, () =>
            {
                ticketIndex = Wrap(ticketIndex + 1, tickets.Count);
                ResetActivities();
                StartCoroutine(LoadActivities());
            });
        if (ticketCursor != null) ActionButton("Load more tickets", 24, 280, 203, () => StartCoroutine(LoadTickets()));
    }

    private void ToggleArchived()
    {
        archived = !archived;
        tickets.Clear();
        ticketCursors.Clear();
        ticketCursor = null;
        loadedTickets = false;
        ticketIndex = incidentIndex = 0;
        ResetActivities();
        StartCoroutine(LoadTickets());
    }

    private void ResetActivities()
    {
        activities.Clear();
        activityCursors.Clear();
        activityCursor = null;
        loadedActivities = false;
        activityIndex = 0;
        activity = null;
    }

    private IEnumerator LoadTickets()
    {
        if (busy) yield break;
        Begin("Loading linked tickets…");
        var path = (archived ? "/api/v1/tickets/archived" : "/api/v1/tickets") + "?page_size=5";
        if (ticketCursor != null) path += "&cursor=" + Uri.EscapeDataString(ticketCursor);
        JObject page = null;
        yield return Get(path, value => page = value);
        if (page?["data"] is JArray rows && HasSession())
        {
            rack.TryGetWorkSession(node.NodeId, out _, out _, out var assetId);
            foreach (var row in rows.OfType<JObject>().Take(5))
            {
                if (!long.TryParse(row["ticket_id"]?.ToString(), out long id) || id < 1 || tickets.Any(ticket => ticket.Id == id)) continue;
                JObject links = null;
                yield return Get($"/api/v1/tickets/{id}/links", value => links = value["data"] as JObject, true);
                if (!HasSession()) { Finish(); yield break; }
                if (!MaintenanceWire.Targets(links, assetId)) continue;
                tickets.Add(new LinkedTicket { Id = id, Title = Field(row, "title"), Number = Field(row, "number"),
                    Updated = Field(row, "updated_at"), Incident = links.Value<string>("incident_id") });
            }
            loadedTickets = true;
            ticketCursor = NextCursor(page, ticketCursors);
            if (notice == "Loading linked tickets…") notice = null;
        }
        else if (page != null) notice = "Core returned an invalid Ticket list.";
        Finish();
        if (section == Section.Maintenance && tickets.Count > 0 && !loadedActivities && HasSession())
            yield return LoadActivities();
    }

    private IEnumerator LoadActivities()
    {
        if (busy || tickets.Count == 0) yield break;
        Begin("Loading maintenance records…");
        var ticket = tickets[ticketIndex % tickets.Count];
        JObject page = null;
        yield return Get(MaintenanceWire.Ticket(ticket.Id, activityCursor, 5), value => page = value);
        if (page?["data"] is JArray rows && HasSession())
        {
            rack.TryGetWorkSession(node.NodeId, out _, out _, out var assetId);
            foreach (var row in rows.OfType<JObject>().Take(5))
            {
                var id = row.Value<string>("activity_id");
                if (row.Value<long?>("ticket_id") == ticket.Id && MaintenanceWire.IsActivity(row, id, assetId) &&
                    !activities.Any(item => item.Value<string>("activity_id") == id)) activities.Add(row);
            }
            loadedActivities = true;
            activityCursor = NextCursor(page, activityCursors);
            notice = null;
        }
        else if (page != null) notice = "Core returned an invalid Activity list.";
        Finish();
    }

    private IEnumerator LoadActivity(string id)
    {
        if (busy || !Guid.TryParse(id, out _)) yield break;
        Begin("Loading activity history…");
        JObject record = null;
        yield return Get(MaintenanceWire.Detail(id), value => record = value["data"] as JObject);
        if (record != null && HasSession())
        {
            rack.TryGetWorkSession(node.NodeId, out _, out _, out var assetId);
            if (record.Value<long?>("ticket_id") == tickets[ticketIndex % tickets.Count].Id && MaintenanceWire.IsActivity(record, id, assetId))
            {
                activity = record;
                eventIndex = 0;
                notice = null;
            }
            else notice = "The Activity does not match this node and Ticket.";
        }
        else if (notice == "Loading activity history…") notice = "Core returned an invalid Activity record.";
        Finish();
    }

    private IEnumerator Get(string path, Action<JObject> result, bool skipUnavailable = false)
    {
        if (!HasSession() || !rack.TryGetWorkSession(node.NodeId, out var origin, out var token, out _) ||
            !RackQrStartup.IsCoreOrigin(origin))
        {
            notice = "Verify this rack and sign in again.";
            yield break;
        }
        using var request = UnityWebRequest.Get(origin.TrimEnd('/') + path);
        pending = request;
        request.timeout = 10;
        request.redirectLimit = 0;
        request.SetRequestHeader("Authorization", "Bearer " + token);
        request.SetRequestHeader("Accept", "application/json");
        yield return request.SendWebRequest();
        pending = null;
        if (!HasSession()) { notice = "The rack session changed. Sign in again."; yield break; }
        if (request.result != UnityWebRequest.Result.Success)
        {
            if (skipUnavailable && request.responseCode is 403 or 404) yield break;
            notice = request.responseCode is 401 or 403 ? "Your current session cannot read these records." : "Core could not load these records.";
            yield break;
        }
        JObject response = null;
        try { response = JObject.Parse(request.downloadHandler.text); }
        catch (JsonException) { notice = "Core returned an invalid history response."; }
        if (response != null) result(response);
    }

    private void Begin(string message) { busy = true; notice = message; Draw(); }
    private void Finish() { busy = false; Draw(); }

    private TMP_Text Label(string text, float x, float y, float w, float h, float size, Color? color = null) =>
        ArPanelControls.Label(transform, text, x, y, w, h, size, color);

    private void Tab(Section value, int x, int width) =>
        ActionButton(value.ToString(), x, 99, width, () => Select(value),
            section == value ? ArPanelTheme.Cyan : null);

    private void ActionButton(string text, int x, int y, int width, Action action, Color? color = null) =>
        ArPanelControls.Button(transform, text, x, y, width, action, color).interactable = !busy;

    private void RecordButtons(int count, Action<int> move, int y)
    {
        if (count < 2) return;
        ActionButton("Previous", 24, y, 132, () => { move(-1); Draw(); });
        ActionButton("Next", 172, y, 132, () => { move(1); Draw(); });
    }

    private static string Field(JObject record, string name) => record?[name]?.ToString() is { Length: > 0 } value ? value : "—";
    private static int Wrap(int index, int count) => (index + count) % count;

    private static string NextCursor(JObject page, HashSet<string> seen)
    {
        var cursor = page["pagination"]?["next_cursor"]?.Value<string>();
        return !string.IsNullOrEmpty(cursor) && seen.Add(cursor) ? cursor : null;
    }
}
