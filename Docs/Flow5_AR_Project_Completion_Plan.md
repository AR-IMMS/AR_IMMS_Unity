# Flow 5 AR maintenance project completion plan

**Reviewed:** 27 November 2026  
**Scope:** finish the Unity Quest client for ticket-driven maintenance and integrate it with the first four AR-IMMS flows. Treat the first four flows as nearing completion according to the project team; their deployed APIs and acceptance results still need to be handed over.

## Required app startup experience

On launch, show **Scan Rack QR**. A recognized local code opens the rack overview and node selection. The technician signs in from the rack or selected node panel to access protected information. Unity then calls the authenticated [Asset & Topology QR resolver](https://github.com/AR-IMMS/core-backend/blob/dev/api/v1/asset-topology.yaml), requires `target_type=rack`, and validates the canonical Rack ID plus the eight Node Asset IDs and positions from the rack-filtered Asset list. Only verified results unlock live details. An unknown code stays at the verification step with a scan-again option. The local demo label `ARIMMS-DEMO-RACK` opens the model overview only.

For the first PoC, support the **one rack represented by the existing `MRLab` model**. The student demo uses several laptops in fixed positions on a physical rack. On a verified physical QR scan, Unity uses the QR pose to place a scaled, translucent rack overlay; the technician can nudge its position, turn it, and resize it until each of the eight node slots matches a laptop. The active node gets a bright front outline while the rest of the rack stays faint so passthrough remains visible. Manual code entry has no QR pose and therefore keeps the earlier movable model beside the user. Reject other rack IDs until their 3D models and mappings exist. A later Node QR scan in Flow 05 independently verifies the maintenance target Asset.

The installed MRUK package provides QR detection and decoded string payloads directly through `MRUKTrackable`; the scene now enables QR tracking and has a startup panel. This path uses the existing Scene permission, not passthrough camera access or a separate QR decoder. Test detection on Quest 3/3S with a physical label; Editor testing uses the manual-code field. See [Meta's MRUK QR tracking guide](https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-qrcode-detection/). Do not assume Editor passthrough preview proves on-device scanning.

## Decision to settle first

Use the [accepted shared Flow 5 business baseline](https://github.com/AR-IMMS/shared-docs/blob/main/business/05-incident-maintenance-ai-ar.md) as the implementation source unless the team formally revises it. The local [swimlane](../Maintenance%20Activity%20Management%20-%20Flow%205%20Swimlane%20Horizontal.png), [state diagram](../Maintenance%20Activity%20Management%20-%20Flow%205%20State%20Machine.png), and `Maintenance Activity Management - Flow 5.docx` are useful design drafts, but differ materially:

| Topic | Local draft | Accepted shared baseline |
| --- | --- | --- |
| Initiation | Incident Ticket is required | Valid Ticket is required; Incident is optional |
| Technician | Separate Activity assignment/reassignment | Inherit the source Ticket assignee |
| Lifecycle | `PLANNED`, `IN_PROGRESS`, `COMPLETED`, `CANCELLED`; cancellation shown after work starts | Add `ABORTED` for work stopped after start; `CANCELLED` is before start |
| Verification | Separate verification Activity and operator review appear in the main path | Result checks are optional inside the Activity; separate verification is not mandatory |
| Work scope | Draft centers on one selected target | One Activity may cover multiple registered Assets; inspection-only completion is valid |
| Outcome | Review/handover path can suggest success | Completion records the actual result, including partial or `UNRESOLVED`; it does not resolve the Incident or close the Ticket |

**Output of this gate:** one signed-off state/permission matrix and a revised local diagram. Resolve the separate [Flow 01 asset `MAINTENANCE` state coordination proposal](https://github.com/AR-IMMS/shared-docs/blob/main/business/01-infrastructure-asset-management.md#br-14--maintenance-state-coordination-proposed-pending-flow-05) before wiring that state change. Do not infer it from Activity start or from a QR scan.

## Current project state

| Area | Verified in this workspace | Missing for completion |
| --- | --- | --- |
| Rack and XR | `MRLab` contains eight `ServerNode` objects, selectable rack visuals, network/power guides, and native dashboard windows. The connected Unity Console showed no current errors during this review. | Full controller/Quest regression on all eight nodes and maintenance UI; review Meta XR Project Setup's outstanding recommended fixes. |
| Startup QR | `MRLab` has MRUK QR tracking, a ray-interactive scan/manual-code panel, native IAM login/refresh/logout gate, HTTPS QR resolution, a paginated rack-filtered Core Asset lookup, and an eight-node identity gate before rack reveal. | Set the deployed API origin, expected Rack ID, eight Core Node Asset IDs, and optional QR extraction pattern; verify IAM and the physical label on Quest. |
| Native metrics | Saved Grafana sample is shown; `MonitoringApiClient` and 30-second polling are coded with identity/freshness checks. | Live mode is off; API origin, user login, and eight real ID mappings are blank. |
| Full web dashboard | Dashboard button and verified HTTPS URL builder exist. | Operator origin and IDs are blank; no in-scene WebView SDK/adapter. Current valid route would open the device browser. |
| Maintenance | Legacy `UIManager` contains **APPLY MAINTENANCE**, which only changes local mock CPU/memory/temperature to Healthy. | No ticket Activity client, QR resolution, checklist, evidence submission, lifecycle, or audit-backed maintenance action exists in Unity. This simulation must not be presented as a real repair. |
| Backend and web integration | Public Core `dev` currently lists IAM, Asset & Topology, Audit, and Agent Management modules; Asset & Topology publishes a QR resolution contract. The public frontend dashboard routes include tickets but no maintenance page. | The team's in-progress Flow 04/05 code and deployment may be ahead of public `dev`; obtain the actual branch, API contract, web screen plan, and test results from the coworker. |

## Ordered work

| Owner | Main responsibility |
| --- | --- |
| Backend architect and first-four-flow team | Confirm the shared contract, implement the Flow 05 API and ownership checks, provide fixtures, and settle cross-flow state policy. |
| Unity/AR owner | Build the Quest technician view, QR/Asset identity check, contextual rack overlays, checklist, and evidence/outcome client. |
| Web frontend owner | Add the Flow 05 Activity list/detail and review views needed by the Operator/Ticket Owner; use the same Activity API and canonical Ticket reference. |
| Both teams | Test one physical server end to end, then expand to eight nodes and the negative cases. |

### 1. Agree the cross-flow contract with the backend architect

Ask the coworker for the deployed or integration-branch contracts and two safe fixtures for each handoff:

- **Flow 04 → 05:** canonical Zammad Ticket ID, current assignee/owner, linked Incident if any, related Asset IDs, and authorization for creating/reading an Activity. Zammad stays the Ticket source of truth; [Flow 04](https://github.com/AR-IMMS/shared-docs/blob/main/business/04-ticket-management.md) owns closure and assignment.
- **Flow 01 → 05:** one valid physical Rack QR sample, its expected canonical Rack ID and current details, stable Node Asset IDs/placements for the rack, active QR lookup/resolve API, and allowed manual identification fallback. The published Asset API describes `GET /api/v1/asset-topology/qr/{value}` and rack-filtered Asset listing; confirm the deployed contract. A QR identifies a record; it does not provide a reliable 3D anchor.
- **Flow 03 → 05:** monitoring/Incident context, timestamp, status, and what to display when data is missing or stale. Incident resolution remains outside the maintenance Activity.
- **Flow 05 Core API:** create/read Activity, start, append progress/findings, submit outcome/evidence, complete, cancel before start, abort after start, and list Activity history. Agree required fields, multi-asset association, permitted actors, error codes, optimistic concurrency/idempotency, and attachment upload. The server enforces all transitions and writes actor/time/target audit records.
- **Access:** human Quest sign-in and token refresh, least-privilege technician permissions, secure evidence upload, and behavior when offline or logged out. Do not place service or Grafana tokens in the APK or URLs.

**Exit check:** a contract test can create an Activity from a real Ticket, resolve the correct Asset QR, reject a wrong QR/unauthorized user, and return an auditable outcome. Build the Unity client against this contract, not guessed endpoints.

### 2. Prove one headset vertical slice

Use one real Ticket and one assigned server. On Quest launch, scan the Rack QR, resolve it, align the translucent rack over the fixed laptop arrangement using the QR pose and calibration controls, and load its current Node Assets. Manual code entry verifies identity but has no pose, so it presents the movable rack beside the user. Then open the assigned Activity, show Ticket/Asset/Incident context, resolve the physical Node QR when applicable, compare its canonical ID with the Activity target, and highlight that server in the rack. Test QR alignment and the authorized manual-code fallback on Quest early.

Show a short human-reviewed checklist/runbook. Let the technician mark a step, enter an observation, and submit a text outcome through the Flow 05 API. Start with inspection-only work and an `UNRESOLVED` result so the app cannot imply that selecting a button repaired a server. Keep the local `ApplyMaintenance()` simulation confined to a clearly labeled demo path or remove its production control.

**Exit check:** the same Activity, actor, Ticket, Asset, step, timestamp, and outcome are visible after reopening the web and Quest clients; the Ticket remains open and any Incident remains independently managed.

### 3. Complete Flow 5 behavior and AR guidance

Expand the vertical slice to multiple Assets and a technician's assigned Activity list. Present relevant live metrics and rack/network/power context without claiming stale data is healthy. Provide contextual overlays and guided steps, but keep AI suggestions advisory and human-reviewed. Record progress, blockers, findings, and evidence references per target Asset. Support `PLANNED → IN_PROGRESS → COMPLETED`, pre-start `CANCELLED`, and post-start `ABORTED`; preserve history on retries. Add optional result checks without making a separate verification Activity mandatory. Build the matching web Activity list/detail and Operator/Ticket Owner review screens against the same API; the Quest view covers the field technician tasks.

For any controlled action that affects infrastructure, require the backend's permission and confirmation path, execute through its approved service, and show the recorded result. Unity must not silently mutate telemetry or Asset lifecycle. Decide the Flow 01 maintenance-state policy with the backend architect before implementing it.

**Exit check:** accepted [Flow 5 criteria F5-AC-01 through F5-AC-12](https://github.com/AR-IMMS/shared-docs/blob/main/business/05-incident-maintenance-ai-ar.md#11-acceptance-criteria) each have a concrete demo or test result.

### 4. Finish the two monitoring displays

Receive the monitoring API origin, human authentication contract, and eight verified `nodeCode`/response-ID mappings; enable native live mode only after normal, warning, stale, and wrong-node responses pass on Quest. Separately configure the AR-IMMS operator-page origin and eight rack/frontend Asset IDs so **OPEN WEB** opens the same physical node. If the team requires the exact Grafana UI in-scene, agree the Grafana dashboard/variable/auth contract and import the licensed Vuplex Android package before adding a WebView adapter. The native panel and web page fetch their own data and may refresh at different moments; compare IDs, UTC time range, units, and values rather than expecting frame-perfect synchronization. See the [telemetry handoff](ARIMMS_Real_Data_Integration_Handoff.md) and [WebView guide](OperatorWebDashboardIntegration.md).

**Exit check:** two selected servers display distinct verified live values; the corresponding web page opens for each; no demo values appear during API failure.

### 5. Finish the Quest release gate

Build from the current scene and test on the target headset: every server ray selection and highlight; QR/manual identification; panel drag/resize/scroll/keyboard; UI legibility around the rack; app pause/resume; and network loss. Exercise wrong Asset, unavailable telemetry, denied permissions, duplicate submission, failed evidence upload, cancellation, abort, partial outcome, and Ticket review. Record the API version, build, test account role, and sanitized evidence for each result. Fix the Android SDK/build configuration if the earlier OpenGL-version query error still occurs; do not assume an old APK contains the current code.

**Project done when:** launch requires a valid Rack QR (or an explicitly authorized fallback) before showing the matching 3D rack and current details; the physical QR mode aligns a readable hologram over the laptop arrangement on Quest; the Flow 5 acceptance criteria pass on Quest; the first four flows supply the agreed identities and contexts; the native/web monitoring paths show verified real data; no simulated maintenance action is presented as real; and Ticket/Incident/Asset state remains controlled by its owning service.

## Suggested next meeting

Take the local Flow 5 diagrams and the accepted shared baseline to the backend architect. Decide the six discrepancies in the first table; obtain one real Rack QR and its canonical Rack/Node mapping; request the five contract groups in step 1; and select one Ticket plus one physical server for the first end-to-end Quest slice. This gives both teams a small, testable integration target.
