# Grafana-to-Unity server monitoring contract

For the AR-IMMS monitoring API live mode now prepared in the scene, use [LiveMonitoringSetup.md](LiveMonitoringSetup.md). This document describes the saved Grafana frame demonstration and the earlier Grafana query proposal; enabling live mode requires the monitoring service URL, user sign-in, and verified node mappings.

For a hands-on preview before those real connections are available, use the [sample flow](../Demo/GrafanaSample/README.md). The saved frame now contains 12 synthetic readings for each of eight nodes, and the local Docker stack feeds the same node baselines through an OpenTelemetry Collector, Prometheus, and an actual Grafana dashboard. The demo is not a production telemetry source.

Research date: 2026-11-12. This document defines the smallest Grafana panel that can drive the existing world-space server panel in `Assets/Scenes/MRLab.unity`.

## Recommended monitoring UI

Server-monitoring dashboards commonly use an overview/detail shape: an instance selector, current-value stat or gauge panels, followed by time-series detail. Grafana's long-running [Node Exporter Full dashboard](https://grafana.com/grafana/dashboards/1860-node-exporter-full/) graphs most default Node Exporter metrics, while newer infrastructure overviews emphasize current CPU, memory, filesystem, network, load, and uptime. These are community dashboards in Grafana's catalog, not proof of a universal design standard.

For the Unity handoff, use one **Table** panel named `XR Server Telemetry`, with one latest-value row per server. A table naturally carries different field types in one frame and is easier to export and select by hostname than several independent stat panels. The Unity canvas should render the chosen row as a compact stat-style view:

1. Hostname and node ID.
2. Overall status badge.
3. CPU, memory, and temperature current values.
4. Last-updated time or age.

For the native quick-info panel, reproduce the data, units, thresholds, and status colors on the draggable world-space canvas. The separate **GRAFANA** action is now configured to open the actual node-filtered Grafana dashboard once its deployed URL and eight node variable values are supplied. **OPERATOR** remains a separate AR-IMMS frontend action for other web functions. Both use Quest Browser until a licensed WebView SDK and adapter are installed; see the [Grafana/WebView guide](OperatorWebDashboardIntegration.md). Grafana's [Stat visualization](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/visualizations/stat/) is intended for latest/current values, and its [Table visualization](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/visualizations/table/) supports mixed columns, thresholds, value mappings, and colored text or backgrounds.

## Field contract

The exported panel data must contain one row per node and use these exact field names. All fields in a Grafana frame must have the same row count.

| Field | Grafana type | Required | Meaning and unit |
| --- | --- | --- | --- |
| `time` | `time` | Yes | Observation timestamp, Unix epoch milliseconds in UTC. |
| `node_id` | `string` | Yes | Stable Unity ID, exactly `node-01` through `node-08`. |
| `hostname` | `string` | Yes | Exact Unity hostname, such as `worker-01`. |
| `cpu_percent` | `number` | Yes | Used CPU in the 0-100 range, unit `percent`. |
| `memory_percent` | `number` | Yes | Used memory in the 0-100 range, unit `percent`. |
| `temperature_c` | `number` | Yes | Current inlet/CPU temperature in degrees Celsius. Null means unavailable; zero does not. |
| `status` | `string` | Yes | One of `Healthy`, `Warning`, or `Critical`. Unity can also produce `Missing` or `Stale` before trusting this value. |

Grafana data frames are columnar: each schema field describes the value array at the same index. Grafana requires fields in one frame to have equal lengths and values within a field to share a type. See [Data frames](https://grafana.com/developers/plugin-tools/key-concepts/data-frames) and [reading data-frame fields](https://grafana.com/developers/plugin-tools/how-to-guides/panel-plugins/read-data-from-a-data-source).

The research fixture in `.codex_tmp/grafana_work_20261112/research/panel_data_example.json` shows the expected `/api/ds/query` response shape. Unity should match fields by name, not fixed column position, then choose the newest row matching `node_id`; `hostname` is the fallback lookup only.

## Presentation and status rules

Configure Grafana field overrides and mirror them in Unity:

| Metric/state | Normal | Warning | Critical | Unit |
| --- | --- | --- | --- | --- |
| CPU | below 85 | 85-94.99 | 95 or above | `%` |
| Memory | below 85 | 85-94.99 | 95 or above | `%` |
| Temperature | below 70 | 70-79.99 | 80 or above | `°C` |
| Explicit status | `Healthy` | `Warning` | `Critical` | value mapping |
| Freshness | age at most 300 seconds | - | - | older/missing is `Stale` |

The current Unity adapter first marks a row `Missing` when any metric is absent, then `Stale` when its timestamp is more than 300 seconds older than the sample reference time. Otherwise it uses the explicit `status`; if that field is absent, it derives status from the panel thresholds. Missing or stale data must display in neutral gray rather than as healthy zeroes. Suggested shared palette: green `#34D399`, amber `#F59E0B`, red `#EF4444`, stale gray `#94A3B8`.

Thresholds and colors are explicit project policy, not Grafana defaults. Grafana's default is only Base green and 80 red; configure every value deliberately. Grafana documents [threshold configuration](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/configure-thresholds/), [value mappings](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/configure-value-mappings/), [standard units](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/configure-standard-options/), and [per-field overrides](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/configure-overrides/).

## Grafana panel setup

1. Create a Table panel titled `XR Server Telemetry`.
2. Query a five-minute range and reduce each metric to its latest non-null value per node.
3. Join the results by the same stable label that becomes `node_id`; do not join only on an IP address that may change.
4. Rename/output the fields exactly as listed in the contract.
5. Apply field overrides: percent units with min 0/max 100 for CPU and memory; Celsius for temperature; zero decimals for the XR copy unless precision is operationally useful.
6. Map the `status` strings to the shared green/amber/red colors.
7. Configure the threshold steps in the table using the project values above.
8. Confirm two different nodes return different current values and timestamps.

For Prometheus/Node Exporter, typical upstream signals are CPU idle rate, `node_memory_MemAvailable_bytes` versus total, `up`, and a hostname label from `node_uname_info`. The current Unity boundary does **not** accept an `up` column: the future telemetry gateway or Grafana transformation must convert reachability and threshold results into the contracted `status` string. Temperature often requires `node_hwmon_temp_celsius`, IPMI, Redfish, or another hardware exporter; it is not safe to assume every Node Exporter target exposes it. The coworker must validate the actual metric and labels in your environment.

## Export from Panel Inspector

Grafana's [Panel Inspector](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/panel-inspector/) exposes raw/transformed data, request details, panel JSON, panel data JSON, and data-frame structure JSON.

1. Open the dashboard and the `XR Server Telemetry` panel.
2. Open the panel menu and select **Inspect**.
3. In **Data**, select the joined/final result and confirm all seven fields and at least two distinct nodes. Keep the formatted-data toggle off when checking raw values; field options and value mappings are not applied to raw data by default.
4. In **JSON**, copy **Panel JSON** to `server_metrics_panel.json` and **Panel data JSON** to `server_metrics_data.json`.
5. Also copy **Data frame structure JSON** when available; it makes type/label mismatches easy to diagnose.
6. In **Query**, click **Refresh**, copy the request and response, and remove credentials before committing or sharing them.
7. Record the Grafana version, dashboard UID, panel ID, data-source UID, query time range, scrape interval, and timezone beside the export.

## Later live-data path

The saved JSON fixture should be proven first. For live data, reproduce the exact request captured in the Query inspector instead of reconstructing a data-source-specific query from memory.

Grafana documents `POST /api/ds/query` with a `queries` array, data-source UID, unique `refId`, format, interval, and `from`/`to` range; responses contain `results.<refId>.frames`, field schemas, and columnar value arrays. See the [Data source HTTP API](https://grafana.com/docs/grafana/latest/developer-resources/api-reference/http-api/api-legacy/data_source/). Grafana 13 deprecates legacy `/api` routes in favor of `/apis`, but the legacy routes remain operational while migration is incomplete. Pin the endpoint to the deployed Grafana version and recheck its documentation during upgrades.

Recommended architecture:

```text
Unity/Quest -> project telemetry gateway -> Grafana /api/ds/query -> data source
```

Do not ship a Grafana service-account token in a Unity or Quest build. A client binary cannot keep it secret. Put the token in a controlled gateway or backend, allow only the fixed server-metrics query, validate node IDs, use TLS, set short timeouts, and return only the seven contracted fields. This gateway is a project architecture recommendation; Grafana itself documents bearer-token authentication, service-account roles, and token expiration. See [HTTP API authentication](https://grafana.com/docs/grafana/latest/developer-resources/api-reference/http-api/authentication/) and [service accounts](https://grafana.com/docs/grafana/latest/administration/service-accounts/).

Missing data is not healthy data. Preserve null/missing fields and timestamps through the gateway so Unity can show `Stale` or `No data`. Grafana distinguishes query errors, no data, and missing series; see [handling missing data](https://grafana.com/docs/grafana/latest/alerting/guides/missing-data/).

## Coworker handoff checklist

- [ ] Confirm Grafana version and whether the target is OSS, Enterprise, or Cloud.
- [ ] Provide the Grafana base URL, organization ID if applicable, dashboard UID, panel ID, and data-source UID.
- [ ] Provide sanitized Panel JSON, Panel data JSON, frame-structure JSON, and Query-inspector request/response.
- [ ] Confirm the stable mapping from telemetry labels to `node-01` through `node-08` and the exact Unity hostnames.
- [ ] Confirm CPU and memory are already 0-100 percentages, not ratios or byte counts.
- [ ] Identify the temperature source and whether null is expected on unsupported hosts.
- [ ] Confirm timestamps are epoch milliseconds in UTC and state the scrape interval.
- [ ] Output the exact `temperature_c` and `status` field names; if the source has Prometheus `up`, convert it upstream rather than sending `up` to Unity.
- [ ] Confirm the 85/95, 85/95, and 70/80 thresholds or supply approved replacements in Panel JSON.
- [ ] Confirm the current 300-second stale limit or request an approved scene configuration change.
- [ ] Create a read-only, least-privilege service account with an expiration date; deliver the token only to the backend/gateway secret store.
- [ ] Provide one normal sample, one warning/critical sample, and one missing/stale sample.
- [ ] Test two nodes with intentionally different values before enabling live polling.
- [ ] Agree on polling interval, timeout, retry/backoff, and what Unity should retain after a failed request.

The Unity integration is accepted when selecting any of the eight existing `ServerNode` objects updates the same draggable panel from the saved Grafana frame, preserves network/power interactions, shows correct units/colors, and represents missing or stale readings honestly.
