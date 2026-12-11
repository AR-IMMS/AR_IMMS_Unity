using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;

public static class MonitoringApiClient
{
    public static IEnumerator Fetch(string baseUrl, string nodeCode, string expectedNodeId,
        string accessToken, string unityNodeId, string hostname, int staleAfterSeconds,
        Action<ServerTelemetrySnapshot, string> completed)
    {
        if (string.IsNullOrWhiteSpace(nodeCode) || string.IsNullOrWhiteSpace(expectedNodeId))
        {
            completed(null, "The monitoring node mapping is incomplete.");
            yield break;
        }
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            completed(null, "Sign in is required for live monitoring.");
            yield break;
        }
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var origin) || origin.Scheme != Uri.UriSchemeHttps)
        {
            completed(null, "Set a reachable HTTPS monitoring API base URL.");
            yield break;
        }

        var path = $"{baseUrl.TrimEnd('/')}/monitoring/nodes/{Uri.EscapeDataString(nodeCode)}";
        var endpoints = new[] { $"{path}/overview", $"{path}/metrics" };
        var responses = new JObject[2];
        for (int i = 0; i < endpoints.Length; i++)
        {
            using (var request = UnityWebRequest.Get(endpoints[i]))
            {
                request.timeout = 10;
                request.SetRequestHeader("Accept", "application/json");
                request.SetRequestHeader("Authorization", $"Bearer {accessToken}");
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    completed(null, $"Monitoring request failed ({request.responseCode}): {request.error}");
                    yield break;
                }
                try { responses[i] = JObject.Parse(request.downloadHandler.text); }
                catch (Exception exception)
                {
                    completed(null, $"Invalid monitoring JSON: {exception.Message}");
                    yield break;
                }
            }
        }

        if (TryParse(responses[0], responses[1], expectedNodeId, unityNodeId,
                hostname, staleAfterSeconds, DateTime.UtcNow, out var snapshot, out var error))
            completed(snapshot, $"Live monitoring: {snapshot.TimestampUtc:yyyy-MM-dd HH:mm:ss} UTC");
        else
            completed(null, error);
    }

    public static bool TryParse(JObject overviewResponse, JObject metricsResponse,
        string expectedNodeId, string unityNodeId, string hostname, int staleAfterSeconds,
        DateTime nowUtc, out ServerTelemetrySnapshot snapshot, out string error)
    {
        snapshot = null;
        error = null;
        var overview = overviewResponse?["data"] ?? overviewResponse;
        var metrics = metricsResponse?["data"] ?? metricsResponse;
        var overviewNodeId = overview?["node"]?["nodeId"]?.Value<string>();
        var metricsNodeId = metrics?["nodeId"]?.Value<string>();
        if (string.IsNullOrWhiteSpace(expectedNodeId) ||
            !string.Equals(overviewNodeId, expectedNodeId, StringComparison.Ordinal) ||
            !string.Equals(metricsNodeId, expectedNodeId, StringComparison.Ordinal))
        {
            error = "Monitoring response node ID does not match the configured asset mapping.";
            return false;
        }

        var times = metrics?["seedWindow"]?["timestamps"] as JArray;
        var series = metrics?["seedWindow"]?["nodeMetrics"];
        if (times == null || series == null || times.Count == 0)
        {
            error = "Monitoring response contains no metric samples.";
            return false;
        }

        int latest = -1;
        DateTime timestamp = default;
        for (int i = 0; i < times.Count; i++)
        {
            if (!DateTime.TryParse(times[i]?.Value<string>(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
                continue;
            if (latest >= 0 && parsed <= timestamp) continue;
            latest = i;
            timestamp = parsed;
        }
        if (latest < 0)
        {
            error = "Monitoring response contains no valid UTC timestamps.";
            return false;
        }

        var cpu = NumberAt(series["cpuUsagePct"], latest);
        var memory = NumberAt(series["memoryUsagePct"], latest);
        var temperature = NumberAt(series["cpuTemperatureC"], latest);
        if (!ValidPercent(cpu) || !ValidPercent(memory) ||
            (!float.IsNaN(temperature) && (temperature < -50f || temperature > 150f)))
        {
            error = "Monitoring response contains an out-of-range metric.";
            return false;
        }

        string status;
        if ((nowUtc - timestamp).TotalSeconds > staleAfterSeconds ||
            (timestamp - nowUtc).TotalSeconds > 60)
            status = "Stale";
        else if (float.IsNaN(cpu) || float.IsNaN(memory) || float.IsNaN(temperature))
            status = "Missing";
        else
        {
            var observed = overview?["node"]?["status"]?.Value<string>();
            var collector = overview?["node"]?["collector"]?["status"]?.Value<string>();
            if (!string.Equals(collector, "ONLINE", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(observed, "unknown", StringComparison.OrdinalIgnoreCase))
                status = "Unknown";
            else if (cpu >= 95f || memory >= 95f || temperature >= 80f)
                status = "Critical";
            else if (cpu >= 85f || memory >= 85f || temperature >= 70f ||
                     string.Equals(observed, "alerting", StringComparison.OrdinalIgnoreCase))
                status = "Warning";
            else if (string.Equals(observed, "healthy", StringComparison.OrdinalIgnoreCase))
                status = "Healthy";
            else
                status = "Unknown";
        }

        var chartTimes = metrics?["chartWindow"]?["timestamps"] as JArray;
        var chartSeries = metrics?["chartWindow"]?["nodeMetrics"];
        var history = chartTimes != null && chartSeries != null && chartTimes.Count > 0
            ? ReadHistory(chartTimes, chartSeries)
            : ReadHistory(times, series);
        if (!history.Exists(point => point.TimestampUtc == timestamp))
            history.Add(new ServerTelemetryPoint(timestamp, cpu, memory, temperature));
        history.Sort((left, right) => left.TimestampUtc.CompareTo(right.TimestampUtc));
        if (history.Count > 120) history.RemoveRange(0, history.Count - 120);
        snapshot = new ServerTelemetrySnapshot(unityNodeId, hostname, cpu, memory,
            temperature, status, timestamp, history);
        return true;
    }

    private static float NumberAt(JToken values, int index)
    {
        if (values is not JArray array || index >= array.Count || array[index] == null ||
            array[index].Type == JTokenType.Null)
            return float.NaN;
        return float.TryParse(array[index].ToString(), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var value) && !float.IsInfinity(value)
            ? value : float.NaN;
    }

    private static List<ServerTelemetryPoint> ReadHistory(JArray times, JToken series)
    {
        var points = new List<ServerTelemetryPoint>();
        for (int i = 0; i < times.Count; i++)
        {
            if (!DateTime.TryParse(times[i]?.Value<string>(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var timestamp))
                continue;
            var cpu = NumberAt(series?["cpuUsagePct"], i);
            var memory = NumberAt(series?["memoryUsagePct"], i);
            var temperature = NumberAt(series?["cpuTemperatureC"], i);
            if (!ValidPercent(cpu)) cpu = float.NaN;
            if (!ValidPercent(memory)) memory = float.NaN;
            if (!float.IsNaN(temperature) && (temperature < -50f || temperature > 150f))
                temperature = float.NaN;
            points.Add(new ServerTelemetryPoint(timestamp, cpu, memory, temperature));
        }
        return points;
    }

    private static bool ValidPercent(float value) =>
        float.IsNaN(value) || value >= 0f && value <= 100f;
}
