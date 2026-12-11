# Live monitoring setup for the Unity rack

For the full cross-team sequence and acceptance checklist, see [ARIMMS_Real_Data_Integration_Handoff.md](ARIMMS_Real_Data_Integration_Handoff.md).

The scene stays in saved-sample mode until the AR-IMMS monitoring API and its node identities are verified. The live path uses the frontend's `GET /monitoring/nodes/{nodeCode}/overview` and `/metrics` contract, not a Grafana webpage or a Grafana token in the headset.

## Configure the scene

1. Open `Assets/Scenes/MRLab.unity` and select `UIManager` in the Hierarchy.
2. In `Server Dashboard Window Manager`, enter the HTTPS **Monitoring Api Base Url**. Use the origin and any common API prefix before `/monitoring`; for example, `https://monitoring.example.internal/api/v1` if the deployed route is `https://monitoring.example.internal/api/v1/monitoring/nodes/...`. The Quest must reach this URL and trust its certificate.
3. For each of the eight prefilled `Node Mappings`, enter its real `nodeCode` (used in the route) and its real `expectedNodeId` (returned by both endpoints). Keep the existing `unityNodeId` values. Get this table from the backend/monitoring owner; do not infer it from hostname or IP.
4. Use the native sign-in gate on `RackQRStartup`. It now passes the in-memory human access token to `ServerDashboardWindowManager` on login/refresh and clears it on logout. Confirm the deployed monitoring API accepts this Core IAM token. No token is a serialized Inspector field; never use an Agent enrollment credential or Grafana service token here.
5. Enable **Use Live Monitoring Api** only after the preceding values are set. The scene otherwise continues to read `Assets/Data/GrafanaSamples`.

In live mode, opening a server window starts a request and subsequent polling every 30 seconds. Refresh starts an immediate request. Closing a window stops its polling. Each successful response updates the current values and CPU, memory, and temperature charts from `seedWindow`; up to 120 real samples are retained per node. Requests time out after 10 seconds; failure marks the node Unavailable and mutes its last chart rather than restoring the saved sample. The API response `nodeId` must match the configured `expectedNodeId` in *both* responses.

## Expected response

The frontend contract is defined in `AR-IMMS/ar-imms-frontend/src/types/monitoring.ts`. The client accepts the frontend's `{ "data": ... }` envelope or the unwrapped object. It reads:

- `overview.node.nodeId`, `overview.node.status`, `overview.node.collector.status`
- `metrics.nodeId`, `metrics.seedWindow.timestamps`, `metrics.seedWindow.nodeMetrics.cpuUsagePct`, `.memoryUsagePct`, `.cpuTemperatureC`; when present, `metrics.chartWindow` supplies the longer chart history in the same shape

Array values must align by timestamp index. The newest valid timestamp is used. CPU and memory are 0–100 percentages; temperature is Celsius. Missing values stay missing, not zero. A sample older than 300 seconds or more than 60 seconds in the future is Stale. `unknown` or an offline Collector is shown as Unknown. Warning and Critical use the current Unity thresholds (CPU/memory 85/95%, temperature 70/80°C); `alerting` is at least Warning. These status rules need agreement with the monitoring team before production deployment.

## Verification

1. In Unity Editor, open the `Server Dashboard Window Manager` component menu and run **Validate Live Monitoring Contract**. It checks a two-point trend, a stale sample, and a mismatched node ID.
2. Test the HTTPS endpoint with the same human account outside Unity; record a response for two distinct mapped nodes.
3. In Play mode, open both nodes. Confirm that their highlights, separate values, timestamps, three charts, Refresh action, and multiple windows work. A one-point response must show “WAITING FOR TREND,” not a fabricated line.
4. Disconnect the API and confirm the windows show Unavailable. Restore the API and confirm they recover on the next poll or Refresh.
5. Repeat on Quest using the deployed URL. A service bound to `127.0.0.1` on the observability host is not reachable from Quest.

This client does not implement login, token refresh, or Socket.IO. The monitoring service owner must confirm that its deployed routes and authentication match the frontend contract before the live switch is enabled.
