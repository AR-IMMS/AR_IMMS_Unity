using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public sealed class ServerDashboardWindowManager : MonoBehaviour
{
    [Serializable]
    private sealed class MonitoringNodeMapping
    {
        public string unityNodeId;
        public string nodeCode;
        public string expectedNodeId;
        public string grafanaVariableValue;
        public string operatorRackId;
        public string operatorNodeId;
    }

    [SerializeField] private ServerDashboardView windowPrefab;
    [SerializeField] private GrafanaSampleAdapter telemetryAdapter;
    [Header("Live monitoring (disabled until the API and mappings are verified)")]
    [SerializeField] private bool useLiveMonitoringApi;
    [SerializeField] private string monitoringApiBaseUrl;
    [SerializeField] private MonitoringNodeMapping[] nodeMappings;
    [SerializeField] private float pollIntervalSeconds = 30f;
    [SerializeField] private int staleAfterSeconds = 300;
    [Header("Grafana dashboard (one verified variable value per node)")]
    [Tooltip("HTTPS Grafana dashboard URL, such as https://grafana.example/d/uid/server-metrics. No query string or token.")]
    [SerializeField] private string grafanaDashboardUrl;
    [Tooltip("Grafana variable name used by every panel to filter the selected node, for example host_id.")]
    [SerializeField] private string grafanaVariableName;
    [Header("Other web functions (AR-IMMS operator page)")]
    [Tooltip("Absolute HTTPS frontend URL containing both {RACK_ID} and {NODE_ID}. Keep empty until the deployed route is verified.")]
    [SerializeField] private string operatorPageUrlTemplate;
    [Tooltip("Verified HTTPS ticket investigation route containing {TICKET_ID}. The frontend resolves its linked incident after sign-in.")]
    [SerializeField] private string ticketInvestigationUrlTemplate;
    [Tooltip("Optional in-scene WebView adapter for Grafana and operator pages. Without it, either action opens the device browser.")]
    [SerializeField] private MonoBehaviour dashboardWebView;
    [SerializeField] private Transform spawnAnchor;
    [SerializeField] private Vector2 cascadeOffsetMetres = new(.12f, .08f);
    [SerializeField] private int maximumWindows = 8;

    private readonly Dictionary<string, ServerDashboardView> windows = new();
    private readonly Dictionary<string, Coroutine> polling = new();
    private readonly HashSet<string> requestsInFlight = new();
    private string accessToken;
    private int authRevision;
    private int focusOrder = 20;
    private bool rackVerified;
    private bool editorSample;
    private Action requestRackAccess;
    private RackQrStartup rackStartup;
    private ServerDashboardView pendingWork;
    private MaintenancePanel workPanel;
    private ServerDashboardView workOwner;
    private LocalGrafanaPanel localGrafana;
    private NodeInformationPanel nodeInformation;
    private ServerDashboardView informationOwner;
    private bool CanShowTelemetry => rackVerified || editorSample;
    private bool LiveMonitoring => rackVerified && useLiveMonitoringApi;

    public int WindowCount => windows.Count;

    // The human IAM sign-in flow supplies a short-lived token at runtime; never serialize it into the scene.
    public void SetAccessToken(string token)
    {
        accessToken = token;
        authRevision++;
        foreach (var view in windows.Values.Where(window => window && window.Node))
        {
            ConfigureDashboard(view);
            if (!LiveMonitoring) continue;
            if (string.IsNullOrWhiteSpace(token))
            {
                view.Node.MarkTelemetryUnavailable();
                view.DisplayLiveResult("Sign in is required for live monitoring.");
            }
            else RequestLiveRefresh(view);
        }
    }

    public void SetRackAccess(bool verified, Action requestAccess, bool sample = false)
    {
        requestRackAccess = requestAccess;
        if (rackVerified == verified && editorSample == sample) return;
        if (!verified && rackVerified)
        {
            CloseWork();
            CloseLocalGrafana();
            CloseNodeInformation();
        }
        rackVerified = verified;
        editorSample = sample;
        authRevision++;
        foreach (var routine in polling.Values) StopCoroutine(routine);
        polling.Clear();
        foreach (var view in windows.Values.Where(window => window && window.Node)) BindAccess(view);
        if (verified && pendingWork)
        {
            var requested = pendingWork;
            pendingWork = null;
            OpenMaintenance(requested);
        }
    }

    public ServerDashboardView OpenWindow(ServerNode node)
    {
        if (!node) return null;
        if (windows.TryGetValue(node.NodeId, out var existing) && existing)
        {
            if (LiveMonitoring) RequestLiveRefresh(existing);
            else if (CanShowTelemetry) existing.RefreshFromAdapter(false);
            FocusWindow(existing);
            return existing;
        }

        windows.Remove(node.NodeId);
        if (!windowPrefab)
        {
            Debug.LogError("Server dashboard window prefab is not assigned.", this);
            return null;
        }
        if (windows.Count >= maximumWindows)
        {
            Debug.LogWarning($"The dashboard window limit ({maximumWindows}) has been reached.", this);
            return null;
        }

        if (!telemetryAdapter)
            telemetryAdapter = FindAnyObjectByType<GrafanaSampleAdapter>(FindObjectsInactive.Include);

        var view = Instantiate(windowPrefab);
        view.name = $"ServerDashboard_{node.NodeId}";
        PlaceWindow(view, windows.Count);
        ConfigureInteraction(view);
        view.CloseRequested += CloseWindow;
        view.FocusRequested += FocusWindow;
        view.ConnectionRequested += ShowConnection;
        view.DashboardRequested += OpenDashboard;
        view.OperatorRequested += OpenOperator;
        view.MaintenanceRequested += OpenMaintenance;
        view.NodeInformationRequested += OpenNodeInformation;
        view.BindOverview(node);
        windows[node.NodeId] = view;
        BindAccess(view);
        node.SetHighlighted(true);
        FocusWindow(view);
        return view;
    }

    private void BindAccess(ServerDashboardView view)
    {
        if (CanShowTelemetry)
        {
            if (LiveMonitoring) view.Node.MarkTelemetryUnavailable();
            view.Bind(view.Node, telemetryAdapter, LiveMonitoring ? RequestLiveRefresh : null);
            if (LiveMonitoring) polling[view.Node.NodeId] = StartCoroutine(PollWindow(view));
        }
        else view.BindOverview(view.Node);
        ConfigureDashboard(view);
    }

    public ServerDashboardView GetWindow(string nodeId) =>
        nodeId != null && windows.TryGetValue(nodeId, out var view) ? view : null;

    public void CloseWindow(ServerDashboardView view)
    {
        if (!view) return;
        if (workOwner == view) CloseWork();
        if (informationOwner == view) CloseNodeInformation();
        if (pendingWork == view) pendingWork = null;
        if (view.Node && polling.Remove(view.Node.NodeId, out var routine)) StopCoroutine(routine);
        Unsubscribe(view);
        if (view.Node)
        {
            windows.Remove(view.Node.NodeId);
            view.Node.SetConnectionVisuals(false, false);
            view.Node.SetHighlighted(false);
        }
        Destroy(view.gameObject);

        var next = windows.Values.LastOrDefault(window => window);
        if (next) FocusWindow(next);
    }

    public void CloseAll()
    {
        CloseWork();
        foreach (var view in windows.Values.Where(view => view).ToArray()) CloseWindow(view);
        windows.Clear();
    }

    private void PlaceWindow(ServerDashboardView view, int slot)
    {
        var anchor = spawnAnchor ? spawnAnchor : transform;
        int column = slot % 3;
        int row = slot / 3;
        var position = anchor.position + anchor.right * (column * cascadeOffsetMetres.x) -
                       anchor.up * (row * cascadeOffsetMetres.y);
        view.transform.SetPositionAndRotation(position, anchor.rotation);
    }

    private static void ConfigureInteraction(ServerDashboardView view)
    {
        WorldSpacePanelDragHandle.EnablePanelInteraction(view.WindowRect);
        var dragSurface = view.HeaderDragSurface;
        if (dragSurface)
        {
            dragSurface.raycastTarget = true;
            var drag = dragSurface.GetComponent<WorldSpacePanelDragHandle>();
            if (!drag) drag = dragSurface.gameObject.AddComponent<WorldSpacePanelDragHandle>();
            drag.Configure(view.WindowRect);
        }

        var resizeSurface = view.ResizeHandle;
        if (resizeSurface)
        {
            var graphic = resizeSurface.GetComponent<Graphic>();
            if (graphic) graphic.raycastTarget = true;
            var resize = resizeSurface.GetComponent<WorldSpacePanelResizeHandle>();
            if (!resize) resize = resizeSurface.gameObject.AddComponent<WorldSpacePanelResizeHandle>();
            resize.Configure(view.WindowRect);
        }
    }

    private void FocusWindow(ServerDashboardView view)
    {
        if (!view) return;
        foreach (var window in windows.Values.Where(window => window))
        {
            window.SetFocused(window == view);
            if (window.Node) window.Node.SetHighlighted(window == view);
        }
        var canvas = view.GetComponent<Canvas>();
        if (canvas)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = ++focusOrder;
        }
    }

    private void ShowConnection(ServerDashboardView view, DashboardConnectionKind kind)
    {
        if (!view || !view.Node) return;
        foreach (var window in windows.Values.Where(window => window && window.Node))
            window.Node.SetConnectionVisuals(false, false);
        view.Node.SetConnectionVisuals(kind == DashboardConnectionKind.Network,
            kind == DashboardConnectionKind.Power);
    }

    private void Unsubscribe(ServerDashboardView view)
    {
        view.CloseRequested -= CloseWindow;
        view.FocusRequested -= FocusWindow;
        view.ConnectionRequested -= ShowConnection;
        view.DashboardRequested -= OpenDashboard;
        view.OperatorRequested -= OpenOperator;
        view.MaintenanceRequested -= OpenMaintenance;
        view.NodeInformationRequested -= OpenNodeInformation;
    }

    public bool TryGetDashboardUrl(ServerNode node, out string url, out string reason)
    {
        url = null;
        reason = null;
        if (!node)
        {
            reason = "No server is selected.";
            return false;
        }

        var mapping = nodeMappings?.FirstOrDefault(item =>
            item != null && string.Equals(item.unityNodeId, node.NodeId, StringComparison.Ordinal));
        if (mapping == null || string.IsNullOrWhiteSpace(mapping.grafanaVariableValue))
        {
            reason = $"Verified Grafana variable value is not configured for {node.NodeId}.";
            return false;
        }

        return TryBuildGrafanaDashboardUrl(grafanaDashboardUrl, grafanaVariableName,
            mapping.grafanaVariableValue, out url, out reason);
    }

    public bool TryGetOperatorUrl(ServerNode node, out string url, out string reason)
    {
        url = null;
        reason = null;
        if (!node)
        {
            reason = "No server is selected.";
            return false;
        }
        var mapping = nodeMappings?.FirstOrDefault(item =>
            item != null && string.Equals(item.unityNodeId, node.NodeId, StringComparison.Ordinal));
        if (mapping == null || string.IsNullOrWhiteSpace(mapping.operatorRackId) ||
            string.IsNullOrWhiteSpace(mapping.operatorNodeId))
        {
            reason = $"Verified AR-IMMS operator rack/node IDs are not configured for {node.NodeId}.";
            return false;
        }

        return TryBuildDashboardUrl(operatorPageUrlTemplate, mapping.operatorRackId,
            mapping.operatorNodeId, out url, out reason);
    }

    public static bool TryBuildGrafanaDashboardUrl(string dashboardUrl, string variableName,
        string variableValue, out string url, out string reason)
    {
        url = null;
        reason = null;
        if (!Uri.TryCreate(dashboardUrl, UriKind.Absolute, out var parsed) ||
            !IsGrafanaDestination(parsed) || !parsed.AbsolutePath.Contains("/d/") ||
            parsed.AbsolutePath.EndsWith("/d/", StringComparison.Ordinal) ||
            !string.IsNullOrEmpty(parsed.UserInfo) || !string.IsNullOrEmpty(parsed.Query) ||
            !string.IsNullOrEmpty(parsed.Fragment))
        {
            reason = "Configure a plain HTTPS Grafana /d/ dashboard URL without credentials or query parameters.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(variableName) ||
            variableName.Any(c => !char.IsLetterOrDigit(c) && c != '_' && c != '-') ||
            string.IsNullOrWhiteSpace(variableValue))
        {
            reason = "Configure a Grafana variable name and a verified value for this node.";
            return false;
        }
        url = parsed.AbsoluteUri.TrimEnd('/') + "?var-" + Uri.EscapeDataString(variableName) +
            "=" + Uri.EscapeDataString(variableValue) + "&kiosk";
        return true;
    }

    private static bool IsGrafanaDestination(Uri uri)
    {
#if UNITY_EDITOR || (UNITY_ANDROID && DEVELOPMENT_BUILD)
        if (LocalGrafanaPanel.IsLocalDashboard(uri)) return true;
#endif
        return uri.Scheme == Uri.UriSchemeHttps;
    }

    public static bool TryBuildDashboardUrl(string template, string rackId, string nodeId,
        out string url, out string reason)
    {
        url = null;
        reason = null;
        if (string.IsNullOrWhiteSpace(template) || !template.Contains("{RACK_ID}") ||
            !template.Contains("{NODE_ID}"))
        {
            reason = "AR-IMMS operator-page URL template must contain {RACK_ID} and {NODE_ID}.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(rackId) || string.IsNullOrWhiteSpace(nodeId))
        {
            reason = "Verified AR-IMMS operator rack and node IDs are required.";
            return false;
        }

        string candidate = template
            .Replace("{RACK_ID}", Uri.EscapeDataString(rackId))
            .Replace("{NODE_ID}", Uri.EscapeDataString(nodeId));
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var parsed) ||
            parsed.Scheme != Uri.UriSchemeHttps)
        {
            reason = "AR-IMMS operator-page URL must be an absolute HTTPS URL.";
            return false;
        }
        if (!string.IsNullOrEmpty(parsed.UserInfo) || !string.IsNullOrEmpty(parsed.Query) ||
            !string.IsNullOrEmpty(parsed.Fragment))
        {
            reason = "Credentials, query strings, and fragments are not allowed in the operator-page URL.";
            return false;
        }

        url = parsed.AbsoluteUri;
        return true;
    }

    private void ConfigureDashboard(ServerDashboardView view)
    {
        if (!view || !view.Node) return;
        view.SetMaintenanceAvailable(!editorSample && requestRackAccess != null, rackVerified);
        if (!rackVerified)
        {
            view.SetDashboardAvailability(false, "Verify the rack to open Grafana.");
            view.SetOperatorAvailability(!editorSample && requestRackAccess != null,
                string.IsNullOrEmpty(accessToken) ? "SIGN IN" : "VERIFY RACK");
            return;
        }
        bool urlReady = TryGetDashboardUrl(view.Node, out _, out string reason);
        view.SetDashboardAvailability(urlReady, reason);
        view.SetOperatorAvailability(TryGetOperatorUrl(view.Node, out _, out _));
    }

    private void OpenMaintenance(ServerDashboardView view)
    {
        if (!view || !view.Node || editorSample) return;
        if (!rackVerified)
        {
            pendingWork = view;
            requestRackAccess?.Invoke();
            return;
        }
        CloseWork();
        CloseLocalGrafana();
        CloseNodeInformation();
        if (!rackStartup) rackStartup = FindAnyObjectByType<RackQrStartup>();
        if (!rackStartup) return;
        workPanel = MaintenancePanel.Open(view, rackStartup, history => OpenNodeInformation(view, history));
        workOwner = view;
        FocusWindow(view);
    }

    private void CloseWork()
    {
        pendingWork = null;
        if (workPanel) workPanel.Close();
        workPanel = null;
        workOwner = null;
    }

    private void OpenNodeInformation(ServerDashboardView view, bool history)
    {
        if (!view || !view.Node) return;
        CloseNodeInformation();
        CloseLocalGrafana();
        if (!rackStartup) rackStartup = FindAnyObjectByType<RackQrStartup>();
        FocusWindow(view);
        nodeInformation = NodeInformationPanel.Open(view, rackStartup, history, requestRackAccess,
            ticket => OpenTicketInvestigation(view, ticket));
        informationOwner = view;
    }

    private void CloseNodeInformation()
    {
        if (nodeInformation) nodeInformation.Close();
        nodeInformation = null;
        informationOwner = null;
    }

    private bool OpenTicketInvestigation(ServerDashboardView view, long ticketId)
    {
        const string placeholder = "{TICKET_ID}";
        if (!rackVerified || ticketId < 1 || string.IsNullOrWhiteSpace(ticketInvestigationUrlTemplate) ||
            !ticketInvestigationUrlTemplate.Contains(placeholder, StringComparison.Ordinal)) return false;
        var url = ticketInvestigationUrlTemplate.Replace(placeholder, ticketId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed) || parsed.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(parsed.Host) || !string.IsNullOrEmpty(parsed.UserInfo) ||
            !string.IsNullOrEmpty(parsed.Query) || !string.IsNullOrEmpty(parsed.Fragment)) return false;
        OpenWebPage(view, parsed.AbsoluteUri, "ticket investigation");
        return true;
    }

    private void OpenDashboard(ServerDashboardView view)
    {
        if (!rackVerified || !view || !view.Node) return;
        if (!TryGetDashboardUrl(view.Node, out string url, out string reason))
        {
            view.DisplayLiveResult(reason);
            return;
        }

        if (LocalGrafanaPanel.IsLocalDashboard(new Uri(url)))
        {
            CloseWork();
            CloseLocalGrafana();
            CloseNodeInformation();
            FocusWindow(view);
            localGrafana = LocalGrafanaPanel.Open(view, url);
        }
        else OpenWebPage(view, url, "Grafana dashboard");
    }

    private void CloseLocalGrafana()
    {
        if (localGrafana) localGrafana.Close();
        localGrafana = null;
    }

    private void OpenOperator(ServerDashboardView view)
    {
        if (!view || !view.Node) return;
        if (!rackVerified)
        {
            requestRackAccess?.Invoke();
            return;
        }
        if (!TryGetOperatorUrl(view.Node, out string url, out string reason))
        {
            view.DisplayLiveResult(reason);
            return;
        }
        OpenWebPage(view, url, "AR-IMMS operator page");
    }

    private void OpenWebPage(ServerDashboardView view, string url, string pageName)
    {
        var webView = dashboardWebView as IServerDashboardWebView;
        if (webView == null || !webView.IsAvailable)
        {
            // shortcut: The device browser leaves the XR scene; use a Vuplex adapter when its SDK is installed.
            Application.OpenURL(url);
            view.DisplayLiveResult($"Opening {pageName} in the device browser.");
            return;
        }

        view.DisplayLiveResult(webView.TryOpen(url, out string error)
            ? $"Opening {pageName} for verified node {view.Node.NodeId}."
            : error);
    }

    private void OnDestroy()
    {
        CloseWork();
        CloseLocalGrafana();
        CloseNodeInformation();
        foreach (var routine in polling.Values) if (routine != null) StopCoroutine(routine);
        polling.Clear();
        foreach (var view in windows.Values.Where(view => view))
        {
            Unsubscribe(view);
            if (view.Node)
            {
                view.Node.SetConnectionVisuals(false, false);
                view.Node.SetHighlighted(false);
            }
        }
        windows.Clear();
    }

    private IEnumerator PollWindow(ServerDashboardView view)
    {
        while (view && view.Node)
        {
            RequestLiveRefresh(view);
            yield return new WaitForSecondsRealtime(Mathf.Max(5f, pollIntervalSeconds));
        }
    }

    private void RequestLiveRefresh(ServerDashboardView view)
    {
        if (!LiveMonitoring || string.IsNullOrEmpty(accessToken) || !view || !view.Node ||
            !requestsInFlight.Add(view.Node.NodeId)) return;
        StartCoroutine(FetchLive(view));
    }

    private IEnumerator FetchLive(ServerDashboardView view)
    {
        var node = view.Node;
        int requestAuthRevision = authRevision;
        var mapping = nodeMappings?.FirstOrDefault(item => item != null && item.unityNodeId == node.NodeId);
        ServerTelemetrySnapshot snapshot = null;
        string message = null;
        yield return MonitoringApiClient.Fetch(monitoringApiBaseUrl, mapping?.nodeCode,
            mapping?.expectedNodeId, accessToken, node.NodeId, node.Hostname,
            staleAfterSeconds, (result, error) => { snapshot = result; message = error; });

        requestsInFlight.Remove(node.NodeId);
        if (!LiveMonitoring || !view || !node || GetWindow(node.NodeId) != view) yield break;
        if (requestAuthRevision != authRevision)
        {
            if (!string.IsNullOrWhiteSpace(accessToken)) RequestLiveRefresh(view);
            yield break;
        }
        if (snapshot != null) node.ApplyTelemetry(snapshot);
        else node.MarkTelemetryUnavailable();
        view.DisplayLiveResult(message);
    }

#if UNITY_EDITOR
    [ContextMenu("Validate Live Monitoring Contract")]
    private void ValidateLiveMonitoringContract()
    {
        var overview = Newtonsoft.Json.Linq.JObject.Parse(
            "{\"data\":{\"node\":{\"nodeId\":\"asset-01\",\"status\":\"healthy\",\"collector\":{\"status\":\"ONLINE\"}}}}");
        var metrics = Newtonsoft.Json.Linq.JObject.Parse(
            "{\"data\":{\"nodeId\":\"asset-01\",\"seedWindow\":{\"timestamps\":[\"2026-11-13T10:00:00Z\"],\"nodeMetrics\":{\"cpuUsagePct\":[32],\"memoryUsagePct\":[54],\"cpuTemperatureC\":[43]}},\"chartWindow\":{\"timestamps\":[\"2026-11-13T09:59:00Z\",\"2026-11-13T10:00:00Z\"],\"nodeMetrics\":{\"cpuUsagePct\":[28,32],\"memoryUsagePct\":[51,54],\"cpuTemperatureC\":[41,43]}}}}");
        var now = new System.DateTime(2026, 11, 13, 10, 0, 20, System.DateTimeKind.Utc);
        Debug.Assert(MonitoringApiClient.TryParse(overview, metrics, "asset-01", "node-01",
            "worker-01", 300, now, out var fresh, out _) && fresh.Status == "Healthy" &&
            fresh.History.Count == 2 && fresh.History[0].CpuPercent == 28f &&
            fresh.History[1].CpuPercent == 32f);
        Debug.Assert(MonitoringApiClient.TryParse(overview, metrics, "asset-01", "node-01",
            "worker-01", 300, now.AddMinutes(6), out var stale, out _) && stale.Status == "Stale");
        Debug.Assert(!MonitoringApiClient.TryParse(overview, metrics, "wrong-asset", "node-01",
            "worker-01", 300, now, out _, out _));
    }

    [ContextMenu("Validate Dashboard Window Manager")]
    private void ValidateManager()
    {
        Debug.Assert(windowPrefab, "The dashboard window prefab is required.", this);
        Debug.Assert(maximumWindows >= 1, "At least one dashboard window must be allowed.", this);
        Debug.Assert(TryBuildDashboardUrl(
            "https://operator.example/monitoring/{RACK_ID}/{NODE_ID}",
            "rack A/01", "asset B/02", out var url, out _) &&
            url.EndsWith("/rack%20A%2F01/asset%20B%2F02"),
            "AR-IMMS operator route IDs must be URL encoded.", this);
        Debug.Assert(!TryBuildDashboardUrl("https://operator.example/monitoring/{NODE_ID}",
            "rack-01", "asset-01", out _, out _),
            "A template without both route identifiers must be rejected.", this);
        Debug.Assert(!TryBuildDashboardUrl("http://operator.example/monitoring/{RACK_ID}/{NODE_ID}",
            "rack-01", "asset-01", out _, out _), "Non-HTTPS operator URLs must be rejected.", this);
        Debug.Assert(!TryBuildDashboardUrl(
            "https://operator.example/monitoring/{RACK_ID}/{NODE_ID}?token=secret",
            "rack-01", "asset-01", out _, out _),
            "Operator URLs containing query credentials must be rejected.", this);
    }
#endif
}
