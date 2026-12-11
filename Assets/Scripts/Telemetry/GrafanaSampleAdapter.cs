using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

public sealed class GrafanaSampleAdapter : MonoBehaviour
{
    [SerializeField] private TextAsset panelDataJson;
    [SerializeField] private TextAsset panelConfigJson;
    [SerializeField] private int staleAfterSeconds = 300;
    [SerializeField] private bool useNewestSampleAsNow = true;

    private readonly Dictionary<string, ServerTelemetrySnapshot> byNodeId =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ServerTelemetrySnapshot> byHostname =
        new(StringComparer.OrdinalIgnoreCase);

    private float cpuWarning = 85f;
    private float cpuCritical = 95f;
    private float memoryWarning = 85f;
    private float memoryCritical = 95f;
    private float temperatureWarning = 70f;
    private float temperatureCritical = 80f;
    private string loadError;

    public int SnapshotCount => byNodeId.Count;
    public string LoadError => loadError;

    private void Awake() => Reload();

    public bool Reload()
    {
        byNodeId.Clear();
        byHostname.Clear();
        loadError = null;

        if (!panelDataJson || !panelConfigJson)
        {
            loadError = "Grafana panel data and panel configuration are required.";
            return false;
        }

        try
        {
            ReadThresholds(JObject.Parse(panelConfigJson.text));
            var rows = ReadRows(JObject.Parse(panelDataJson.text)).ToList();
            if (rows.Count == 0)
                throw new FormatException("No valid server rows were found in the Grafana data frames.");

            var sampleNow = useNewestSampleAsNow
                ? rows.Max(row => row.TimestampUtc)
                : DateTime.UtcNow;
            var historyByNode = rows.GroupBy(row => row.NodeId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group =>
                {
                    var ordered = group.OrderBy(row => row.TimestampUtc).ToArray();
                    return ordered.Skip(Math.Max(0, ordered.Length - 120))
                        .Select(row => new ServerTelemetryPoint(row.TimestampUtc,
                            row.Cpu ?? float.NaN, row.Memory ?? float.NaN,
                            row.Temperature ?? float.NaN)).ToArray();
                }, StringComparer.OrdinalIgnoreCase);

            foreach (var row in rows)
            {
                string status = ResolveStatus(row, sampleNow);
                var snapshot = new ServerTelemetrySnapshot(
                    row.NodeId,
                    row.Hostname,
                    row.Cpu ?? float.NaN,
                    row.Memory ?? float.NaN,
                    row.Temperature ?? float.NaN,
                    status,
                    row.TimestampUtc,
                    historyByNode[row.NodeId]);

                StoreLatest(byNodeId, snapshot.NodeId, snapshot);
                StoreLatest(byHostname, snapshot.Hostname, snapshot);
            }

            return true;
        }
        catch (Exception exception)
        {
            loadError = exception.Message;
            Debug.LogError($"Could not read Grafana sample: {loadError}", this);
            return false;
        }
    }

    public bool TryApply(ServerNode node, out string message)
    {
        if (!node)
        {
            message = "No server is selected.";
            return false;
        }

        if (byNodeId.Count == 0 && !Reload())
        {
            message = loadError;
            return false;
        }

        if (!byNodeId.TryGetValue(node.NodeId, out var snapshot) &&
            !byHostname.TryGetValue(node.Hostname, out snapshot))
        {
            message = $"No Grafana sample matches {node.NodeId} / {node.Hostname}.";
            return false;
        }

        node.ApplyTelemetry(snapshot);
        message = $"Saved Grafana sample: {snapshot.TimestampUtc:yyyy-MM-dd HH:mm:ss} UTC";
        return true;
    }

    private IEnumerable<Row> ReadRows(JObject root)
    {
        var frames = root["results"]?.Children<JProperty>()
            .SelectMany(result => result.Value["frames"] ?? Enumerable.Empty<JToken>())
            ?? Enumerable.Empty<JToken>();

        foreach (var frame in frames)
        {
            var fields = frame["schema"]?["fields"] as JArray;
            var values = frame["data"]?["values"] as JArray;
            if (fields == null || values == null || fields.Count != values.Count)
                continue;

            var columns = new Dictionary<string, JArray>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < fields.Count; i++)
            {
                string name = fields[i]?["name"]?.Value<string>();
                if (!string.IsNullOrWhiteSpace(name) && values[i] is JArray column)
                    columns[name] = column;
            }

            if (!columns.TryGetValue("time", out var time) ||
                !columns.TryGetValue("node_id", out var nodeId) ||
                !columns.TryGetValue("hostname", out var hostname))
                continue;

            int count = new[] { time.Count, nodeId.Count, hostname.Count }.Min();
            for (int row = 0; row < count; row++)
            {
                string id = Text(nodeId, row);
                string host = Text(hostname, row);
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(host) ||
                    !TryTimestamp(time[row], out var timestamp))
                    continue;

                yield return new Row
                {
                    NodeId = id,
                    Hostname = host,
                    Cpu = Number(columns, "cpu_percent", row),
                    Memory = Number(columns, "memory_percent", row),
                    Temperature = Number(columns, "temperature_c", row),
                    ExplicitStatus = Text(columns, "status", row),
                    TimestampUtc = timestamp
                };
            }
        }
    }

    private void ReadThresholds(JObject panel)
    {
        foreach (var rule in panel["fieldConfig"]?["overrides"] ?? Enumerable.Empty<JToken>())
        {
            string field = rule["matcher"]?["options"]?.Value<string>();
            var thresholdProperty = rule["properties"]?.FirstOrDefault(property =>
                string.Equals(property?["id"]?.Value<string>(), "thresholds", StringComparison.OrdinalIgnoreCase));
            var values = thresholdProperty?["value"]?["steps"]?
                .Select(step => step?["value"]?.Value<float?>())
                .Where(value => value.HasValue)
                .Select(value => value.Value)
                .OrderBy(value => value)
                .Take(2)
                .ToArray();
            if (values == null || values.Length < 2) continue;

            if (string.Equals(field, "cpu_percent", StringComparison.OrdinalIgnoreCase))
                (cpuWarning, cpuCritical) = (values[0], values[1]);
            else if (string.Equals(field, "memory_percent", StringComparison.OrdinalIgnoreCase))
                (memoryWarning, memoryCritical) = (values[0], values[1]);
            else if (string.Equals(field, "temperature_c", StringComparison.OrdinalIgnoreCase))
                (temperatureWarning, temperatureCritical) = (values[0], values[1]);
        }
    }

    private string ResolveStatus(Row row, DateTime sampleNow)
    {
        if (!row.Cpu.HasValue || !row.Memory.HasValue || !row.Temperature.HasValue)
            return "Missing";
        if ((sampleNow - row.TimestampUtc).TotalSeconds > staleAfterSeconds)
            return "Stale";
        if (!string.IsNullOrWhiteSpace(row.ExplicitStatus))
            return row.ExplicitStatus;
        if (row.Cpu >= cpuCritical || row.Memory >= memoryCritical || row.Temperature >= temperatureCritical)
            return "Critical";
        return row.Cpu >= cpuWarning || row.Memory >= memoryWarning || row.Temperature >= temperatureWarning
            ? "Warning"
            : "Healthy";
    }

    private static void StoreLatest(Dictionary<string, ServerTelemetrySnapshot> target,
        string key, ServerTelemetrySnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        if (!target.TryGetValue(key, out var existing) || snapshot.TimestampUtc >= existing.TimestampUtc)
            target[key] = snapshot;
    }

    private static float? Number(IReadOnlyDictionary<string, JArray> columns, string name, int row)
    {
        if (!columns.TryGetValue(name, out var column) || row >= column.Count ||
            column[row] == null || column[row].Type == JTokenType.Null)
            return null;
        return float.TryParse(column[row].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static string Text(IReadOnlyDictionary<string, JArray> columns, string name, int row) =>
        columns.TryGetValue(name, out var column) ? Text(column, row) : null;

    private static string Text(JArray column, int row) =>
        row < column.Count && column[row]?.Type != JTokenType.Null ? column[row]?.Value<string>() : null;

    private static bool TryTimestamp(JToken token, out DateTime timestamp)
    {
        if (token != null && token.Type != JTokenType.Null && long.TryParse(token.ToString(), out long milliseconds))
        {
            timestamp = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;
            return true;
        }

        timestamp = default;
        return false;
    }

    private sealed class Row
    {
        public string NodeId;
        public string Hostname;
        public float? Cpu;
        public float? Memory;
        public float? Temperature;
        public string ExplicitStatus;
        public DateTime TimestampUtc;
    }

#if UNITY_EDITOR
    [ContextMenu("Validate Grafana Sample")]
    private void ValidateSample()
    {
        Debug.Assert(Reload(), loadError, this);
        Debug.Assert(SnapshotCount == 8, $"Expected 8 saved nodes, found {SnapshotCount}.", this);
    }
#endif
}
