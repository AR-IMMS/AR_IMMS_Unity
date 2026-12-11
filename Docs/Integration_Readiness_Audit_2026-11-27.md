# DatacenterXR integration readiness audit — 27 November 2026

## Verdict

The Unity client is a working **offline XR demonstration and a prepared integration shell**. It is not yet an end-to-end real-data or Flow 5 application. Core QR resolution, monitoring, and the operator page have separate identity and authentication contracts; all three must be configured and verified against the same eight physical laptops before a live demonstration is claimed.

## Checks performed

| Area | Result |
| --- | --- |
| Unity import/compile | Passed after the audit changes. No source compile errors in the Editor. |
| Rack scene wiring | Passed: eight unique `ServerNode` IDs, eight front faceplates, colliders on every node, and assigned network/power route references on every node. The rack contains 339 renderer components, including inactive detail/guide objects. |
| Startup QR | Parser and rack-identity self-checks passed. A 129-character resolver value is rejected to match Core's 128-character path contract. Rack remains hidden at Play start until verification. |
| Saved Grafana demonstration | Eight node snapshots reload. Native data checks passed for healthy, warning, critical, missing, stale, wrong-node, and out-of-range values. |
| Operator URL | HTTPS-only template and URL encoding checks passed. The button cannot open a page while its route template/IDs are blank. |
| Hologram | Play checks confirmed original → faint rack → bright selected node → faint rack → original material restoration. A four-edge cyan outline appears on the selected node. |
| Node dashboard interaction | Play check opened two different node windows, confirmed both mappings and the second node's active outline, then closed all windows with count returning to zero. Quest ray, drag, resize, and keyboard input still need device testing. |
| Visual review | Scene View front/side/top/isometric captures show eight recognizable rack slots and detailed front panels. The first Play capture found the scan panel obstructing the rack; this was fixed by pinning it to the technician's left after verification. Hologram opacity and outline thickness were increased after a second capture. |
| Android manifest/toolchain | Passed: Android target, IL2CPP, embedded SDK/NDK, Scene permission, and generated `INTERNET` permission. A new development APK built successfully; see the device gate below. |

The repeatable data check is **Tools → DatacenterXR → Run Integration Data Checks**. It covers 13 contract and failure cases using local fixtures. The rack/visual checks above were performed in the current Editor scene, not on a Quest headset.

**Later 27 November prep:** The QR gate now checks the rack-filtered, paginated Core Asset list against eight configured Asset UUID/U-position pairs, and `RackQrStartup.SetAccessToken()` forwards the token to native monitoring. The native window has separate Grafana and operator web actions. The self-check now contains 25 cases. Both C# assemblies compiled using Unity's prior compiler response files, but the 25-case Editor check has not run: Unity batch mode exited before writing a log. The APK below predates these prep changes and must be rebuilt for device testing.

**Sample-flow preview:** The saved Grafana fixture now contains 12 synthetic points per node so native trends can draw. An Editor-only menu previews the rack and `node-01` without Core QR verification. A separate [local Docker demo](../Demo/GrafanaSample/README.md) stages sample exporter → OpenTelemetry Collector → Prometheus → provisioned Grafana dashboard. Its JSON and C# compiled/validated locally, but Docker is absent here, so the containers and Grafana visual rendering are not yet verified. The desktop loopback HTTP URL is intentionally not a valid Quest dashboard URL.

Editor Play mode teardown logged `OVRPlugin xrDestroySession` cleanup warnings after the checks. The dashboard checks themselves passed and the Console showed zero errors; confirm XR lifecycle behavior on the Quest build.

## Build and device gate

The development build of `Assets/Scenes/MRLab.unity` **succeeded** and produced [IntegrationReadiness_20261127.apk](../.codex_tmp/IntegrationReadiness_20261127.apk) (123,601,302 bytes). The [Unity build summary](../Library/BuildHistory/20261126-200947Z-a2b2e723/BuildReportSummary.json) reports `Succeeded`, **0 errors**, and 362 warnings. The tool call timed out after five minutes while Unity continued to build; the completed build report and newly dated APK are the final result. Most warnings are from Sentis shader variants; two OpenXR feature warnings say an older requested patch version was ignored. Unused URP shaders were stripped because no URP pipeline asset is active; the rack materials inspected in this scene use Unity's Standard shader.

ADB ran successfully with elevated local access, but `adb devices -l` returned **no attached device**. Therefore APK installation, Quest QR detection, passthrough visual quality, controller rays, keyboard, and frame timing remain untested. Connect the Quest and install this exact APK before calling the device gate passed.

## Missing items, in priority order

1. **Human sign-in wiring.** `RackQrStartup.SetAccessToken()` now forwards the runtime token to `ServerDashboardWindowManager.SetAccessToken()`, but no login component calls this entry point. The coworker must provide the human login, refresh, and logout contract; Unity must call it after login/refresh and with null on logout. Do not serialize tokens.
2. **Core rack QR configuration and identity proof.** Enter the HTTPS Core origin, modeled rack's canonical ID, and all eight canonical Node Asset IDs and U positions in `RackQRStartup > Node Assets`; the slots already identify `node-01` through `node-08`. The client pages the rack-filtered [Core Asset list](https://github.com/AR-IMMS/core-backend/blob/dev/api/v1/asset-topology.yaml) and checks all eight ID/position pairs before revealing the rack. Supply valid/wrong printed labels and test resolver and list responses on Quest. No live Core response has been verified yet.
3. **Live monitoring service and mappings.** `useLiveMonitoringApi` is off, the monitoring origin is blank, and all eight `nodeCode`/`expectedNodeId` values are blank. The frontend currently declares `/monitoring/nodes/{nodeCode}/overview` and `/metrics`, but [Core Agent Management](https://github.com/AR-IMMS/core-backend/blob/dev/src/modules/agent-management/README.md) does not ingest telemetry. The monitoring owner must provide a Quest-reachable HTTPS service, two distinct fresh node responses, token permissions, and all eight verified identity mappings. Then enable live mode and test 401/403, stale, and wrong-node responses.
4. **Grafana and other web functions.** The native window now has separate **GRAFANA** and **OPERATOR** actions. Grafana's HTTPS dashboard URL, variable name, and eight verified values are blank; the operator URL template and eight frontend ID pairs are blank. Configured actions can open Quest Browser. No in-scene `IServerDashboardWebView` implementation or Vuplex Android package is installed, so embedded rendering still requires the SDK, adapter, auth, ray/scroll/keyboard, and device performance checks. See the [Grafana/WebView guide](OperatorWebDashboardIntegration.md).
5. **Flow 5 maintenance.** No Activity/ticket/checklist/evidence client is wired to Core. The legacy `ApplyMaintenance()` button changes local mock values; it must remain clearly demo-only or be removed from the production flow. Agree the Flow 5 state/permission contract before implementing it. See [Flow 5 plan](Flow5_AR_Project_Completion_Plan.md).
6. **Physical and headset calibration.** Put the laptops in fixed slots and the rack QR at their front centre. The QR pose initializes alignment; the panel's position/turn/size buttons fine tune it only for the current session. Confirm all eight outlines align with the real laptops from front and side, ray selection and panels work, and passthrough remains readable. The rack has 339 renderers; measure Quest frame time in hologram mode and simplify transparent geometry if it misses the target refresh rate.

## Next integration sequence

1. Obtain one printed Rack QR, one test account with `asset:read`, the Core HTTPS origin, and the canonical rack plus eight Node Asset IDs/positions.
2. Install the newly built APK on Quest and test QR scan, permissions, alignment, and eight selections with the laptop arrangement.
3. Add the rack-filtered Asset list and reject any mismatched Unity node mapping before showing live identity.
4. Wire human auth to both existing token setters; configure the monitoring origin and eight response mappings; prove two nodes with distinct real values.
5. Configure the operator URL/IDs and test the Quest Browser route. Add Vuplex only when its licensed package and desired in-scene authentication path are available.
6. Implement the ticket-driven Flow 5 client against the coworker's accepted API, then run its acceptance checks on the headset.
