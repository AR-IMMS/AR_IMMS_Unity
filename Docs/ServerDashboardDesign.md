# Server dashboard visual contract

The reusable Unity dashboard window uses the AR-IMMS frontend's dark theme. The scanner, sign-in, Maintenance, and embedded Grafana frame share the same styles.

## Visual direction

- Navy cards `#141B2D`, inset fields `#0B1020`, and slate borders `#25304A` come from the frontend's dark theme. Secondary text is brighter in Quest so it remains legible over passthrough.
- Rounded controls, thin dividers, and cool white type follow the frontend style. Cyan `#00D1FF` marks primary actions and the focused window.
- Three equal metric cards for CPU, memory, and temperature.
- Current values use proportional bars and the same warning/critical thresholds as the Grafana panel JSON.
- Status chips and metric indicators use the frontend's green, amber, rose, and offline colors.
- The lower strip plots real CPU, memory, and temperature samples on separate time axes. It also shows the UTC update time and sample count.
- Network and Power are compact secondary actions. A resize affordance is visible at the bottom-right.

The generated world-space window is 920 × 620 canvas units. At the intended `0.001` transform scale it occupies roughly 0.92 × 0.62 metres before user resizing.

## Prefab generation

Run **Tools → DatacenterXR → Rebuild Server Dashboard Prefab**. This creates:

`Assets/Prefabs/UI/ServerDashboardWindow.prefab`

The generator reads the shared [AR panel theme](../Assets/Scripts/UI/ArPanelTheme.cs). Update the palette there when the frontend's dark tokens change. Unity applies the shared rounded surfaces when the panels open. Grafana renders its own dashboard inside the themed Unity frame.

## Public binding API

The scene/window manager should instantiate the prefab and call:

```csharp
view.Bind(serverNode, grafanaSampleAdapter);
view.SetFocused(true);
```

Subscribe to:

- `CloseRequested(ServerDashboardView view)`
- `FocusRequested(ServerDashboardView view)`
- `ConnectionRequested(ServerDashboardView view, DashboardConnectionKind kind)`

Use these properties to attach interaction components without searching the hierarchy:

- `WindowRect`
- `HeaderDragSurface`
- `ResizeHandle`
- `Node`

`RefreshFromAdapter(true)` reloads the saved Grafana frame. The view never decides rack highlight ownership, z-order, maximum window count, or connection-route arbitration; those belong to the scene/window manager.

## History and live updates

The saved Grafana fixture now has 12 synthetic observations per server, so each chart draws a short offline trend. The live `/metrics` response supplies timestamped `seedWindow` arrays; the window plots up to 120 real samples and refreshes when its 30-second poll completes. If the server returns only one sample per poll, the node retains successive samples to build a trend. Missing values break the line, and stale/unavailable history is muted.

This is a Unity chart for the three metrics available in the current integration contract. Matching further Grafana website panels requires their field names, units, timestamps, and backend response mapping. The current client does not subscribe to Socket.IO, so its update interval is 30 seconds rather than instant streaming.
