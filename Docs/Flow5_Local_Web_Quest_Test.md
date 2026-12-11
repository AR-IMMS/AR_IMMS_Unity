# Flow 5 local web and Quest integration

## What the clients do

1. The operator opens a Ticket on the web, creates a Maintenance Activity for the linked Node Assets, and approves the thermal inspection runbook. The Activity is assigned to the Ticket's technician.
2. Quest starts at **Scan Rack QR**. The configured guest label opens the rack overview. Select a server, then choose **WORK / SIGN IN** for deeper work. Quest uses Core IAM and checks the scanned Rack ID and all eight Node Asset mappings before opening Maintenance.
3. The assigned technician opens the Activity from **MAINTENANCE** on the selected server. The panel filters Activities by that server's verified Asset ID. Start the Activity, scan the Node QR or enter its decoded value, review the checklist, and record findings, evidence references, and the result. Core checks the Node QR and saves each command against the current Activity version.
4. The operator refreshes the Ticket's **Maintenance activities** panel to see the same Activity's outcome and findings. For this first local integration, starting and ending an Activity leaves the Asset lifecycle unchanged.

## Run the web and Core locally

1. Use the local `core-backend` checkout on `feat/maintenance`. Follow its README for the local MongoDB replica set and IAM setup. Enable `TICKET_API_ENABLED=true` and `MAINTENANCE_API_ENABLED=true` in the local Core environment. Start Core and check `/health/ready`.
2. In the local `ar-imms-frontend` checkout, configure the Core API and frontend origin. For example, use `http://127.0.0.1:8080/api/v1` if Core listens on port `8080`. Set `IAM_BROWSER_ALLOWED_ORIGINS` on Core to the exact frontend origin and configure Core's `IAM_BROWSER_CSRF_SECRET` locally. For loopback browser sign-in, use `127.0.0.1` for both services. Use Core's documented same-site HTTPS configuration for non-loopback browsers.

   ```dotenv
   NEXT_PUBLIC_MAINTENANCE_API_URL=http://127.0.0.1:8080/api/v1
   NEXT_PUBLIC_MAINTENANCE_CORE_LOGIN=true
   ```

   The login flag selects Core IAM on the existing web sign-in page. Leave the flag unset if the existing web login already returns an access token accepted by Core. Restart the frontend after changing these values.

3. Prepare a test operator, a technician, and a Core Ticket assigned to that technician. Link at least one Node Asset in the demo rack. Open `/tickets/<Core Ticket ID>` in the local frontend. If the existing Ticket page uses a legacy ID, enter the numeric Core Ticket ID in **Maintenance activities**.
4. As operator, create the Activity and click **Approve thermal inspection runbook**. Note the returned ID for readback.

## Repeat on Quest

For the USB test with an isolated fixture and preconfigured labels, follow [Flow 5 Quest USB test](../Builds/Flow5-Quest-Local/README.md). The steps below apply when the headset is testing your own Core environment.

The startup square guides physical scanning. The QR panel appears on success, an unrecognized code, or a timeout. In the current Unity scene, drag the header to move the panel and use the diagonal-arrow icon at the lower right to resize it. After a rack loads, select the minus icon to dock the panel. The round scan icon stays by the rack's right edge and restores the panel at its previous position and size. The USB kit's versioned APK guide describes the controls in the packaged build.

1. Use a trusted HTTPS Core origin reachable from the headset. Check its `/health/ready` from Quest Browser. Use the same Core instance that the local web client uses so both clients see the same Activity.
2. In `MRLab > DatacenterRuntime > RackQRStartup`, configure **Asset Api Base Url** with the origin only, **Guest Rack Code** with the decoded Rack QR, and **Expected Rack Id** with the canonical Rack ID. Fill the eight **Node Assets** entries with the correct Asset IDs and U positions. If the label wraps the opaque Rack QR value, configure **Qr Value Pattern** for that wrapper.
3. Build and sideload locally. Open the app and confirm that **Scan Rack QR** appears before sign-in. Scan the rack, select the target server, check its highlight, and enter **WORK / SIGN IN**. Confirm the matching Activity appears only after verification. Check the controller ray on the panel, node scanner, and text fields.
4. Start the Activity. Try a wrong Node QR and confirm it is rejected, then scan the correct Node QR. Enter a finding, finish the checklist, and submit the outcome. Confirm the web Ticket shows the same ID, state, outcome, and finding. Sign out and confirm the native Maintenance panel closes.

## Mechanical details and node history in the current Unity source

Use **Mechanical** from the node dashboard or an open Maintenance Activity. The panel shows chassis dimensions from the Unity model and the scene's network and power mappings. After rack verification, it also shows the registered Asset name and ID, model ID, serial number, and U position. The selected chassis and face use a translucent gold shader with brighter edges and view-dependent highlights.

Use **History** to read Tickets, linked Incidents, and Maintenance Activity events for the verified Node Asset. Page through **More tickets** to find earlier records. **Archived** uses the account's archive permissions. The fixture provides Ticket `1041` and a completed inspection for `node-01`, plus a separate Ticket `1040` for `node-02`.

The Incident tab shows links recorded by Core. For the full incident evidence, set **Ticket Investigation Url Template** on `ServerDashboardWindowManager` to the trusted HTTPS web route that resolves `{TICKET_ID}` to its investigation. For a frontend that accepts Core Ticket IDs on its ticket page, use `https://<frontend-host>/tickets/{TICKET_ID}`. The browser or configured WebView uses the frontend's own sign-in. The native history panel uses Core `ticket:read` and `maintenance:read` after the rack session is verified.

The Inspection Activity groups identification under **Verify node**. Choose **Scan node QR**, **Enter QR code**, or **Manual ID check** there. Finding, evidence, checklist, and outcome actions stay on the Activity screen.

## Local test results

| Check | Result |
| --- | --- |
| Browser against the local Maintenance API | Created the Activity on its Ticket, approved the runbook, then read the completed result and finding back on the same Ticket. |
| Unity client code against the same Core and MongoDB fixture | Passed sign-in response parsing, Rack QR and eight-asset mapping verification, assignment filtering, start, Node QR verification, checklist, finding, `UNRESOLVED` completion, and audit readback. |
| API rejection cases | Passed anonymous access denial, unassigned access denial, wrong Node QR rejection, and stale Activity version rejection. |
| Core browser login UI | The normal web login form passed a contract test with stub IAM responses. Cookie rotation and live IAM still need a configured environment test. |
| Unity compilation | Editor and Android script compilation passed. The scene, headset input and QR camera, and a new APK still require verification. |

The cross-client test used a disposable local Core process and MongoDB replica set, with IAM, Ticket, and Asset fixtures. The successful browser readback used Activity `9adc1398-a449-4223-a88a-93c59464a8aa`. No connected Quest was available for the device test. Nothing was published.
