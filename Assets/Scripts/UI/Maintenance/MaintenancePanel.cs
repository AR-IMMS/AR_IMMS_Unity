using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class MaintenancePanel : MonoBehaviour
{
    private RackQrStartup rack;
    private string nodeId, assetId, cursor, activeId, status;
    private JObject activity;
    private TMP_Text statusLabel;
    private TMP_InputField input;
    private UnityWebRequest inFlight;
    private bool busy;
    private Action<bool> openNodeInformation;
    private int selected;
    private readonly List<JObject> options = new();
    public static MaintenancePanel Open(ServerDashboardView view, RackQrStartup rack, Action<bool> openNodeInformation = null)
    {
        var root = Box(view.WindowRect, "Maintenance", 12, 102, 896, 451, ArPanelTheme.Card);
        ArPanelTheme.SurfaceStyle(root.GetComponent<Image>(), ArPanelTheme.Card, true);
        var panel = root.gameObject.AddComponent<MaintenancePanel>();
        panel.rack = rack;
        panel.nodeId = view.Node.NodeId;
        panel.openNodeInformation = openNodeInformation;
        if (!rack.TryGetWorkSession(panel.nodeId, out _, out _, out panel.assetId))
        {
            Destroy(root.gameObject);
            return null;
        }
        panel.ShowList();
        panel.StartCoroutine(panel.LoadAssigned(null));
        return panel;
    }

    public void Close()
    {
        if (!gameObject.activeSelf) return;
        if (rack) rack.EndNodeScan();
        inFlight?.Abort();
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (rack) rack.EndNodeScan();
        inFlight?.Abort();
    }

    private IEnumerator LoadAssigned(string after)
    {
        if (busy) yield break;
        busy = true;
        Notice("Loading assigned work…");
        JObject page = null;
        yield return Send(MaintenanceWire.Assigned(after), null, data => page = data);
        if (page == null) { busy = false; yield break; }

        var found = new List<JObject>();
        foreach (var row in (page["data"] as JArray ?? new JArray()).OfType<JObject>())
        {
            if (row.Value<bool?>("more_for_ticket") != true)
            {
                if (MaintenanceWire.Targets(row, assetId)) found.Add(row);
                continue;
            }

            string ticketCursor = null;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            do
            {
                JObject ticketPage = null;
                yield return Send(MaintenanceWire.Ticket(row.Value<long>("ticket_id"), ticketCursor),
                    null, data => ticketPage = data);
                if (ticketPage == null) { busy = false; yield break; }
                foreach (var item in (ticketPage["data"] as JArray ?? new JArray()).OfType<JObject>())
                {
                    var state = item.Value<string>("state");
                    if ((state == "PLANNED" || state == "IN_PROGRESS") && MaintenanceWire.Targets(item, assetId))
                        found.Add(item);
                }
                ticketCursor = ticketPage["pagination"]?.Value<string>("next_cursor");
            } while (!string.IsNullOrEmpty(ticketCursor) && seen.Add(ticketCursor));
        }

        options.Clear();
        options.AddRange(found);
        selected = 0;
        cursor = page["pagination"]?.Value<string>("next_cursor");
        busy = false;
        status = options.Count == 0 ? "No open work for this node on this page." : "";
        ShowList();
    }

    private IEnumerator LoadDetail(string id)
    {
        if (busy) yield break;
        if (!Guid.TryParse(id, out _)) { Notice("The API returned an invalid Activity ID."); yield break; }
        busy = true;
        Notice("Loading Activity…");
        JObject reply = null;
        yield return Send(MaintenanceWire.Detail(id), null, data => reply = data["data"] as JObject);
        busy = false;
        if (reply == null) yield break;
        if (!MaintenanceWire.IsActivity(reply, id, assetId)) { Notice("Activity does not match this node."); yield break; }
        activeId = id;
        activity = reply;
        status = "";
        ShowActivity();
    }

    private IEnumerator Execute(JObject command)
    {
        if (busy || !MaintenanceWire.IsActivity(activity, activeId, assetId)) yield break;
        busy = true;
        Notice("Submitting to Core…");
        JObject reply = null;
        yield return Send(MaintenanceWire.Detail(activeId) + "/commands",
            MaintenanceWire.Command(activity.Value<int>("version"), command), data => reply = data["data"] as JObject);
        busy = false;
        if (reply == null) yield break;
        if (!MaintenanceWire.IsActivity(reply, activeId, assetId)) { Notice("Unexpected Activity response. Reopen it before retrying."); yield break; }
        activity = reply;
        status = "Saved to Core.";
        ShowActivity();
    }

    private IEnumerator Send(string path, JObject body, Action<JObject> onResult)
    {
        if (!rack.TryGetWorkSession(nodeId, out string origin, out string token, out var currentAsset) ||
            currentAsset != assetId || !RackQrStartup.IsCoreOrigin(origin))
        {
            Notice("Verify the rack and sign in again.");
            yield break;
        }
        using var request = new UnityWebRequest(origin.TrimEnd('/') + path, body == null ? "GET" : "POST");
        request.downloadHandler = new DownloadHandlerBuffer();
        request.timeout = 15;
        request.redirectLimit = 0;
        request.SetRequestHeader("Authorization", "Bearer " + token);
        request.SetRequestHeader("Accept", "application/json");
        if (body != null)
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString(Formatting.None)));
            request.SetRequestHeader("Content-Type", "application/json");
        }
        inFlight = request;
        yield return request.SendWebRequest();
        inFlight = null;
        if (request.result != UnityWebRequest.Result.Success)
        {
            Notice(request.responseCode switch
            {
                401 => "Session expired. Sign in again.",
                403 => "Your account cannot perform this action.",
                404 => "Work is unavailable or was reassigned.",
                409 => "Work changed. Reopen it before retrying.",
                422 => "The node, QR, or work record could not be verified.",
                _ => "Core is unavailable. Reopen the Activity to check whether it saved."
            });
            yield break;
        }
        JObject envelope = null;
        try { envelope = JObject.Parse(request.downloadHandler.text); }
        catch (JsonException) { Notice("Core returned an invalid response."); }
        if (envelope != null) onResult(envelope);
    }

    private void ShowList()
    {
        Draw("Assigned maintenance", nodeId + "  ·  Verified rack", nodeTools: true);
        if (options.Count > 0)
        {
            var row = options[selected];
            Label(row.Value<string>("ticket_title") ?? $"Ticket {row.Value<long>("ticket_id")}", 24, 127, 843, 64, 27);
            Label($"{row.Value<string>("state")}  ·  {selected + 1} of {options.Count}", 24, 195, 843, 42, 22);
            ActionButton("Previous", 24, 267, 146, () => { selected = (selected + options.Count - 1) % options.Count; ShowList(); });
            ActionButton("Next", 184, 267, 146, () => { selected = (selected + 1) % options.Count; ShowList(); });
            ActionButton("Open activity", 344, 267, 184, () => StartCoroutine(LoadDetail(row.Value<string>("activity_id"))), accent: ArPanelTheme.Cyan);
        }
        ActionButton("Refresh", 24, 330, 146, () => StartCoroutine(LoadAssigned(null)));
        if (!string.IsNullOrEmpty(cursor))
            ActionButton("More tickets", 184, 330, 170, () => StartCoroutine(LoadAssigned(cursor)));
    }

    private void ShowActivity()
    {
        var state = activity.Value<string>("state");
        Draw(activity["ticket"]?.Value<string>("title") ?? "Maintenance activity",
            $"Ticket {activity.Value<long>("ticket_id")}  ·  {nodeId}  ·  {state}", nodeTools: true);
        var history = activity["history"] as JArray ?? new JArray();
        string recent = string.Join("\n", history.OfType<JObject>().TakeLast(2).Select(entry =>
            entry.Value<string>("type").Replace('_', ' ') + "  " +
            (entry.Value<string>("outcome") ?? entry.Value<string>("note") ?? entry["observation"]?.Value<string>("note") ?? entry.Value<string>("reason") ?? "")));
        var guidance = history.OfType<JObject>().LastOrDefault(e => e.Value<string>("type") == "GUIDANCE_REVIEWED")?["guidance"];
        Label((guidance == null ? "" : $"Runbook: {guidance.Value<string>("reference")}\n") + recent,
            24, 104, 842, 104, 19);
        ActionButton("Assigned work", 24, 335, 176, () => { activeId = null; activity = null; status = ""; ShowList(); });
        ActionButton("Reload", 214, 335, 116, () => StartCoroutine(LoadDetail(activeId)));
        if (state == "PLANNED")
        {
            ActionButton("Start", 24, 227, 154, () => Submit(new JObject { ["type"] = "start" }), accent: ArPanelTheme.Cyan);
            return;
        }
        if (state != "IN_PROGRESS") return;
        ActionButton("Verify node", 24, 220, 155, ShowVerification, accent: ArPanelTheme.Cyan);
        if (guidance?["step_ids"] is JArray steps && steps.Count > 0)
            ActionButton("Checklist", 193, 220, 143, () => Checklist(steps, 0));
        ActionButton("Finding", 350, 220, 143, () => Observation("FINDING", "Record finding", "Describe the observation"));
        ActionButton("Record action", 507, 220, 143, PickAction);
        ActionButton("Evidence", 24, 277, 155, () => Observation("EVIDENCE", "Attach evidence reference", "Enter an approved reference"));
        ActionButton("Result check", 193, 277, 143, () => Observation("RESULT_CHECK", "Record result check", "Describe the measured result"));
        ActionButton("Outcome", 350, 277, 143, Outcome);
        ActionButton("Abort", 507, 277, 143, () => Entry("Abort activity", "Why did work stop?",
            value => Submit(new JObject { ["type"] = "abort", ["reason"] = value })), accent: ArPanelTheme.Critical);
    }

    private void ShowVerification()
    {
        Draw("Verify node identity", nodeId);
        ActionButton("Scan node QR", 24, 142, 164, BeginScan, accent: ArPanelTheme.Cyan);
        ActionButton("Enter QR code", 202, 142, 164, () => Entry("Enter node QR", "Node QR code",
            value => { if (RackQrStartup.TryExtractValue(value, null, out var code)) ConfirmQr(code); else Notice("Enter the decoded node QR code."); }));
        ActionButton("Manual ID check", 380, 142, 184, () => Entry("Manual identity check", "Describe how you verified this node",
            value => Confirm(new JObject { ["method"] = "MANUAL", ["note"] = value })));
        ActionButton("Back", 24, 235, 122, ShowActivity);
    }

    private void BeginScan()
    {
        if (busy) return;
        Draw("Scan target node", "Point at the physical label on " + nodeId + ".");
        ActionButton("Cancel scan", 24, 330, 164, () => { rack.EndNodeScan(); status = ""; ShowActivity(); });
        if (!rack.BeginNodeScan(ConfirmQr)) Notice("QR tracking is unavailable. Enter the code or use manual ID check.");
    }

    private void ConfirmQr(string code) => Confirm(new JObject { ["method"] = "QR", ["value"] = code });

    private void Confirm(JObject identification) =>
        Submit(new JObject { ["type"] = "confirm_target", ["asset_id"] = assetId, ["identification"] = identification });

    private void Observation(string kind, string title, string caption) => Entry(title, caption,
        value => Observe(new JObject { ["kind"] = kind, [kind == "EVIDENCE" ? "reference" : "note"] = value }),
        kind == "EVIDENCE" ? 512 : 2000);

    private void Observe(JObject record) =>
        Submit(new JObject { ["type"] = "observe", ["asset_id"] = assetId, ["observation"] = record });

    private void Checklist(JArray steps, int index)
    {
        var step = steps[index].Value<string>();
        Entry("Check " + step, $"Step {index + 1} of {steps.Count}. Record what you checked.",
            value => Observe(new JObject { ["kind"] = "CHECKLIST_STEP", ["step_id"] = step, ["note"] = value }));
        if (steps.Count > 1) ActionButton("Next step", 348, 264, 143, () => Checklist(steps, (index + 1) % steps.Count));
    }

    private void Outcome()
    {
        Draw("Record an outcome", "Choose the result of the inspection.");
        foreach (var (label, value, x) in new[] { ("Unresolved", "UNRESOLVED", 24), ("Partial", "PARTIAL", 223), ("Recovered", "RECOVERED", 422) })
            ActionButton(label, x, 167, 178, () => Entry(label, "Summarize the observed result",
                note => Submit(new JObject { ["type"] = "complete", ["outcome"] = value, ["note"] = note })));
        ActionButton("Back", 24, 330, 122, ShowActivity);
    }

    private void PickAction()
    {
        Draw("Record work performed", "Select how the work was performed.");
        ActionButton("Physical", 24, 153, 157, () => RecordAction(true));
        ActionButton("Software", 197, 153, 157, () => RecordAction(false));
        ActionButton("Back", 24, 330, 122, ShowActivity);
    }

    private void RecordAction(bool physical) => Entry("Record action", "Describe the action and result",
        value => Observe(new JObject { ["kind"] = "ACTION", ["physical"] = physical, ["note"] = value }));

    private void Entry(string title, string caption, Action<string> submit, int limit = 2000)
    {
        Draw(title, caption);
        input = Input(caption, limit);
        ActionButton("Submit", 24, 264, 146, () =>
        {
            string value = input.text.Trim();
            if (value.Length == 0) { Notice("Enter a value first."); return; }
            submit(value);
        }, accent: ArPanelTheme.Cyan);
        ActionButton("Back", 185, 264, 145, ShowActivity);
        if (Guid.TryParse(activeId, out _))
            ActionButton("Reload activity", 653, 329, 193, () => StartCoroutine(LoadDetail(activeId)));
    }

    private void Submit(JObject command) { if (!busy) StartCoroutine(Execute(command)); }

    private void Draw(string title, string context, bool nodeTools = false)
    {
        foreach (Transform child in transform) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        Label(title, 24, 15, nodeTools && openNodeInformation != null ? 420 : 710, 51, 29).fontStyle = FontStyles.Bold;
        Label(context, 24, 67, 843, 36, 20, ArPanelTheme.Muted);
        Box(transform, "Header rule", 24, 106, 843, 2, ArPanelTheme.Border).GetComponent<Image>().raycastTarget = false;
        statusLabel = Label(status ?? "", 24, 388, 846, 58, 19, ArPanelTheme.Ice);
        ActionButton("Close", 754, 18, 114, Close, true);
        if (nodeTools && openNodeInformation != null)
        {
            ActionButton("Mechanical", 455, 18, 141, () => openNodeInformation(false));
            ActionButton("History", 610, 18, 130, () => openNodeInformation(true));
        }
    }

    private void Notice(string message)
    {
        status = message;
        if (statusLabel) statusLabel.text = message;
    }

    private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Rect(go.GetComponent<RectTransform>(), x, y, w, h);
        go.GetComponent<Image>().color = color;
        return go.GetComponent<RectTransform>();
    }

    private static void Rect(RectTransform rect, float x, float y, float w, float h)
    {
        ArPanelControls.SetRect(rect, x, y, w, h);
    }

    private TMP_Text Label(string value, float x, float y, float w, float h, int size, Color? color = null, Transform parent = null)
    {
        return ArPanelControls.Label(parent ? parent : transform, value, x, y, w, h, size, color);
    }

    private void ActionButton(string name, int x, int y, int width, Action action, bool close = false, Color? accent = null)
    {
        ArPanelControls.Button(transform, name, x, y, width, () => { if (!busy || close) action(); }, accent, 45);
    }

    private TMP_InputField Input(string placeholder, int limit)
    {
        var rect = Box(transform, "Field", 24, 131, 842, 101, ArPanelTheme.Background);
        var field = rect.gameObject.AddComponent<TMP_InputField>();
        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(rect, false);
        Rect(viewport, 12, 8, 818, 85);
        field.targetGraphic = rect.GetComponent<Image>();
        field.textViewport = viewport;
        field.textComponent = Label("", 0, 0, 818, 85, 21, null, viewport);
        field.placeholder = Label(placeholder, 0, 0, 818, 85, 21, ArPanelTheme.Muted, viewport);
        field.lineType = TMP_InputField.LineType.MultiLineNewline;
        field.characterLimit = limit;
        ArPanelTheme.InputStyle(field);
        return field;
    }
}
