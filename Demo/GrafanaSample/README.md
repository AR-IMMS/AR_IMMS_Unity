# Sample telemetry flow and Grafana chart preview

This is a **local synthetic demo**, not a connection to real laptops. It lets you show your coworker both current paths before the deployed API, node IDs, authentication, and HTTPS Grafana URL exist.

![Three-node saved-data preview](sample-data-preview.png)

The image is a static preview of the saved readings. The portable Windows demo below opens those readings in Grafana.

```text
Saved Grafana frame (8 nodes, 12 points each)
  ├─ Unity GrafanaSampleAdapter → native quick panel + three history charts
  └─ sample exporter → OpenTelemetry Collector → Prometheus → actual Grafana dashboard

Later: real laptops/agents → Collector → Prometheus → Grafana dashboard
                                 └─ authenticated monitoring API → native Unity panel
```

The two demo branches start with the same saved node values. Grafana's exporter adds a small live oscillation at scrape time, so its chart history will differ from Unity's fixed sample history. The actual production branches will synchronize by using the same real telemetry source and verified node mapping.

## View the native Unity sample now

1. Open `Assets/Scenes/MRLab.unity` in Unity and press **Play**.
2. Select **Tools → DatacenterXR → Preview Saved Grafana Charts**. This Editor-only preview reveals a clearly marked **SAMPLE / NOT VERIFIED** rack and opens `node-01` without requiring the Core QR service.
3. Inspect its CPU, memory, temperature, and three history charts. Select another rack node or open its window to compare. `node-02` is Warning; `node-03` is Critical; `node-05` has missing memory; `node-06` is stale.
4. Stop Play to leave the preview. This menu is not compiled into the Quest app and does not bypass the production QR identity gate.

The saved Grafana frame at `Assets/Data/GrafanaSamples/server_metrics_data.json` now has 12 historical points per node (96 rows). Its latest values still match the original fixture. To regenerate the deterministic history from the latest rows, run `node Demo/GrafanaSample/expand_unity_sample.mjs` from the project root.

## Open the same saved samples in Grafana

On this Windows workspace, [Start-SavedGrafana.ps1](Start-SavedGrafana.ps1) starts the portable Grafana in `.codex_tmp/grafana-local`. Open the [saved sample dashboard](http://127.0.0.1:44258/d/arimms-saved-nodes/ar-imms-saved-node-samples?var-node_id=node-01) and use **Node** to choose a server. Grafana uses its built-in TestData source for the original timestamps and values. The dashboard time range is fixed to the saved capture. For the embedded panel, install the [local Quest APK](../../Builds/Flow5-Quest-Local/README.md), keep USB attached, and select **Grafana** from the verified server's dashboard. [Grafana TestData documentation](https://grafana.com/docs/grafana/latest/datasources/testdata/)

To view it in Quest Browser, keep the headset connected over USB and forward the Grafana port. Then open the same dashboard URL in Quest Browser.

```powershell
$adb = 'C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe'
& $adb reverse tcp:44258 tcp:44258
```

## View actual Grafana charts with synthetic data

Docker Compose is needed on your computer. It is not available in the current work environment, so the containers and dashboard have not been started or visually checked here.

1. In `Demo/GrafanaSample`, copy `.env.example` to `.env` and replace the demo password. Keep `.env` private.
2. Run `docker compose up -d` in that directory. The stack starts the sample exporter, OpenTelemetry Collector, Prometheus, and Grafana. The UI ports bind only to your desktop's `127.0.0.1`.
3. Open `http://localhost:3000` and sign in as `admin` with the password from `.env`. Open **Dashboards → SAMPLE / AR-IMMS server telemetry**. The provisioned Prometheus data source and dashboard should appear automatically.
4. Use the **Demo node** selector: compare `node-01`, `node-02`, and `node-03`. Grafana refreshes every 10 seconds; allow about 30 seconds for the three trend charts to collect several points. `node-05` shows missing memory; `node-06` reports offline with no metric series.
5. Inspect the Prometheus source at `http://localhost:9090`; query `arimms_cpu_usage_percent{node_id="node-01"}` and compare it with the Grafana CPU panel. Stop the stack with `docker compose down`.

The Compose dashboard UID is `arimms-sample-nodes` and its variable name is `node_id`. A node-specific URL uses `?var-node_id=node-01&kiosk`. Use Grafana's **Share** action to copy the exact dashboard path from your running instance. For a deployed Grafana dashboard, enter its Quest-reachable HTTPS URL in **Grafana Dashboard Url**, set **Grafana Variable Name**, and fill the eight verified values. The embedded local test uses the saved sample dashboard at port 44258.

## What to ask the backend/monitoring coworker for

- A Quest-reachable HTTPS Grafana dashboard URL and the exact node variable used by **every** dashboard panel.
- Eight verified mappings: Unity `node-01`–`node-08` → Core Asset UUID/U position → monitoring `nodeCode`/response ID → Grafana variable value.
- An authenticated monitoring API for the native panel, plus user login/refresh/logout behavior. The Unity panel does not query Prometheus or Grafana directly.
- Read-only Grafana access and a dashboard refresh interval suited to the real scrape cadence. Kiosk mode hides navigation but does not grant or restrict access.

See [AR-IMMS real-data handoff](../../Docs/ARIMMS_Real_Data_Integration_Handoff.md) and [Grafana/WebView setup](../../Docs/OperatorWebDashboardIntegration.md) for the production steps. The local Collector uses the documented [Prometheus receiver and exporter pipeline](https://opentelemetry.io/docs/collector/configuration/), and the dashboard uses Grafana's [URL variable](https://grafana.com/docs/grafana/latest/visualizations/dashboards/build-dashboards/create-dashboard-url-variables/) behavior.
