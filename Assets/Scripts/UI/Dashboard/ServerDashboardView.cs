using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum DashboardConnectionKind
{
    Network,
    Power
}

public sealed class ServerDashboardView : MonoBehaviour, IPointerDownHandler
{
    [Serializable]
    private sealed class MetricView
    {
        public TMP_Text value;
        public TMP_Text note;
        public RectTransform fill;
        public Image accent;
    }

    [SerializeField] private RectTransform windowRect;
    [SerializeField] private Graphic headerDragSurface;
    [SerializeField] private RectTransform resizeHandle;
    [SerializeField] private Outline focusOutline;
    [SerializeField] private TMP_Text hostnameText;
    [SerializeField] private TMP_Text nodeText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Image statusBackground;
    [SerializeField] private TMP_Text updatedText;
    [SerializeField] private TMP_Text contextText;
    [SerializeField] private MetricView cpuMetric;
    [SerializeField] private MetricView memoryMetric;
    [SerializeField] private MetricView temperatureMetric;
    [SerializeField] private Button refreshButton;
    [SerializeField] private Button dashboardButton;
    private Button operatorButton;
    private Button maintenanceButton;
    [SerializeField] private Button networkButton;
    [SerializeField] private Button powerButton;
    [SerializeField] private Button closeButton;

    public event Action<ServerDashboardView> CloseRequested;
    public event Action<ServerDashboardView> FocusRequested;
    public event Action<ServerDashboardView, DashboardConnectionKind> ConnectionRequested;
    public event Action<ServerDashboardView> DashboardRequested;
    public event Action<ServerDashboardView> OperatorRequested;
    public event Action<ServerDashboardView> MaintenanceRequested;
    public event Action<ServerDashboardView, bool> NodeInformationRequested;

    public ServerNode Node { get; private set; }
    public RectTransform WindowRect => windowRect;
    public Graphic HeaderDragSurface => headerDragSurface;
    public RectTransform ResizeHandle => resizeHandle;
    public bool DashboardAvailable => dashboardButton && dashboardButton.interactable;
    public string DashboardUnavailableReason { get; private set; }

    private GrafanaSampleAdapter adapter;
    private Action<ServerDashboardView> liveRefresh;
    private ServerDashboardTrendGraphic trends;
    private TMP_Text historyText;
    private TMP_Text footerText;

    private void Awake()
    {
        footerText = transform.Find("Footer")?.GetComponent<TMP_Text>();
        ApplyTheme();
        var sample = transform.Find("SampleContext");
        if (sample)
        {
            ArPanelTheme.SurfaceStyle(sample.GetComponent<Image>(), ArPanelTheme.Surface, true);
            var chart = sample.Find("TelemetryTrends")?.gameObject;
            if (!chart)
            {
                chart = new GameObject("TelemetryTrends", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(ServerDashboardTrendGraphic));
                chart.transform.SetParent(sample, false);
                chart.transform.SetAsFirstSibling();
                var chartRect = chart.GetComponent<RectTransform>();
                chartRect.anchorMin = Vector2.zero;
                chartRect.anchorMax = Vector2.one;
                chartRect.offsetMin = Vector2.zero;
                chartRect.offsetMax = Vector2.zero;
            }
            trends = chart.GetComponent<ServerDashboardTrendGraphic>();
            trends.raycastTarget = false;

            var label = sample.Find("SampleLabel")?.GetComponent<TMP_Text>();
            if (label)
            {
                label.text = "CPU / HISTORY";
                label.color = ArPanelTheme.Cyan;
                SetTextRect(label, 22, -9, 276, -34);
                var memoryLabel = sample.Find("MemoryHistoryLabel")?.GetComponent<TMP_Text>();
                if (!memoryLabel) memoryLabel = Instantiate(label, sample);
                memoryLabel.name = "MemoryHistoryLabel";
                memoryLabel.text = "MEMORY / HISTORY";
                memoryLabel.color = ArPanelTheme.Green;
                SetTextRect(memoryLabel, 318, -9, 576, -34);
                var temperatureLabel = sample.Find("TemperatureHistoryLabel")?.GetComponent<TMP_Text>();
                if (!temperatureLabel) temperatureLabel = Instantiate(label, sample);
                temperatureLabel.name = "TemperatureHistoryLabel";
                temperatureLabel.text = "TEMPERATURE / HISTORY";
                temperatureLabel.color = ArPanelTheme.Amber;
                SetTextRect(temperatureLabel, 618, -9, 880, -34);
            }
            SetTextRect(updatedText, 22, -111, 620, -133);
            historyText = sample.Find("HistoryNote")?.GetComponent<TMP_Text>();
            if (historyText) historyText.color = ArPanelTheme.Muted;
            SetTextRect(historyText, 660, -111, 880, -133);
        }
        refreshButton?.onClick.AddListener(Reload);
        if (dashboardButton)
        {
            SetTextRect(contextText, 22, -467, 888, -513);
            AddAction("Mechanical", 22, 123, () => NodeInformationRequested?.Invoke(this, false));
            AddAction("History", 155, 97, () => NodeInformationRequested?.Invoke(this, true));
            PlaceAction(dashboardButton, 262, 112);
            PlaceAction(networkButton, 384, 99);
            PlaceAction(powerButton, 493, 90);
            operatorButton = AddAction("OPERATOR N/A", 593, 124, RequestOperator);
            operatorButton.interactable = false;
            maintenanceButton = AddAction("MAINTENANCE", 727, 155, () => MaintenanceRequested?.Invoke(this));
            ArPanelTheme.ButtonStyle(maintenanceButton, ArPanelTheme.Cyan);
            SetMaintenanceAvailable(false, false);
        }
        dashboardButton?.onClick.AddListener(RequestDashboard);
        networkButton?.onClick.AddListener(ShowNetwork);
        powerButton?.onClick.AddListener(ShowPower);
        closeButton?.onClick.AddListener(RequestClose);
    }

    private Button AddAction(string label, float x, float width, UnityEngine.Events.UnityAction action)
    {
        var button = Instantiate(dashboardButton, dashboardButton.transform.parent);
        button.name = label;
        button.onClick = new Button.ButtonClickedEvent();
        button.interactable = true;
        var text = button.GetComponentInChildren<TMP_Text>(true);
        if (text) text.text = label;
        PlaceAction(button, x, width);
        button.onClick.AddListener(action);
        return button;
    }

    private static void PlaceAction(Button button, float x, float width)
    {
        if (button) ArPanelControls.SetRect(button.GetComponent<RectTransform>(), x, 517, width, 44);
    }

    private void ApplyTheme()
    {
        ArPanelTheme.SurfaceStyle(GetComponent<Image>(), ArPanelTheme.Card, true);
        ArPanelTheme.SurfaceStyle(headerDragSurface as Image, ArPanelTheme.Surface, true);
        ArPanelTheme.SurfaceStyle(statusBackground, ArPanelTheme.Raised);
        if (resizeHandle)
        {
            ArPanelTheme.SurfaceStyle(resizeHandle.GetComponent<Image>(), ArPanelTheme.Raised, true);
            ArPanelTheme.TextStyle(resizeHandle, "ResizeGlyph", ArPanelTheme.Ice);
        }
        if (hostnameText) hostnameText.color = ArPanelTheme.Foreground;
        if (updatedText) updatedText.color = ArPanelTheme.Foreground;
        if (nodeText) nodeText.color = ArPanelTheme.Ice;
        if (contextText) contextText.color = ArPanelTheme.Muted;
        if (footerText) footerText.color = ArPanelTheme.Muted;
        foreach (var button in new[] { refreshButton, dashboardButton, networkButton, powerButton, closeButton })
            ArPanelTheme.ButtonStyle(button);
        foreach (var metric in new[] { cpuMetric, memoryMetric, temperatureMetric })
        {
            if (metric?.value == null) continue;
            var card = metric.value.transform.parent;
            ArPanelTheme.SurfaceStyle(card.GetComponent<Image>(), ArPanelTheme.Surface, true);
            ArPanelTheme.TextStyle(card, "Label", ArPanelTheme.Muted, true);
            if (metric.note) metric.note.color = ArPanelTheme.Muted;
            metric.value.color = ArPanelTheme.Foreground;
            var track = card.Find("Track")?.GetComponent<Image>();
            if (track) track.color = ArPanelTheme.Raised;
        }
    }

    private void OnDestroy()
    {
        refreshButton?.onClick.RemoveListener(Reload);
        dashboardButton?.onClick.RemoveListener(RequestDashboard);
        operatorButton?.onClick.RemoveListener(RequestOperator);
        networkButton?.onClick.RemoveListener(ShowNetwork);
        powerButton?.onClick.RemoveListener(ShowPower);
        closeButton?.onClick.RemoveListener(RequestClose);
    }

    public void Bind(ServerNode serverNode, GrafanaSampleAdapter telemetryAdapter,
        Action<ServerDashboardView> requestLiveRefresh = null)
    {
        Node = serverNode;
        adapter = telemetryAdapter;
        liveRefresh = requestLiveRefresh;
        if (refreshButton) refreshButton.interactable = true;
        if (footerText) footerText.text = liveRefresh == null
            ? "SAVED GRAFANA FRAME  /  SAMPLE DATA"
            : "AR-IMMS LIVE  /  PERIODIC REFRESH";
        if (liveRefresh == null) RefreshFromAdapter(false);
        else DisplayLiveResult("Waiting for live monitoring data.");
    }

    public void BindOverview(ServerNode serverNode)
    {
        Node = serverNode;
        adapter = null;
        liveRefresh = null;
        hostnameText.text = Node.Hostname.ToUpperInvariant();
        nodeText.text = $"{Node.NodeId}  /  RACK OVERVIEW";
        statusText.text = "OVERVIEW";
        ApplyStatus(ArPanelTheme.Offline);
        contextText.text = $"MODEL CONNECTIONS  /  {Node.NetworkSwitch} {Node.NetworkPort}  /  {Node.PowerSource} {Node.PowerOutlet}";
        updatedText.text = "SIGN IN FOR MONITORING";
        if (historyText) historyText.text = "";
        if (trends) trends.SetSamples(null, true);
        SetMetric(cpuMetric, float.NaN, "%", "", true);
        SetMetric(memoryMetric, float.NaN, "%", "", true);
        SetMetric(temperatureMetric, float.NaN, "°C", "", true);
        if (refreshButton) refreshButton.interactable = false;
        if (footerText) footerText.text = "LOCAL RACK MODEL  /  LIVE DATA LOCKED";
    }

    public bool RefreshFromAdapter(bool reload)
    {
        if (!Node || !adapter)
        {
            contextText.text = !Node ? "No server is bound." : "Telemetry adapter is unavailable.";
            return false;
        }

        if (reload) adapter.Reload();
        bool applied = adapter.TryApply(Node, out string message);
        contextText.text = message;
        RefreshView();
        return applied;
    }

    public void SetFocused(bool focused)
    {
        if (focusOutline) focusOutline.effectColor = focused ? ArPanelTheme.Cyan : ArPanelTheme.Border;
    }

    public void OnPointerDown(PointerEventData eventData) => FocusRequested?.Invoke(this);

    public void DisplayLiveResult(string message)
    {
        contextText.text = message;
        RefreshView();
    }

    public void SetDashboardAvailability(bool available, string reason)
    {
        DashboardUnavailableReason = available ? null : reason;
        if (!dashboardButton) return;
        dashboardButton.interactable = available;
        var label = dashboardButton.GetComponentInChildren<TMP_Text>(true);
        if (label) label.text = available ? "GRAFANA" : "GRAFANA N/A";
    }

    public void SetOperatorAvailability(bool available, string actionLabel = null)
    {
        if (!operatorButton) return;
        operatorButton.interactable = available;
        var label = operatorButton.GetComponentInChildren<TMP_Text>(true);
        if (label) label.text = available ? actionLabel ?? "OPERATOR" : "OPERATOR N/A";
    }

    public void SetMaintenanceAvailable(bool visible, bool verified)
    {
        if (!maintenanceButton) return;
        maintenanceButton.gameObject.SetActive(visible);
        maintenanceButton.interactable = visible;
        var label = maintenanceButton.GetComponentInChildren<TMP_Text>(true);
        if (label) label.text = verified ? "MAINTENANCE" : "WORK / SIGN IN";
    }

    private void Reload()
    {
        if (liveRefresh != null) liveRefresh(this);
        else RefreshFromAdapter(true);
    }

    private void RequestDashboard()
    {
        if (DashboardAvailable) DashboardRequested?.Invoke(this);
    }

    private void RequestOperator()
    {
        if (operatorButton && operatorButton.interactable) OperatorRequested?.Invoke(this);
    }

    private void ShowNetwork()
    {
        if (!Node) return;
        contextText.text = $"{Node.NetworkSwitch}  /  {Node.NetworkPort}  /  {Node.NetworkSpeed}  /  VLAN {Node.NetworkVlan}";
        ConnectionRequested?.Invoke(this, DashboardConnectionKind.Network);
    }

    private void ShowPower()
    {
        if (!Node) return;
        contextText.text = $"{Node.PowerSource}  /  {Node.PowerOutlet}  /  {Node.PowerFeed}  /  {Node.PowerDraw:0} W";
        ConnectionRequested?.Invoke(this, DashboardConnectionKind.Power);
    }

    private void RequestClose()
    {
        if (CloseRequested != null) CloseRequested(this);
        else gameObject.SetActive(false);
    }

    private void RefreshView()
    {
        if (!Node) return;
        hostnameText.text = Node.Hostname.ToUpperInvariant();
        nodeText.text = $"{Node.NodeId}  /  DATACENTER TELEMETRY";
        statusText.text = Node.Status.ToUpperInvariant();
        ApplyStatus(StatusColor(Node.Status));
        updatedText.text = $"UPDATED  {Node.TelemetryTimestamp}";

        bool unavailable = Node.Status == "Stale" || Node.Status == "Missing" ||
                           Node.Status == "Unknown" || Node.Status == "Unavailable";
        SetMetric(cpuMetric, Node.Cpu, "%", "WARN 85  /  CRIT 95", unavailable);
        SetMetric(memoryMetric, Node.Memory, "%", "WARN 85  /  CRIT 95", unavailable);
        SetMetric(temperatureMetric, Node.Temperature, "°C", "WARN 70  /  CRIT 80", unavailable);
        if (trends) trends.SetSamples(Node.History, unavailable);
        if (historyText) historyText.text = Node.History.Count < 2
            ? "WAITING FOR TREND"
            : $"{Node.History.Count} SAMPLES";
    }

    private static void SetTextRect(TMP_Text text, float left, float top, float right, float bottom)
    {
        if (!text) return;
        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(left, top);
        rect.sizeDelta = new Vector2(right - left, top - bottom);
    }

    private static void SetMetric(MetricView metric, float value, string unit,
        string thresholds, bool unavailable)
    {
        bool missing = float.IsNaN(value);
        metric.value.text = missing ? "—" : $"{value:0}{unit}";
        metric.note.text = missing ? "NO DATA" : unavailable ? "DATA UNVERIFIED" : thresholds;
        metric.fill.anchorMax = new Vector2(missing ? 0f : Mathf.Clamp01(value / 100f), 1f);
        metric.accent.color = missing || unavailable ? ArPanelTheme.Offline : MetricColor(value, unit);
    }

    private static Color MetricColor(float value, string unit)
    {
        float warning = unit == "°C" ? 70f : 85f;
        float critical = unit == "°C" ? 80f : 95f;
        if (value >= critical) return ArPanelTheme.Critical;
        return value >= warning ? ArPanelTheme.Amber : ArPanelTheme.Green;
    }

    private static Color StatusColor(string status)
    {
        if (string.Equals(status, "Critical", StringComparison.OrdinalIgnoreCase)) return ArPanelTheme.Critical;
        if (string.Equals(status, "Warning", StringComparison.OrdinalIgnoreCase)) return ArPanelTheme.Amber;
        if (string.Equals(status, "Healthy", StringComparison.OrdinalIgnoreCase)) return ArPanelTheme.Green;
        return ArPanelTheme.Offline;
    }

    private void ApplyStatus(Color color)
    {
        statusBackground.color = Color.Lerp(ArPanelTheme.Surface, color, .14f);
        statusText.color = color == ArPanelTheme.Offline ? ArPanelTheme.Muted : color;
    }

#if UNITY_EDITOR
    [ContextMenu("Validate Dashboard View")]
    private void ValidateView()
    {
        Debug.Assert(windowRect && headerDragSurface && resizeHandle && focusOutline, "Dashboard window chrome is incomplete.", this);
        Debug.Assert(hostnameText && nodeText && statusText && statusBackground && updatedText && contextText, "Dashboard text is incomplete.", this);
        Debug.Assert(cpuMetric?.value && memoryMetric?.value && temperatureMetric?.value, "Dashboard metric cards are incomplete.", this);
        Debug.Assert(refreshButton && dashboardButton && networkButton && powerButton && closeButton, "Dashboard actions are incomplete.", this);
    }
#endif
}
