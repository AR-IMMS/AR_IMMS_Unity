# Flow 5 implementation and AR capstone plan

**Prepared:** 5 December 2026  
**Deadline:** 10 December 2026  
**Business source:** [accepted Flow 5 baseline](https://github.com/AR-IMMS/shared-docs/blob/main/business/05-incident-maintenance-ai-ar.md), acceptance criteria F5-AC-01 through F5-AC-12.

## 1. Target result and system boundaries

The capstone proves one real, persistent **ticket-driven Maintenance Activity** across the operator web app, Core backend, and Quest. The technician identifies a physical laptop's Node Asset, reviews guidance, records work and an honest outcome, then sees the same record after reopening it. A completed Activity does not automatically close its Ticket, resolve its Incident, or assert the node is healthy.

```mermaid
flowchart LR
  W[Operator web: Ticket and Activity] -->|Ticket ID and Asset IDs| M[Core: Maintenance Activity]
  T[Incident Workflow: Ticket source of truth] -->|current Ticket and assignee| M
  A[Core: Asset and Topology] -->|canonical Asset and QR lookup| M
  Q[Quest: scan, guidance, findings] <-->|authorized Activity API| M
  Q -->|read only context| N[Monitoring API and Grafana]
  M -->|audit facts| U[Core Audit]
```

**Existing in the local checkouts:** Core IAM permissions, Asset/QR APIs, an internal Asset maintenance-state command and Audit; frontend Ticket create/assign/status/evidence screens; Unity rack QR gate, eight-node hologram/highlight, native dashboard, and Quest Browser fallback. **Missing:** Core Maintenance Activity module/API, frontend Activity screens, Unity Activity client/target Node QR/checklist/outcome, deployed credentials/IDs, and on-headset integration proof. The frontend Ticket `Activity Timeline` represents Ticket events, not Flow 5 Maintenance Activities. The Ticket frontend calls a separate Incident Workflow service; that service's merged branch and deployment need verification.

## 2. Decisions to settle before coding the cross-service edge

| Decision | Required answer | Owner |
| --- | --- | --- |
| Ticket source | Which deployed Incident Workflow API returns a Ticket by canonical ID, current assignee, linked Incident, and Asset reference? How does Core authenticate to it? | Flow 4/backend architect |
| Activity creation | Which role creates an Activity from a Ticket, and is creation done on web only? What happens if the Ticket is reassigned after creation or after work starts? | Flow 4 + Flow 5 |
| Assets | One Activity may cover several Assets; define target `assetIds`, rack mapping, and how each finding/action names its target. A Ticket's current singular `assetRef` cannot be the Activity's only target representation. | Flow 5 + Asset owner |
| States and outcome | Accept `PLANNED`, `IN_PROGRESS`, `COMPLETED`, pre-start `CANCELLED`, post-start `ABORTED`; define exact outcome values including `UNRESOLVED` and partial recovery. | Flow 5 |
| Asset lifecycle | The older Asset spec says `EXECUTE/RESUME/ABORT` while accepted Flow 5 uses different states. Decide whether inspection-only work changes Asset lifecycle, overlap behavior, and the safe return-to-`ACTIVE` rule before invoking the existing Asset command. | Flow 1 + Flow 5 |
| Evidence and action | For the deadline, agree whether text notes and referenced metric/log evidence suffice. If a controlled restart is in scope, identify its owning API, explicit permission, confirmation and result contract; Unity must not directly mutate metrics or Assets. | Backend architect |

The accepted baseline permits inspection-only completion and a reviewed runbook template. A live AI endpoint, physical repair animation, standalone verification state, photo upload, and in-scene Grafana WebView are **not prerequisites** for the first truthful end-to-end Activity. If AI suggestions are shown, require human review and never let them execute operations.

## 3. Backend work package: Core Maintenance Activity

Implement one `maintenance` business module following Core's existing domain/application/presentation/infrastructure boundaries. Keep Ticket access behind a typed public client/port to Incident Workflow; do not copy its database, duplicate assignee state, or reach into another module's repository. Use the existing Asset & Topology public query/command contracts and IAM guard; publish a versioned `api/v1` OpenAPI file at the same time as the routes.

1. **Domain and storage:** Activity ID, source Ticket ID, immutable target Asset IDs, current assignee reference from Ticket, optional Incident reference, state, reviewed checklist/runbook reference, target-specific findings/actions, evidence references, outcome, version, creator/performer, and UTC timestamps. Persist Activity and audit facts; specify idempotent retries and concurrency conflicts.
2. **Creation/read:** authorized creator submits a valid Ticket and target Assets; server checks current Ticket/assignee and canonical Asset IDs. Support assigned-Activity list, Activity detail, and history. Return the context needed by Quest without exposing Ticket internals as a second source of truth.
3. **Transitions:** server enforces start, progress, complete with actual outcome, cancel before start, and abort after start with reason. Reject invalid states, unassigned technician, wrong Asset, missing Ticket, stale version, and duplicate submission. Completion must not call Ticket-close or Incident-resolve.
4. **Checklist and evidence:** store selected/reviewed runbook steps, per-Asset notes and action/result records, plus text or external evidence references. Add binary upload only when its owner, storage, permissions and retry policy are confirmed.
5. **Asset state:** connect the existing `requestMaintenanceStateChange` command only after the Flow 1/5 coordination policy is signed off. The caller must check Activity overlap and assignment; Asset & Topology owns its lifecycle rules. An inspection-only path can complete without an Asset-state transition when the agreed policy says so.
6. **Audit and tests:** record actor, Ticket, Asset, state/action, UTC time, and outcome in the existing audit path. Unit-test state rules and permissions; integration-test Ticket/Asset adapters and persistent retry/duplicate behavior against a test MongoDB replica set; run typecheck, lint, build and relevant e2e tests.

**Minimum API operations to specify, without guessing route names:** create from Ticket, list assigned, get detail/history, start, save checklist/progress/finding/action, attach evidence reference, submit outcome/complete, cancel, and abort. Define pagination, request/response envelopes, role checks, `401/403/404/409/422`, idempotency key or version rule, and error messages. Provide sanitized JSON fixtures for each operation.

## 4. Frontend work package: operator and technician web

Add a focused Maintenance Activity create action from Ticket detail, an Activity list/detail view, and outcome/history review. The web app reads the same Core Activity API that Quest uses. Its existing Ticket screens remain Flow 4; Ticket closure stays a separate operator decision. Show linked Ticket, current assignee, target Assets, state, per-Asset findings, evidence references and audit times. Route and role guards must hide disallowed actions, while the backend enforces permissions. Test create/review against one valid Ticket, missing Ticket, reassigned Ticket, unauthorized user and two target Assets. Frontend build/type checks must pass.

## 5. Unity/Quest work package: field technician

1. **Configure identity first:** use the existing native IAM sign-in; enter the deployed Core origin, canonical rack ID and all eight Node Asset UUID/U-position mappings. Verify one printed Rack QR and two Node QR labels. Keep the rack hidden on wrong or unauthorized QR.
2. **Add Activity client:** use the actual Flow 5 OpenAPI and current human access token. Build assigned list/detail, start, progress, complete, cancel and abort requests with retry/error handling. Never save tokens in a scene or APK. Display API errors rather than changing state locally.
3. **Bind the target:** after the Rack QR gate, show the Activity's Asset targets. Reuse the QR resolver in a separate **Verify Node** mode; compare its canonical `target_id` against the Activity's target Asset IDs and the selected Unity `ServerNode`. Wrong or ambiguous QR blocks physical work. Record an authorized manual identification separately if QR is unavailable.
4. **Field UI:** highlight only the selected node over the real laptop, keep the rest translucent, present Ticket/Incident/Asset context, approved checklist, target-specific notes, evidence reference and outcome entry. Keep native live metrics and Grafana as read-only context; stale data must say unavailable. Remove or clearly label the old mock `APPLY MAINTENANCE` control.
5. **Device behavior:** test rays, panel drag/resize/scroll/keyboard, QR permission and pose, laptop alignment, app pause/resume, expired token and Wi-Fi loss on the exact Quest model. Reopen an Activity to prove server persistence.

## 6. Required package, environment, information and access

### Software and physical package

| Required now | State / action |
| --- | --- |
| Core toolchain: Node `22.22.3`, pnpm `11.9.0`, NestJS dependencies from checked-in lockfile; MongoDB `rs0` test/deployment environment | Already specified by Core. Install with `pnpm install --frozen-lockfile`; do not add a new framework for Flow 5. Integration tests requiring transactions need the replica set. |
| Frontend toolchain: Node `22.22.3`, pnpm `11.9.0`, checked-in lockfile | Existing Next.js app. Its local checkout has no `node_modules`; install before build/test. |
| Unity `6000.6.0f1`, Android Build Support (SDK/NDK/OpenJDK), Meta XR SDK/MRUK/OpenXR packages in `Packages/manifest.json`, ADB and Quest 3/3S | Already configured in project; use matching Editor and install the final APK on headset. |
| Physical demo kit: several laptops at fixed rack positions, one printed Rack QR and at least two Node QRs, stable Wi-Fi, safe power arrangement, Quest and controller | Needed for physical identity and passthrough tests. Label each laptop with the exact seeded Node Asset. |
| Optional: licensed Vuplex 3D WebView for Android | Only for an in-scene Grafana page. It is not installed; use the existing Quest Browser fallback for the deadline unless a working licensed package and time for Quest performance testing are available. |

### Coworker handoff packet — needed before live integration

Provide a **versioned folder or archive** containing:

1. Flow 4 Ticket/Incident Workflow API contract and deployed HTTPS origin; Flow 5 Maintenance OpenAPI draft and final version; Core IAM and Asset/QR API versions; deployed commit IDs; clear ownership of each endpoint.
2. One seeded valid assigned Ticket and one no-Incident Ticket; canonical IDs, current assignee user ID, linked Incident (if any), two Node Asset UUIDs; sample Ticket read responses and a rule for reassignment. Supply a human technician account and operator account **through a secure channel**, not in this document.
3. One active Rack QR and two Node QR decoded values, Rack UUID/name, all eight Node Asset UUID/U-position/laptop pairs, and sanitized QR resolver plus paginated Asset-list JSON. Include wrong/inactive/unauthorized samples.
4. Sanitized Flow 5 JSON fixtures: one-Asset inspection-only `UNRESOLVED`; two-Asset Activity with target-specific findings; partial outcome; pre-start cancel; post-start abort; missing Ticket; wrong assignee; wrong Asset; duplicate submit; stale version; `401/403/404/409/422` errors; audit/history response.
5. Configuration names and provisioning procedure for HTTPS/TLS, Core-to-Incident-Workflow service authentication, IAM issuer/audience or JWKS verification, CORS if relevant, MongoDB replica set, audit/outbox, and evidence storage if used. **Private keys, signing secrets, passwords and long-lived tokens stay in the team's secret manager/environment; never put them in Git, Unity, QR labels, URLs or screenshots.**
6. Monitoring/Grafana packet for the AR context: Quest-reachable monitoring origin and human read permission; eight-way Asset UUID ↔ monitoring code ↔ response ID ↔ Grafana variable ↔ frontend node ID crosswalk; two fresh distinct response pairs, timestamps/units/stale threshold, dashboard HTTPS URL, viewer/SSO path and variable name. This packet can arrive after the Activity API but before claiming real charts.

**The first four items are blocking for live Flow 5.** The monitoring packet is blocking only for claiming verified live telemetry/Grafana in the capstone, not for an inspection-only Maintenance Activity.

## 7. December 5–10 schedule and gates

| Date | Deliverable | Pass gate |
| --- | --- | --- |
| **5 Dec** | Sign off decisions in §2; obtain Flow 4 contract/seed; draft Flow 5 OpenAPI and Activity domain; install toolchains. | Source Ticket, assignee, Asset IDs and outcome vocabulary are unambiguous. |
| **6 Dec** | Implement backend create/list/detail/start/complete for one inspection-only Asset; add web create/review shell and Unity Activity client against fixtures; smoke-test Quest rack QR and rays. | Contract and unit tests pass; physical Rack QR and controller UI work. |
| **7 Dec** | Deploy a real seeded one-Asset slice: web creates from Ticket, Quest opens/scans Node/records `UNRESOLVED`, Core persists, web rereads. | **Critical gate:** identical Activity, actor, Ticket, Asset, time and outcome across Quest/Core/web; Ticket and Incident unchanged. If this fails, stop optional UI/WebView work. |
| **8 Dec** | Add two-Asset findings, cancel/abort, authorization and retry tests, runbook review; connect live monitoring if crosswalk is ready. | Negative tests reject wrong QR/role/state/duplicate; two distinct nodes retain their own context. |
| **9 Dec** | Freeze features. Build APK and run final Quest regression, backend integration/e2e and frontend build. Record results for F5-AC-01…12. | No blocking identity, persistence, permission or ray/input defects. |
| **10 Dec** | Rebuild/install exact capstone APK and execute the documented demo twice. Deliver code/PRs, contracts, fixture pack, test ledger, video and limitations. | A reviewer can reproduce the core vertical slice without a developer changing mock values. |

## 8. Test matrix and evidence

- **Backend:** valid Ticket and inherited assignee; missing/closed/unauthorized Ticket; two Assets; target-specific records; valid and invalid state transitions; one accepted result after duplicate retry; stale version; audit actor/time/target; Ticket/Incident unchanged; Asset lifecycle coordination only under the agreed policy.
- **Frontend:** create/read/review with correct roles; Ticket link; two Asset records; errors from Core remain visible; no accidental Ticket closure; build/type check.
- **Unity fixture and Quest:** Rack QR/manual fallback, all eight node mappings, wrong Node QR, scan pose/hologram alignment, selection highlight, readable and draggable panels, checklist/notes/outcome, auth refresh, timeout/offline recovery, reopening Activity, stale metrics, and two node-filtered Grafana/browser links if live context is supplied.
- **Acceptance ledger:** for every F5-AC-01…12, save build hash, backend/frontend versions, test role, Ticket/Activity/Asset IDs, expected/actual result, UTC time and sanitized screenshot/API/audit evidence. Run the critical path on the final APK; Editor checks alone do not pass the device gate.

## 9. Capstone demonstration script

1. Show the operator web app creating a Ticket for Node A, assigning the technician, then creating a Maintenance Activity for Node A and Node B. Note that the Incident link is optional.
2. On Quest, scan the configured physical rack label and align the translucent rack over the fixed laptops. Select Node A to show its outline and local overview. Choose **Sign in** to verify the rack and unlock the node's authenticated details before opening assigned work.
3. Open assigned work, show Ticket/Asset context, scan Node A's QR, review the runbook, and record its inspection note and evidence reference. Then select Node B, scan its QR, and record a separate finding linked to Node B. If available, show that their read-only Grafana views have different node variables/data. Return to the Activity.
4. Record a truthful `UNRESOLVED` or partial outcome and complete the Activity. Reopen it on Quest; show the same records in the web Activity detail and Core audit. Point out that the Ticket remains open and Incident remains independently managed.
5. Demonstrate a wrong Node QR blocking work, a second Activity cancelled before start, and a third Activity aborted after start with a reason. State which values are live and which demo fixtures remain.

**Capstone delivery:** exact tested APK, source commit/PR links, OpenAPI version, sanitized fixture/mapping archive, deployment/configuration guide, acceptance ledger, 3–5 minute headset/web recording, and a one-page known-limitations list. If the Flow 5 backend is unavailable by 7 December, present the AR UI only as a clearly labeled prototype and report the failed live gate; do not claim an integrated Flow 5.
