# Flow 5 delivery plan — deadline 10 December 2026

**5 December update:** The detailed backend/frontend handoff, package list, secure access requirements, and capstone script are in [Flow5_Capstone_Implementation_Plan_2026-12-05.md](Flow5_Capstone_Implementation_Plan_2026-12-05.md). Use its revised 5–10 December gates for current scheduling.

**Prepared:** 3 December 2026  
**Owner:** Unity/AR developer, with Core/backend and web owners supplying the interfaces below.  
**Source of truth:** [accepted Flow 5 business baseline](https://github.com/AR-IMMS/shared-docs/blob/main/business/05-incident-maintenance-ai-ar.md). The older local diagrams differ on assignment, abort, and verification; revise them only after the team agrees on the accepted baseline.

## Outcome to demonstrate on 10 December

An authorized technician signs into Quest, scans the demo rack QR, sees the eight correctly mapped laptops as a translucent rack, opens an Activity created from an assigned Ticket, verifies the intended Node Asset, reviews a checklist, records an inspection and truthful outcome, and submits it. Reopening the Activity in Quest and the operator web app shows the same actor, time, Ticket, target Asset, steps, evidence references, and outcome. Completing the Activity does **not** close the Ticket, resolve an Incident, or silently change Asset lifecycle. Show a two-Asset Activity and the cancel/abort paths as separate test cases. The native metric panel and Grafana are supporting context; they do not own maintenance state.

## Current starting point

- Ready in Unity: one eight-node `MRLab` rack, node selection/highlight, hologram mode, QR/manual-code startup panel, native sign-in, Core rack QR resolver, paginated rack Asset lookup with exact identity/U-position gate, saved sample charts, live monitoring client, and Quest Browser dashboard fallback.
- Not yet implemented: Maintenance Activity HTTP client or UI, Node QR comparison with an Activity target, checklist/progress/outcome/evidence submission, and server-backed lifecycle actions. `APPLY MAINTENANCE` changes mock values locally and must not appear as a real repair.
- Not yet verified: deployed Core/monitoring/Grafana responses, the eight live IDs, physical QR scanning, passthrough alignment, controller rays, keyboard, and actual Quest behavior. A 3 December development APK built successfully, but that does not establish device acceptance.

## Immediate coworker handoff — request on 3 December

Ask for one versioned integration packet in a shared location. **Do not send passwords in documents or chat.**

| Priority and due | Owner | Exact material needed |
| --- | --- | --- |
| P0, 3–4 Dec | Core/Flow 5 | Deployed or integration-branch **Flow 5 OpenAPI**, base URL, commit/version, and JSON examples for assigned Activity list/read, create from Ticket, start, save checklist/progress/findings, submit evidence/outcome, complete, cancel before start, abort after start, and history/audit. State required fields, outcome vocabulary, multi-Asset representation, actor/target timestamps, error bodies, 401/403/404/409/422 behavior, retry/idempotency and concurrent update rules. Route names must come from the contract; Unity should not invent them. |
| P0, 3–4 Dec | Core/Flow 4 | One seeded valid Ticket assigned to the test technician, its canonical Ticket ID, optional linked Incident ID, two target Asset IDs, and read access/assignee rules. Confirm who may create an Activity and whether Quest does so or only reads Activities created on web. Supply a second Ticket without Incident. |
| P0, 3–4 Dec | Asset & Topology | Quest-reachable HTTPS Core origin with trusted certificate; native IAM behavior and a technician account delivered securely; one active printed Rack QR and two Node QR labels with exact decoded values; Rack UUID; eight Node Asset UUID/U-position/laptop pairs; sanitized QR resolver and paginated Asset list responses. Also give wrong/inactive QR and denied response samples. |
| P0, 4 Dec | Core/Flow 5 + Flow 1 | Signed-off state/permission matrix. Decide whether Activity start changes Asset lifecycle to `MAINTENANCE`, which work types trigger it, overlap/abort behavior, and which public Asset API performs the change. Until decided, do not wire automatic Asset lifecycle changes. |
| P1, 5 Dec | Core/Flow 5 | Running integration environment with the seeded Ticket, Activity API, audit persistence, and a way for the web client to read the submitted outcome. Provide a sanitized inspection-only `UNRESOLVED` fixture, a partial recovery fixture, two-Asset fixture, and cancellation/abort examples. Confirm evidence requirements: text/URL references for the PoC; add photo upload only if the API and Quest permissions are ready. |
| P1, 5–6 Dec | Web owner | Operator web Activity create/list/detail/review route, access policy, and deep link or route template. The web app should use the same Activity API and source Ticket; Ticket review/closure remains Flow 4. |
| P2, 6 Dec | Monitoring/Grafana owner | Monitoring HTTPS origin, human read scope, eight Core Asset UUID ↔ monitoring node code ↔ response ID mappings, two fresh distinct response pairs, UTC freshness/units/threshold policy, and error fixtures. Grafana dashboard URL, exact node variable/value crosswalk, Quest-compatible viewer login, and two node-filtered examples. These enable real context, not Activity persistence. |
| P2, 6 Dec | AI/runbook owner | Approved runbook/checklist template or evidence-based AI suggestion API and fixtures. Any AI draft is shown for technician review; it must never execute an action. A reviewed static runbook satisfies the checklist path if AI is not ready. |

## Day-by-day critical path

| Date | Unity/AR work | Integration and test gate |
| --- | --- | --- |
| **3 Dec** | Freeze the accepted Flow 5 scope; send the packet request; establish a test ledger for F5-AC-01…12. Identify the one-Ticket, one-Node inspection script and the second-Asset script. | Core/web owners name an API/environment contact and dates. Record unresolved Asset lifecycle policy explicitly. |
| **4 Dec** | Build a thin Activity model/client against the actual contract or sanitized fixtures. Add native assigned-work list/detail shell and context fields. Install current APK on Quest; check native sign-in, QR detection, manual fallback, rack alignment, eight highlights and panel rays. | **Hardware gate:** physical QR scanning and controller interaction work, or defects are logged for immediate repair. **Contract gate:** Activity schema and seeded Ticket/IDs are available. |
| **5 Dec** | Implement one Activity path: list/read, start, Node QR resolve and compare to Activity `assetIds`, reviewed checklist, observation, text evidence reference, outcome, complete. Hide or relabel the legacy mock maintenance action. | **Backend gate by end of day:** Activity API is deployed and accepts a real Ticket; no orphan or unauthorized Activity. If missing, continue UI against fixtures but mark live Flow 5 at risk. |
| **6 Dec** | Run one real Quest-to-Core inspection-only `UNRESOLVED` slice; reload Quest and web to verify persistence and audit. Fix identity/auth failures first. | **Vertical-slice gate:** same Ticket/Activity/Asset/actor/time/outcome in both clients; Ticket and Incident unchanged. This is the main deadline predictor. |
| **7 Dec** | Support a two-Asset Activity, target-specific findings, cancellation before start, abort after start, and truthful partial outcome. Add result-check display where data exists. | State/permission tests: invalid transitions, wrong QR, wrong technician, duplicate submit, stale version and retries all fail safely or preserve a single record. |
| **8 Dec** | Integrate approved runbook or reviewable AI draft; connect live monitoring/Grafana context if the separate mapping and HTTPS details are ready. Refine hologram alignment and UI legibility. | Normal/warning/stale/missing telemetry; two nodes distinct; no claim of recovery from a chart. Photo evidence or WebView is optional unless its contract/package is already available. |
| **9 Dec** | Freeze features, build release-candidate APK, and run the full headset regression. Record screen/video evidence and API/audit snapshots for each acceptance criterion. | Eight-node ray/highlight/panel test; Wi-Fi loss, pause/resume, expired token, wrong label, denied access, duplicate action, evidence failure, and CPU/frame-time review. Fix only blocking defects. |
| **10 Dec** | Rebuild once from frozen sources; rerun the critical path on the exact APK to be demonstrated. Deliver APK, configuration notes, test ledger, known limitations, and demo script. | Go/no-go: one complete live Activity path, identity and authorization proof, all F5-AC-01…12 evidence or an explicit failed criterion. Never present fixture/mock data as live. |

## Test ledger and pass criteria

Record **build ID, API version, account role, Ticket ID, Activity ID, Asset ID, test time, expected result, actual result and evidence link** for every run. Redact tokens and personal details.

| Tests | Required evidence |
| --- | --- |
| **F5-AC-01, 02** | Valid Ticket creates Activity with inherited assignee; assigned technician sees Ticket/Asset/optional Incident context; missing Ticket or unauthorized user is rejected. |
| **F5-AC-03, 10** | Technician selects/reviews a runbook or AI draft before use; suggested action cannot execute by itself. |
| **F5-AC-04, 11** | Rack and target Node QR resolve to canonical IDs; wrong Node blocks the work step; QR/highlight alone makes no Ticket, Incident or Asset state change. Manual identification is clearly recorded as manual. |
| **F5-AC-05** | One Activity covers two Assets, and each observation/action has the correct Asset ID. |
| **F5-AC-06, 07** | Inspection-only Activity completes with real notes/evidence and `UNRESOLVED`; separate partial-outcome case records what was done and observed. Missing telemetry stays unknown. |
| **F5-AC-08** | `PLANNED → IN_PROGRESS → COMPLETED`, `PLANNED → CANCELLED`, `IN_PROGRESS → ABORTED`; wrong transitions and duplicate submissions are rejected without duplicate records. |
| **F5-AC-09, 12** | Completed Activity is visible in web/Quest audit with actor, UTC time, Ticket and Assets; Ticket remains open and Incident remains independent. |

Testing levels: (1) fixture/contract parser and state tests in Editor; (2) server integration tests with seeded records and negative responses; (3) Quest device tests for scan, hologram alignment, rays, panels, input, network recovery and performance. Re-run the full critical path on the final APK, not only in Editor. The existing Unity data checks are a starting point, not Flow 5 proof.

## Decision points and deadline risk

- **By 4 Dec:** agree the accepted lifecycle, outcome vocabulary, permissions, and Asset-state policy. Do not substitute the older local diagram.
- **By 5 Dec:** receive a deployed Flow 5 Activity API. Without it, the Quest implementation can be shown with labeled fixtures, but the project cannot honestly claim an integrated Flow 5 by 10 Dec.
- **By 6 Dec:** complete one live Quest-to-Core-to-web slice. If this fails, prioritize identity, auth, and persistence over visual polish, live Grafana, photo upload or an in-scene WebView.
- **By 9 Dec:** freeze. If the required backend/web dependency is still absent, deliver a clearly labeled AR prototype, the failing acceptance ledger, and the exact missing interface; do not claim production integration.

## Scope ownership

**You (Unity/Quest):** technician Activity UI, QR/Asset binding, hologram and node highlight, reviewed checklist, observation/evidence/outcome entry, HTTP integration, device testing and demo capture.  
**Coworker (Core/backend):** authoritative Ticket/Asset/Activity/Incident contracts and data, Activity state machine/authorization/audit, seeded test environment, lifecycle coordination decision, and stable HTTPS access.  
**Web owner:** Activity initiation and outcome review, using the same Core record.  
**Monitoring/Grafana owner:** real metric endpoint and dashboard identity mappings.  
**Together:** sign off the F5-AC-01…12 ledger and one end-to-end demo.
