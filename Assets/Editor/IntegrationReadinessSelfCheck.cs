using System;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

public static class IntegrationReadinessSelfCheck
{
    [MenuItem("Tools/DatacenterXR/Run Integration Data Checks")]
    public static void Run()
    {
        var now = new DateTime(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc);
        var overview = JObject.Parse(
            "{\"data\":{\"node\":{\"nodeId\":\"asset-01\",\"status\":\"healthy\",\"collector\":{\"status\":\"ONLINE\"}}}}");
        var metrics = JObject.Parse(
            "{\"data\":{\"nodeId\":\"asset-01\",\"seedWindow\":{\"timestamps\":[\"2026-11-27T00:00:00Z\"],\"nodeMetrics\":{\"cpuUsagePct\":[32],\"memoryUsagePct\":[54],\"cpuTemperatureC\":[43]}}}}");

        Require(MonitoringApiClient.TryParse(overview, metrics, "asset-01", "node-01",
            "worker-01", 300, now, out var healthy, out _) && healthy.Status == "Healthy", "healthy metrics");
        metrics["data"]["seedWindow"]["nodeMetrics"]["cpuUsagePct"][0] = 90;
        Require(MonitoringApiClient.TryParse(overview, metrics, "asset-01", "node-01",
            "worker-01", 300, now, out var warning, out _) && warning.Status == "Warning", "warning metrics");
        metrics["data"]["seedWindow"]["nodeMetrics"]["cpuTemperatureC"][0] = 81;
        Require(MonitoringApiClient.TryParse(overview, metrics, "asset-01", "node-01",
            "worker-01", 300, now, out var critical, out _) && critical.Status == "Critical", "critical metrics");
        metrics["data"]["seedWindow"]["nodeMetrics"]["cpuTemperatureC"][0] = JValue.CreateNull();
        Require(MonitoringApiClient.TryParse(overview, metrics, "asset-01", "node-01",
            "worker-01", 300, now, out var missing, out _) && missing.Status == "Missing", "missing metrics");
        Require(MonitoringApiClient.TryParse(overview, metrics, "asset-01", "node-01",
            "worker-01", 300, now.AddMinutes(6), out var stale, out _) && stale.Status == "Stale", "stale metrics");
        Require(!MonitoringApiClient.TryParse(overview, metrics, "asset-02", "node-01",
            "worker-01", 300, now, out _, out _), "wrong monitoring identity");
        metrics["data"]["seedWindow"]["nodeMetrics"]["cpuUsagePct"][0] = 120;
        Require(!MonitoringApiClient.TryParse(overview, metrics, "asset-01", "node-01",
            "worker-01", 300, now, out _, out _), "out-of-range metrics");

        var qr = JObject.Parse(
            "{\"data\":{\"target_type\":\"rack\",\"target_id\":\"rack-01\",\"target\":{\"id\":\"rack-01\",\"name\":\"Lab rack\",\"u_capacity\":42,\"location_label\":\"Lab\"}}}");
        Require(RackQrStartup.TryReadRack(qr, "rack-01", out var rackName, out var rackLocation,
            out var rackCapacity) && rackName == "Lab rack" && rackLocation == "Lab" && rackCapacity == 42,
            "contract rack QR envelope");
        Require(!RackQrStartup.TryReadRack(qr, "rack-02", out _, out _, out _), "wrong rack QR");
        qr["data"]["target"]["id"] = "rack-02";
        Require(!RackQrStartup.TryReadRack(qr, "rack-01", out _, out _, out _), "mismatched QR target identity");
        qr["data"]["target"]["id"] = "rack-01";
        qr["data"]["target_type"] = "asset";
        Require(!RackQrStartup.TryReadRack(qr, "rack-01", out _, out _, out _), "asset QR rejected as rack");
        Require(!RackQrStartup.TryExtractValue(new string('x', 129), "", out _), "oversized QR value");
        var assetIds = new string[8];
        var assetPositions = new int[8];
        var rackAssets = new JArray();
        for (int i = 0; i < 8; i++)
        {
            assetIds[i] = "asset-" + (i + 1);
            assetPositions[i] = i + 1;
            rackAssets.Add(new JObject
            {
                ["id"] = assetIds[i], ["asset_type"] = "NODE", ["lifecycle_state"] = "ACTIVE",
                ["current_placement"] = new JObject { ["rack_id"] = "rack-01", ["u_position"] = i + 1 }
            });
        }
        Require(RackQrStartup.TryValidateRackAssets(rackAssets, "rack-01", assetIds, assetPositions), "eight rack assets");
        var changed = (JArray)rackAssets.DeepClone();
        changed[0]["current_placement"]["rack_id"] = "rack-02";
        Require(!RackQrStartup.TryValidateRackAssets(changed, "rack-01", assetIds, assetPositions), "asset in wrong rack");
        changed = (JArray)rackAssets.DeepClone();
        changed[0]["id"] = "unexpected-asset";
        Require(!RackQrStartup.TryValidateRackAssets(changed, "rack-01", assetIds, assetPositions), "wrong asset identity");
        changed = (JArray)rackAssets.DeepClone();
        changed[0]["lifecycle_state"] = "RETIRED";
        Require(!RackQrStartup.TryValidateRackAssets(changed, "rack-01", assetIds, assetPositions), "retired asset");
        changed = (JArray)rackAssets.DeepClone();
        changed[0]["current_placement"]["u_position"] = 2;
        Require(!RackQrStartup.TryValidateRackAssets(changed, "rack-01", assetIds, assetPositions), "overlapping asset positions");
        changed = (JArray)rackAssets.DeepClone();
        changed.RemoveAt(0);
        Require(!RackQrStartup.TryValidateRackAssets(changed, "rack-01", assetIds, assetPositions), "missing rack asset");
        var wrongPositions = (int[])assetPositions.Clone();
        wrongPositions[0] = 8;
        Require(!RackQrStartup.TryValidateRackAssets(rackAssets, "rack-01", assetIds, wrongPositions), "wrong node position");
        var tokenResponse = JObject.Parse(
            "{\"data\":{\"access_token\":\"access\",\"refresh_token\":\"rotating-refresh-token\",\"token_type\":\"Bearer\",\"expires_in\":900,\"refresh_expires_at\":\"2026-12-04T00:00:00Z\",\"must_change_password\":false}}");
        var authNow = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
        Require(RackNativeSignIn.TryReadTokenSet(tokenResponse.ToString(), authNow,
            out var access, out var refresh, out var expires, out var changePassword) &&
            access == "access" && refresh == "rotating-refresh-token" && expires == 900 && !changePassword,
            "native IAM token envelope");
        tokenResponse["data"]["access_token"] = JValue.CreateNull();
        Require(!RackNativeSignIn.TryReadTokenSet(tokenResponse.ToString(), authNow,
            out _, out _, out _, out _), "missing IAM access token");
        tokenResponse["data"]["access_token"] = "access";
        Require(!RackNativeSignIn.TryReadTokenSet(tokenResponse.ToString(), authNow.AddDays(2),
            out _, out _, out _, out _), "expired IAM refresh session");
        Require(ServerDashboardWindowManager.TryBuildDashboardUrl(
            "https://operator.example/monitoring/{RACK_ID}/{NODE_ID}", "rack A", "node/01",
            out var url, out _) && url.EndsWith("/rack%20A/node%2F01"), "operator URL encoding");
        Require(!ServerDashboardWindowManager.TryBuildDashboardUrl(
            "http://operator.example/monitoring/{RACK_ID}/{NODE_ID}", "r", "n", out _, out _),
            "insecure operator URL");
        Require(ServerDashboardWindowManager.TryBuildGrafanaDashboardUrl(
            "https://grafana.example/d/server-uid/server-metrics", "host_id", "node/01",
            out var grafanaUrl, out _) &&
            grafanaUrl.EndsWith("?var-host_id=node%2F01&kiosk"), "node-filtered Grafana URL");
        Require(ServerDashboardWindowManager.TryBuildGrafanaDashboardUrl(
            "https://grafana.example/d/server-uid/server-metrics", "host_id", "node-02",
            out var secondGrafanaUrl, out _) && secondGrafanaUrl != grafanaUrl,
            "distinct Grafana node URLs");
        Require(!ServerDashboardWindowManager.TryBuildGrafanaDashboardUrl(
            "http://grafana.example/d/server-uid/server-metrics", "host_id", "node-01",
            out _, out _), "insecure Grafana URL");
        Require(!ServerDashboardWindowManager.TryBuildGrafanaDashboardUrl(
            "https://grafana.example/d/server-uid/server-metrics?auth_token=secret", "host_id", "node-01",
            out _, out _), "Grafana URL with token");
        Require(!ServerDashboardWindowManager.TryBuildGrafanaDashboardUrl(
            "https://grafana.example/d/server-uid/server-metrics", "host_id", "",
            out _, out _), "unmapped Grafana node");
        var sample = UnityEngine.Object.FindAnyObjectByType<GrafanaSampleAdapter>(FindObjectsInactive.Include);
        Require(sample && sample.Reload() && sample.SnapshotCount == 8, "eight Grafana sample nodes");
        Require(RackQrStartup.IsGuestRackCode(RackQrStartup.DemoRackCode, null), "local demo rack overview");
        Require(RackQrStartup.IsGuestRackCode("rack-code", "rack-code"), "configured guest rack overview");
        Require(!RackQrStartup.IsGuestRackCode("other-code", "rack-code") &&
            !RackQrStartup.IsGuestRackCode(null, null), "only known rack codes show the guest rack");
        Debug.Log("INTEGRATION_DATA_CHECKS_OK: 33 cases");
    }

    private static void Require(bool passed, string caseName)
    {
        if (!passed) throw new InvalidOperationException("Integration data check failed: " + caseName);
    }
}
