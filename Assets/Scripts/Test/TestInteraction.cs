using System.Collections.Generic;
using UnityEngine;

public class ServerNode : MonoBehaviour
{
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly Color HighlightColor = new(0.05f, 0.65f, 1.6f);

    [SerializeField] private string nodeId = "node-01";
    [SerializeField] private string hostname = "worker-01";

    [Range(0, 100)]
    [SerializeField] private float cpu = 32;

    [Range(0, 100)]
    [SerializeField] private float memory = 54;

    [SerializeField] private float temperature = 43;
    [SerializeField] private string status = "Healthy";
    [SerializeField] private string telemetryTimestamp = "Not loaded";
    private readonly List<ServerTelemetryPoint> history = new();

    [Range(-10, 10)]
    [SerializeField] private float loadBias;

    [Header("Connections")]
    [SerializeField] private string networkSwitch = "ToR-SW-01";
    [SerializeField] private string networkPort = "Gi1/0/01";
    [SerializeField] private string networkSpeed = "10 Gbps";
    [SerializeField] private int networkVlan = 110;
    [SerializeField] private string powerSource = "PDU-A";
    [SerializeField] private string powerOutlet = "A01";
    [SerializeField] private string powerFeed = "UPS-A / 230 V";
    [SerializeField] private float powerDraw = 280f;
    [SerializeField] private GameObject networkConnectionVisual;
    [SerializeField] private GameObject powerConnectionVisual;

    public string NodeId => nodeId;
    public string Hostname => hostname;
    public float Cpu => cpu;
    public float Memory => memory;
    public float Temperature => temperature;
    public string Status => status;
    public string TelemetryTimestamp => telemetryTimestamp;
    public IReadOnlyList<ServerTelemetryPoint> History => history;
    public string NetworkSwitch => networkSwitch;
    public string NetworkPort => networkPort;
    public string NetworkSpeed => networkSpeed;
    public int NetworkVlan => networkVlan;
    public string PowerSource => powerSource;
    public string PowerOutlet => powerOutlet;
    public string PowerFeed => powerFeed;
    public float PowerDraw => powerDraw;

    public Vector3 GetModelSize()
    {
        foreach (var mesh in GetComponentsInChildren<MeshFilter>(true))
        {
            if (mesh.name != "Chassis" || !mesh.sharedMesh) continue;
            var bounds = mesh.sharedMesh.bounds;
            Vector3 InNode(Vector3 point) => transform.InverseTransformPoint(mesh.transform.TransformPoint(point));
            var x = InNode(bounds.center + Vector3.right * bounds.size.x) - InNode(bounds.center);
            var y = InNode(bounds.center + Vector3.up * bounds.size.y) - InNode(bounds.center);
            var z = InNode(bounds.center + Vector3.forward * bounds.size.z) - InNode(bounds.center);
            return new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
        }
        return Vector3.zero;
    }

    public void SimulateTelemetry()
    {
        cpu = Mathf.Round(Mathf.Clamp(Random.Range(24f, 89f) + loadBias, 5f, 98f));
        memory = Mathf.Round(Mathf.Clamp(Random.Range(38f, 86f) + loadBias * 0.6f, 10f, 94f));
        temperature = Mathf.Round(Mathf.Clamp(34f + cpu * 0.42f + Random.Range(-3f, 4f), 35f, 82f));
        status = Classify(cpu, memory, temperature);
    }

    public void ApplyTelemetry(ServerTelemetrySnapshot snapshot)
    {
        if (snapshot == null) return;
        cpu = snapshot.CpuPercent;
        memory = snapshot.MemoryPercent;
        temperature = snapshot.TemperatureCelsius;
        status = snapshot.Status;
        telemetryTimestamp = snapshot.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'");
        var points = snapshot.History.Count > 0 ? snapshot.History :
            new[] { new ServerTelemetryPoint(snapshot.TimestampUtc, cpu, memory, temperature) };
        foreach (var point in points)
        {
            int index = history.FindIndex(item => item.TimestampUtc >= point.TimestampUtc);
            if (index < 0) history.Add(point);
            else if (history[index].TimestampUtc == point.TimestampUtc) history[index] = point;
            else history.Insert(index, point);
        }
        if (history.Count > 120) history.RemoveRange(0, history.Count - 120);
    }

    public void MarkTelemetryUnavailable()
    {
        cpu = float.NaN;
        memory = float.NaN;
        temperature = float.NaN;
        status = "Unavailable";
    }

    public void ClearTelemetry()
    {
        MarkTelemetryUnavailable();
        history.Clear();
        telemetryTimestamp = "Not loaded";
    }

    public void ShowInfo()
    {
        var windowManager = FindAnyObjectByType<ServerDashboardWindowManager>(FindObjectsInactive.Include);
        if (windowManager)
        {
            windowManager.OpenWindow(this);
            return;
        }

        var uiManager = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (uiManager) uiManager.ShowServerInfo(this);
    }

    public void SetHighlighted(bool highlighted)
    {
        foreach (var serverRenderer in GetComponentsInChildren<Renderer>(true))
        {
            if (serverRenderer.gameObject.name.StartsWith("Selected")) continue;
            if (!highlighted)
            {
                serverRenderer.SetPropertyBlock(null);
                continue;
            }

            var properties = new MaterialPropertyBlock();
            serverRenderer.GetPropertyBlock(properties);
            properties.SetColor(EmissionColor, HighlightColor);
            serverRenderer.SetPropertyBlock(properties);
        }
        var overlay = GetComponentInParent<RackHologramOverlay>();
        if (overlay) overlay.OnNodeHighlightChanged(this, highlighted);
    }

    public void SetConnectionVisuals(bool showNetwork, bool showPower)
    {
        SetConnectionVisual(networkConnectionVisual, showNetwork);
        SetConnectionVisual(powerConnectionVisual, showPower);
    }

    private static void SetConnectionVisual(GameObject visual, bool selected)
    {
        if (!visual) return;
        if (visual.TryGetComponent<ConnectionRoute>(out var route))
        {
            visual.SetActive(true);
            route.SetHighlighted(selected);
        }
        else
        {
            visual.SetActive(selected);
        }
    }

    public string Diagnose()
    {
        if (status == "Missing" || status == "Stale" || status == "Unknown" ||
            status == "Unavailable" || float.IsNaN(cpu) || float.IsNaN(memory))
            return "Monitoring data is unavailable or incomplete. Verify the server before diagnosing it.";
        if (temperature >= 70f) return "Cooling risk: inspect airflow and rack temperature.";
        if (cpu >= 85f) return "High CPU: inspect workload and container activity.";
        if (memory >= 85f) return "High memory: inspect services for leaks or pressure.";
        return "No critical condition. Continue the routine inspection.";
    }

    public void ApplyMaintenance()
    {
        cpu = 28f + loadBias * 0.25f;
        memory = 42f + loadBias * 0.2f;
        temperature = 39f + loadBias * 0.1f;
        status = "Healthy";
    }

    private static string Classify(float cpuValue, float memoryValue, float temperatureValue)
    {
        if (temperatureValue >= 80f || cpuValue >= 95f) return "Critical";
        return temperatureValue >= 70f || cpuValue >= 85f || memoryValue >= 85f
            ? "Warning"
            : "Healthy";
    }

#if UNITY_EDITOR
    [ContextMenu("Validate Monitoring Rules")]
    private void ValidateMonitoringRules()
    {
        Debug.Assert(Classify(30f, 40f, 42f) == "Healthy");
        Debug.Assert(Classify(90f, 40f, 55f) == "Warning");
        Debug.Assert(Classify(96f, 40f, 55f) == "Critical");
    }
#endif
}
