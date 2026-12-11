using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [SerializeField] private GameObject serverInfoPanel;
    [SerializeField] private ServerNode serverNode;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private TMP_Text metricsText;
    [SerializeField] private TMP_Text supportLabelText;
    [SerializeField] private TMP_Text supportText;
    [SerializeField] private Button refreshButton;
    [SerializeField] private Button diagnosticButton;
    [SerializeField] private Button maintenanceButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button networkButton;
    [SerializeField] private Button powerButton;
    [SerializeField] private GrafanaSampleAdapter telemetryAdapter;

    private ServerNode highlightedServer;

    private void Awake()
    {
        if (!serverInfoPanel || !serverNode || !titleText || !statusText || !metricsText ||
            !supportLabelText || !supportText || !refreshButton || !diagnosticButton ||
            !maintenanceButton || !closeButton || !networkButton || !powerButton)
        {
            Debug.LogError("Server information UI is not fully configured.", this);
            enabled = false;
            return;
        }

        var panelImage = serverInfoPanel.transform.Find("InteractivePanel")?.GetComponent<Image>();
        ArPanelTheme.SurfaceStyle(panelImage ? panelImage : serverInfoPanel.GetComponent<Image>(), ArPanelTheme.Card, true);
        titleText.color = metricsText.color = supportText.color = ArPanelTheme.Foreground;
        titleText.fontStyle |= FontStyles.Bold;
        supportLabelText.color = ArPanelTheme.Cyan;
        foreach (var button in new[] { refreshButton, diagnosticButton, maintenanceButton, closeButton, networkButton, powerButton })
            ArPanelTheme.ButtonStyle(button);

        refreshButton.onClick.AddListener(RefreshTelemetry);
        diagnosticButton.onClick.AddListener(RunDiagnostic);
        maintenanceButton.onClick.AddListener(ApplyMaintenance);
        closeButton.onClick.AddListener(HideServerInfo);
        networkButton.onClick.AddListener(ShowNetworkInfo);
        powerButton.onClick.AddListener(ShowPowerInfo);
        RefreshView();
    }

    private void OnDestroy()
    {
        highlightedServer?.SetHighlighted(false);
        refreshButton?.onClick.RemoveListener(RefreshTelemetry);
        diagnosticButton?.onClick.RemoveListener(RunDiagnostic);
        maintenanceButton?.onClick.RemoveListener(ApplyMaintenance);
        closeButton?.onClick.RemoveListener(HideServerInfo);
        networkButton?.onClick.RemoveListener(ShowNetworkInfo);
        powerButton?.onClick.RemoveListener(ShowPowerInfo);
    }

    public void ShowServerInfo()
    {
        ShowServerInfo(serverNode);
    }

    public void ShowServerInfo(ServerNode selectedServer)
    {
        if (selectedServer)
        {
            highlightedServer?.SetConnectionVisuals(false, false);
            highlightedServer?.SetHighlighted(false);
            serverNode = selectedServer;
            highlightedServer = selectedServer;
            highlightedServer.SetHighlighted(true);
            highlightedServer.SetConnectionVisuals(false, false);
        }
        serverInfoPanel.SetActive(true);
        ApplySavedTelemetry();
        RefreshView();
    }

    public void HideServerInfo()
    {
        highlightedServer?.SetConnectionVisuals(false, false);
        highlightedServer?.SetHighlighted(false);
        highlightedServer = null;
        serverInfoPanel.SetActive(false);
    }

    public void RefreshTelemetry()
    {
        telemetryAdapter?.Reload();
        ApplySavedTelemetry();
        RefreshView();
    }

    public void RunDiagnostic()
    {
        supportLabelText.text = "DIAGNOSTIC RESULT";
        supportText.text = serverNode.Diagnose();
        RefreshView();
    }

    public void ApplyMaintenance()
    {
        serverNode.ApplyMaintenance();
        supportLabelText.text = "MAINTENANCE RESULT";
        supportText.text = "Maintenance simulated: load reduced and cooling restored.";
        RefreshView();
    }

    public void ShowNetworkInfo()
    {
        serverNode.SetConnectionVisuals(true, false);
        supportLabelText.text = "NETWORK CONNECTION";
        supportText.text =
            $"Switch   {serverNode.NetworkSwitch}\n" +
            $"Port     {serverNode.NetworkPort}\n" +
            $"Link     {serverNode.NetworkSpeed} / Active\n" +
            $"VLAN     {serverNode.NetworkVlan}";
    }

    public void ShowPowerInfo()
    {
        serverNode.SetConnectionVisuals(false, true);
        supportLabelText.text = "POWER CONNECTION";
        supportText.text =
            $"Source   {serverNode.PowerSource}\n" +
            $"Outlet   {serverNode.PowerOutlet}\n" +
            $"Feed     {serverNode.PowerFeed}\n" +
            $"Draw     {serverNode.PowerDraw:0} W";
    }

    private void RefreshView()
    {
        titleText.text = $"SERVER  {serverNode.Hostname}";
        statusText.text = $"STATUS  {serverNode.Status}";
        statusText.color = serverNode.Status == "Critical"
            ? ArPanelTheme.Critical
            : serverNode.Status == "Warning"
                ? ArPanelTheme.Amber
                : serverNode.Status == "Missing" || serverNode.Status == "Stale"
                    ? ArPanelTheme.Muted
                    : ArPanelTheme.Green;
        metricsText.text =
            $"Node ID       {serverNode.NodeId}\n" +
            $"CPU           {FormatMetric(serverNode.Cpu, "%")}\n" +
            $"Memory        {FormatMetric(serverNode.Memory, "%")}\n" +
            $"Temperature   {FormatMetric(serverNode.Temperature, "\u00b0C")}\n" +
            $"Updated       {serverNode.TelemetryTimestamp}";
    }

    private void ApplySavedTelemetry()
    {
        supportLabelText.text = "GRAFANA SAMPLE";
        if (!telemetryAdapter)
        {
            supportText.text = "Grafana adapter is not assigned.";
            return;
        }

        telemetryAdapter.TryApply(serverNode, out var message);
        supportText.text = string.IsNullOrWhiteSpace(message) ? telemetryAdapter.LoadError : message;
    }

    private static string FormatMetric(float value, string unit) =>
        float.IsNaN(value) ? "\u2014" : $"{value:0}{unit}";
}
