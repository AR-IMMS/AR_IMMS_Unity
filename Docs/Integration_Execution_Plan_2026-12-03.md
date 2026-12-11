# AR-IMMS to DatacenterXR integration execution plan

**Prepared:** 3 December 2026  
**Target:** one Quest demo rack with eight fixed laptop positions, real Core identities, live native metrics, a node-filtered Grafana dashboard, and a ticket-backed Flow 5 maintenance slice.

## Current starting point

- `MRLab` already has the rack QR startup screen, Core QR and paginated Asset readers, an exact eight-node identity gate, hologram alignment controls, eight selectable `ServerNode` objects, native sample charts, a staged monitoring client, and separate Grafana and operator actions.
- The scene now has a native IAM sign-in gate with in-memory access/refresh tokens and sign-out. It still has no deployed Core or monitoring URL, canonical Rack ID, eight Core Asset UUID/U-position mappings, live monitoring ID mappings, or Grafana URL/variable values. Native live mode is off. The in-scene WebView SDK and adapter are absent; the button can use Quest Browser after its URL is configured.
- `asset-topology.yaml` defines the Core QR and Asset-list calls used by startup. Its local copy now has the five schemas under `components.schemas`, and its shared [`baseline.yaml`](../baseline.yaml) dependency is included. It does not define monitoring, Grafana, login/refresh, or Flow 5 Ticket/Activity calls. The separate [published Core IAM contract](https://github.com/AR-IMMS/core-backend/blob/dev/api/v1/iam.yaml) describes native login, refresh, and logout; confirm the deployed service matches it.

## Stage 0 — Make the contract and test fixture usable

**Owner:** Core/backend architect. **Unity owner:** review the resulting fixture against the scene.

1. The local `asset-topology.yaml` copy has the five misplaced schemas corrected and the upstream `api/baseline.yaml` copied to the required relative path. The Core owner should apply the schema correction upstream, validate the complete OpenAPI package, and publish the exact version deployed for testing.
2. Supply the deployed HTTPS Core origin, a test human account or sign-in procedure with `asset:read`, and sanitized `200`, `401`, `403`, and `404` responses. Do not send a static access token for storage in Unity.
3. Have an `IT_ADMIN` assign one rack QR and export a printable PDF/SVG label. Supply the decoded QR value, canonical Rack ID, one resolver response, and all pages of the rack-filtered NODE Asset list.
4. Agree one eight-row identity table: Unity `node-01`…`node-08` → Core Asset UUID → U position → physical laptop. Confirm the seeded rack has exactly eight current NODE Assets in ACTIVE or MAINTENANCE state. If it does not, agree the model and identity-gate change before configuring Unity.

**Exit:** a validated contract and fixture reproduce the QR resolver and complete rack Asset list; the eight IDs and U positions are unambiguous.

## Stage 1 — Activate rack QR identification

**Owner:** Unity/AR owner; Core owner supplies the live fixture.

1. In `MRLab > DatacenterRuntime > RackQRStartup`, set the HTTPS Core origin without `/api/v1`, the expected Rack ID, and the eight expected Asset UUID/U-position pairs. Set `Qr Value Pattern` only if the printed QR contains a URL or wrapper rather than the opaque value.
2. The installed `RackNativeSignIn` component calls the published native `POST /api/v1/auth/login`, `/refresh`, and `/logout` routes, keeps tokens only in memory, and passes access tokens to `RackQrStartup` and the native dashboard. Confirm the deployed IAM service matches this contract and test with an authorized account. A forced password change must be completed in the operator web app before rack entry. Confirm the same human token is accepted by the monitoring API.
3. In Editor, test manual entry with valid, wrong-rack, inactive, malformed, unauthorized, and incomplete Asset-list fixtures. Then scan the printed label on Quest, align the hologram with the laptops, and check the eight highlights.

**Exit:** only the intended rack reveals; all eight model nodes match current Core Assets and positions. Failures leave the rack hidden with a retry path.

## Stage 2 — Replace sample native metrics with live monitoring

**Owner:** monitoring/backend architect for contract and deployment; Unity owner for configuration and client changes.

1. Supply the deployed monitoring OpenAPI or equivalent exact `overview`/`metrics` response schemas, HTTPS origin, human read permission, timestamp/units/threshold rules, refresh rate, and normal/warning/stale/unauthorized examples. Confirm whether temperature is available for every laptop; agree partial-data behavior if it is not.
2. Extend the identity table with monitoring `nodeCode` and expected response `nodeId` for each Core Asset UUID. Verify two nodes return different identities and values. Do not infer mappings from display names.
3. Check the existing `MonitoringApiClient` against the delivered contract, configure `ServerDashboardWindowManager`, and enable live mode only after response matching succeeds. Never show saved sample values as live data on API failure.

**Exit:** switching between two selected nodes switches verified live values and charts; stale, missing, wrong-node, and denied responses show an unavailable state.

## Stage 3 — Open the same node in Grafana

**Owner:** Grafana/observability owner for dashboard and access; Unity owner for URL configuration and Quest interaction.

1. Supply the deployed HTTPS `/d/<uid>/<slug>` dashboard URL, exact node variable name, eight verified variable values, a viewer login/SSO path, and refresh/time-range policy. Ensure every relevant panel uses that variable.
2. Extend the identity table with the Grafana variable value. Configure the Grafana action and test that two Unity nodes open two distinct filtered dashboards. Quest Browser is the available first route.
3. For the requested Grafana view inside a floating Unity panel, obtain/import the licensed Android WebView SDK, implement `IServerDashboardWebView`, and test login, controller ray, scrolling, keyboard, panel resizing, frame rate, and return to the rack on Quest. Keep the OPERATOR action separate for other web functions. Quest Browser remains the first integration checkpoint while the SDK is unavailable.

**Exit:** first, Quest Browser opens a correctly filtered real dashboard; then the same dashboard passes the in-scene WebView tests. Native and Grafana values use the same node identity, units, and comparable UTC range.

## Stage 4 — Implement one real Flow 5 maintenance slice

**Owner:** backend architect for the Activity API and rules; Unity/AR owner for technician UI; web owner for operator review.

1. Sign off the shared Flow 5 state and permission matrix. Supply Ticket/Activity endpoints for assigned work, start, progress, evidence, outcome, complete, pre-start cancel, post-start abort, and history, plus Node QR target verification and error/idempotency rules.
2. On Quest, open one assigned Activity for one verified Asset. Highlight that laptop's hologram slot, show a short checklist, record one observation, and submit an inspection-only `UNRESOLVED` outcome to the API. Confirm it appears after reopening the web and Quest clients. Keep Ticket closure and Incident resolution with their owning services.
3. Expand to multiple Assets, evidence, retries, permission failures, and the remaining accepted Flow 5 cases. Remove or clearly isolate the local `APPLY MAINTENANCE` simulation from the real workflow.

**Exit:** one Activity has the same actor, Ticket, Asset, timestamps, and outcome across clients, and its server-owned audit/history survives restart.

## Stage 5 — Quest release gate

**Owner:** Unity/AR owner with backend and monitoring owners present for failures.

**Current build evidence:** the 3 December development APK at `.codex_tmp/IntegrationReadiness_20261203_auth.apk` succeeded with 0 build errors. It has not been installed or exercised on Quest; the ADB daemon did not start in this work environment.

- Rebuild the current scene for Android; install that exact build on Quest 3/3S.
- Exercise physical QR scan, manual fallback, hologram alignment, all eight selections and highlights, network/power guides, panel ray/drag/resize/scroll, two live metric identities, Grafana login/filtering, pause/resume, and network loss.
- Exercise wrong rack/node, stale or missing telemetry, expired/denied token, duplicate Activity submission, failed evidence upload, cancellation, and abort. Record build number, API versions, test account role, and sanitized results.

**Project exit:** QR identity, live Unity metrics, node-filtered in-scene Grafana, and one auditable Flow 5 maintenance path pass on the target headset. No sample telemetry or local maintenance simulation is presented as real.

## Immediate exchange with the coworker

Start with **Stage 0's contract + fixture pack** and the monitoring/auth/Grafana/Flow 5 contract owners. The Unity team can prepare fixtures and Editor checks in parallel, but real-scene URLs, ID mappings, login, and Quest acceptance depend on those delivered values. Use the [real-data handoff](ARIMMS_Real_Data_Integration_Handoff.md) for field-level monitoring details and the [Flow 5 plan](Flow5_AR_Project_Completion_Plan.md) for the maintenance acceptance matrix.
