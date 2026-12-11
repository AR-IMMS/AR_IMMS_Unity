# Grafana dashboard and other web functions in Quest

## What the Unity scene now does

The native server window remains the fast, movable panel for CPU, memory, temperature, status, and node actions. It now has two separate web actions:

| Button | Destination | Required node mapping |
| --- | --- | --- |
| **GRAFANA** | The actual Grafana dashboard at a configured `/d/<uid>/<slug>` URL, filtered to the selected node with `?var-<name>=<value>&kiosk`. | `grafanaVariableValue` |
| **OPERATOR** | The AR-IMMS frontend route `/monitoring/{rackId}/{nodeAssetId}` for other authorized web functions. | `operatorRackId`, `operatorNodeId` |

Both actions use the same optional `IServerDashboardWebView` adapter. If no adapter is available, they open the verified HTTPS URL in Quest Browser. **This repository still has no Vuplex SDK or adapter, and all deployed URLs and node values are blank. Neither embedded page is working yet.** The browser fallback leaves the XR scene while the browser is in front.

To show the data flow before real endpoints arrive, use the [local sample demo](../Demo/GrafanaSample/README.md): Unity draws 12 saved points per node, and a separate Docker stack feeds synthetic values through OpenTelemetry Collector, Prometheus, and a real Grafana dashboard on the desktop.

The Grafana action builds a fresh URL from the selected Unity `ServerNode`. It rejects HTTP, URL credentials, pre-existing query parameters, and missing node values. The `kiosk` parameter hides Grafana navigation; it does not restrict permissions. The Grafana dashboard must use its variable in **every** relevant panel query so switching nodes changes the entire dashboard. See Grafana's [dashboard URL variables](https://grafana.com/docs/grafana/latest/visualizations/dashboards/build-dashboards/create-dashboard-url-variables/) and [kiosk mode](https://grafana.com/docs/grafana/latest/visualizations/dashboards/use-dashboards/).

## Configure Grafana for the selected server

1. Have the Grafana owner provision one server dashboard and a single node variable, for example `host_id`. Confirm that every panel filters by that variable and that two distinct node values show distinct data. Use the dashboard's saved time range and auto-refresh settings; choose a refresh interval that matches telemetry cadence.
2. In `MRLab > UIManager > Server Dashboard Window Manager`, set **Grafana Dashboard Url** to the deployed HTTPS dashboard URL, such as `https://grafana.example/d/server-uid/server-metrics`. Do not include a query string or token. Set **Grafana Variable Name** to the exact Grafana variable name without the `var-` prefix.
3. In each of the eight **Node Mappings**, enter the verified **Grafana Variable Value** for the corresponding `unityNodeId`. This value must be the label/value Grafana uses for that physical node; do not derive it from the scene hostname unless the monitoring owner confirms the mapping.
4. Open two different Unity nodes. Their **GRAFANA** actions must produce different `var-...` values and show the correct dashboard data after browser/WebView authentication. A blank or invalid mapping leaves the button unavailable.

## Keep other web functions separate

The **OPERATOR** action retains the verified AR-IMMS frontend route:

```text
https://<AR_IMMS_UI_HOST>/monitoring/{RACK_ID}/{NODE_ID}
```

Set **Operator Page Url Template** to that HTTPS template, then fill each node's `operatorRackId` and `operatorNodeId`. `operatorNodeId` is frontend `NodeEntity.id`, not monitoring `nodeCode` or Grafana's variable value. The route was verified in frontend commit `445251f2faab99e555c8122f0ea6be7fda95c6ef`: [route construction](https://github.com/AR-IMMS/ar-imms-frontend/blob/445251f2faab99e555c8122f0ea6be7fda95c6ef/src/components/common/hierarchical-tree/NodeItem.tsx#L41-L44), [route page](https://github.com/AR-IMMS/ar-imms-frontend/blob/445251f2faab99e555c8122f0ea6be7fda95c6ef/src/app/%28private%29/%28web-dashboard%29/monitoring/%5BrackId%5D/%5BnodeId%5D/page.tsx#L10-L29).

For the AR workflow, prefer a focused, read-only operator route that exposes only the web functions technicians need. Hiding administration controls is a UI choice; the backend must enforce the technician's permissions. The Grafana dashboard stays the source of full charts, while the native Unity panel stays the source of quick AR context.

## Enable in-scene WebView after the SDK is supplied

1. Import the licensed [Vuplex 3D WebView for Android](https://developer.vuplex.com/webview/getting-started) package and run its Quest example on the target headset. The package is absent from this project; do not claim an embedded panel until this succeeds.
2. Implement one reusable `MonoBehaviour` adapter for `IServerDashboardWebView` and assign it to **Dashboard Web View**. The adapter should show either URL on a world-space WebView surface, with Quest ray click/scroll, close/back, and keyboard behavior. Reusing one surface avoids keeping eight live browser engines for eight native node windows.
3. Allow navigation only to the reviewed Grafana and AR-IMMS HTTPS origins. Handle redirects and pop-ups deliberately; block `file:`, `content:`, `data:`, `javascript:`, custom schemes, and downloads unless a reviewed workflow needs them.
4. Authenticate Grafana and the operator page through their own browser session or a reviewed SSO flow. Use read-only Grafana Viewer/folder permissions for technicians. Never place access or refresh tokens, Grafana service-account tokens, or cookies in a URL, serialized scene, APK asset, or Unity log. A direct WebView navigation does **not** require Grafana's `allow_embedding` iframe setting; that setting is for iframe embedding. See Grafana's [configuration reference](https://grafana.com/docs/grafana/latest/setup-grafana/configure-grafana/).

## Acceptance on Quest

- Two selected physical nodes load different Grafana values; every chart belongs to the selected node and refreshes from the same Grafana deployment used on the web.
- **OPERATOR** opens the matching AR-IMMS route without exposing unrelated administration to the technician role.
- Both pages handle login expiry, `403`, Wi-Fi loss, and return to Unity without showing another node's data. Test ray click, scroll, text input, close/back, sleep/wake, memory, and frame time on the headset.
- Native node selection, highlight, drag/resize, Network and Power views, and the eight-node rack still work.

Until Vuplex is installed, test the URL and authentication flow through Quest Browser. [Unity `Application.OpenURL`](https://docs.unity3d.com/ScriptReference/Application.OpenURL.html) opens the device browser, not a texture inside the Unity panel.
