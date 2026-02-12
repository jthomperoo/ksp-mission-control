# Architecture

KSP Mission Control is a Kerbal Space Program mod that runs an embedded web server during flight scenes, serving a browser-based mission control interface over HTTP and WebSocket on port 8080.

## Constraints

- KSP uses Unity's Mono runtime targeting .NET Framework 3.5
- No native WebSocket support in .NET 3.5 — WebSocket protocol (RFC 6455) is implemented from scratch on top of `TcpListener`
- All networking runs on background threads to avoid blocking KSP's game loop
- KSP API calls (vessel data, orbital parameters) must happen on the Unity main thread

## Components

### KspMissionControlAddon (`KspMissionControl.cs`)

The KSP plugin entry point. Annotated with `[KSPAddon(KSPAddon.Startup.Flight, false)]` so it loads when entering a flight scene and is recreated each time.

- `Start()` — creates and starts the `WebServer` on port 8080
- `Update()` — runs every frame on the main thread; throttled to 1s intervals, reads vessel data from the KSP API and broadcasts JSON to all connected WebSocket clients
- `ProcessCommands()` — dequeues and executes commands received from the browser: target selection (`setTarget`, `clearTarget`), flight controls (`toggleGear`, `toggleBrakes`, `toggleSAS`, `setSASMode`, `setThrottle`, `setFlightCtrl`), systems (`toggleRCS`, `toggleLights`), deployables (`toggleSolarPanels`, `toggleAntennas`, `toggleRadiators`, `toggleCargoBays`, `toggleIntakes`, `toggleHarvesters`), and action groups (`triggerAG` with group "1"–"9"/"0")
- `OnDestroy()` — unhooks `OnFlyByWire`, stops the server when leaving the flight scene

**Data collected in Update():**
- Vessel info: name, body, mass, crew
- Orbital parameters: sma, ecc, inc, lpe, true/mean anomaly, mean motion, ap, pe, period, time to ap/pe
- Reference body: name, radius, atmosphere info, sphere of influence (SOI) radius
- Orbiting bodies (moons): orbital elements + radius
- Nearby vessels: other vessels orbiting the same body with orbital elements
- Target orbit: current target's orbital elements (if orbiting the same body)
- Resources: all vessel resources aggregated across parts (name, amount, maxAmount)
- Deployable states: count and active count for solar panels, antennas, radiators, cargo bays, intakes, resource harvesters
- System states: RCS enabled, lights enabled
- Action group states: Custom01–Custom10 (keyed "1"–"9" and "0")
- Flight controls: `throttle` (current `FlightInputHandler.state.mainThrottle`, 0–1), `ctrlPitch`/`ctrlRoll`/`ctrlYaw` (current `vessel.ctrlState` values, -1 to 1)
- Cameras: list of external cameras discovered via RasterPropMonitor (RPM)

**Flight Control System:**

Throttle and attitude control from the browser use two different mechanisms because of how KSP processes inputs:

- **Throttle** — Set directly via `FlightInputHandler.state.mainThrottle` in `ProcessCommands()`. KSP reads this value once per frame and doesn't overwrite it through the flight control callback chain.
- **Pitch/Roll/Yaw** — Cannot be set directly in `Update()` because the SAS system and other `OnFlyByWire` handlers overwrite the values. Instead, remote values are stored in fields (`remotePitch`, `remoteRoll`, `remoteYaw`) and applied in the `OnFlyByWire` callback, which runs every physics frame as part of the flight control chain. The callback adds the remote inputs to the existing control state (so SAS still works) and clamps to [-1, 1].

The `OnFlyByWire` delegate is hooked/unhooked to track the active vessel. `HookVessel()` is called every `Update()` to handle vessel switches (docking, switching focus). `UnhookVessel()` removes the delegate on scene exit.

**JSON helpers:**

- `ExtractJsonString(json, key)` — Finds `"key":"value"` and returns the string value.
- `ExtractJsonNumber(json, key, out float)` — Finds `"key":number` and parses the float. Handles optional whitespace around the colon.

### WebServer (`WebServer.cs`)

A `TcpListener`-based server that handles both HTTP and WebSocket connections on the same port. One background thread accepts connections; each connection is handled on its own thread.

**Connection flow:**

1. Accept TCP connection
2. Read the initial HTTP request
3. Check for `Upgrade: websocket` header
   - **Regular HTTP** → serve static files from the `web/` directory (with MIME type detection and path traversal prevention), or camera images at `/camera/{index}.jpg`, then close the connection
   - **WebSocket upgrade** → perform the RFC 6455 handshake, then enter a frame read loop

**WebSocket handshake:**

1. Extract the `Sec-WebSocket-Key` header from the client request
2. Concatenate with the RFC 6455 magic GUID (`258EAFA5-E914-47DA-95CA-C5AB0DC85B11`)
3. SHA1 hash and base64 encode to produce `Sec-WebSocket-Accept`
4. Respond with `101 Switching Protocols`

**WebSocket frame loop:**

- Reads frames from the client and handles them by opcode:
  - `Text` — parses as a command JSON and enqueues for `ProcessCommands()`
  - `Ping` — responds with `Pong`
  - `Close` — sends a close frame back and terminates

### CameraCapture (`CameraCapture.cs`)

Discovers and renders external cameras from RasterPropMonitor (RPM) parts via reflection. RPM is an optional dependency — if the assembly is not present, camera capture is silently disabled.

**Camera discovery:**

- Uses reflection to find `JSI.JSIExternalCameraSelector` modules on vessel parts
- Reads `cameraContainer` (transform name), `visibleCameraName`, and `cameraFoVMax` fields
- Re-discovers cameras on vessel change or part count change (docking/staging)

**Multi-pass rendering:**

Renders to a 256x256 `RenderTexture` using KSP's multi-camera pipeline to produce correct backgrounds:

1. **Galaxy pass** — renders the starfield/milky way using the `GalaxyCamera`'s culling mask, clearing to black
2. **Scaled space pass** — renders distant celestial bodies using the `Camera ScaledSpace`'s culling mask, clearing only depth
3. **Scene pass** — renders the vessel and nearby objects using `Camera 00`'s culling mask, clearing only depth

Each pass preserves the color from previous passes via `CameraClearFlags.Depth`, producing a composite image with the correct space background. The rendered image is encoded to JPEG and served at `/camera/{index}.jpg`.

**Capture interval:** every 1.5 seconds, all discovered cameras are rendered.

### WebSocketFrame (`WebSocketFrame.cs`)

Minimal RFC 6455 frame encoder/decoder.

- **`ToBytes()`** — encodes a server-to-client frame (unmasked, per spec)
- **`FromBytes()`** — decodes a client-to-server frame (masked, per spec), unmasking the payload
- Supports payload lengths up to 2^63 (7-bit, 16-bit extended, and 64-bit extended length formats)
- Opcodes: `Text` (0x1), `Close` (0x8), `Ping` (0x9), `Pong` (0xA)

### Web UI (`web/`)

Static HTML/CSS/JS files served by the WebServer. All pages share a green-on-black terminal aesthetic via `style.css` and a universal time clock via `clock.js`.

| Page | Description |
|------|-------------|
| `index.html` | Dashboard home — links to console pages |
| `mission.html` | Mission page — MET, crew, target selector, orbital map |
| `fido.html` | FIDO console — orbital/navigation data, flight controls |
| `eecom.html` | EECOM console — resources and electrical systems |
| `capcom.html` | CAPCOM console — communications and crew |
| `camera-panel.js` | Shared camera viewer widget (like `clock.js`) |

#### Camera Panel (`camera-panel.js`)

A shared script included on all four console pages. Each page provides a `<div id="cameraPanel">` placeholder inside a `.grid` container, positioned alongside an existing panel (Target on Mission, SAS on FIDO, Action Groups on EECOM, Mission Log on CAPCOM).

- On load, populates the placeholder with a panel containing prev/next buttons, a camera name label, and an `<img>` tag
- `window.updateCameraPanel(data)` is called from each page's `ws.onmessage` handler
- When `data.cameras` is empty or absent, the panel is hidden and the parent grid collapses to single-column so the sibling panel takes full width
- When cameras are present, the panel is shown and the parent grid switches to two columns
- Prev/next buttons cycle through cameras with wrapping; image auto-refreshes every ~5.5 seconds via cache-busted `?t=` query parameter

#### FIDO Flight Controls (`fido.html`)

The FIDO console includes a throttle slider and attitude joystick positioned beside the navball in a 3-column layout (`navball-row` CSS grid: `auto 1fr auto`), keeping all flight instruments visible together.

**Throttle Slider (left of navball):**
- Vertical `<input type="range">` (0–100%) inside a `.throttle-track` container.
- CSS-rotated with `transform: translate(-50%, -50%) rotate(-90deg)` for vertical orientation without overflowing the narrow container.
- Shows percentage readout above the slider.
- Sends `setThrottle` command on input change, throttled to ~50ms intervals to avoid flooding.
- Syncs from telemetry (1 Hz) when the user isn't actively dragging — a `userDragging` flag prevents feedback fighting where the telemetry would snap the slider back while the user is moving it.

**Attitude Joystick (right of navball):**
- Canvas-based circular area (200x200px). Renders a dark circle with crosshair guides and a draggable stick indicator.
- **X axis = yaw** (drag right = yaw right), **Y axis = pitch** (drag up = pitch up).
- Mouse/touch drag positions the stick within a unit circle (clamped by distance). A line from center to stick shows deflection.
- Springs back to (0, 0) on mouse/touch release, sending an explicit `setFlightCtrl` with zeros to stop rotation.
- Sends `setFlightCtrl` commands at ~50ms intervals while dragging.
- Readout below shows current pitch/yaw values.

**Roll Slider (below joystick):**
- Horizontal `<input type="range">` (-100 to 100) in a `.roll-container`.
- Springs back to center (0) on mouse/touch release, zeroing the roll input.
- Included in the same `setFlightCtrl` command alongside joystick pitch/yaw.

**Axis mapping summary:**

| UI Element | Axis | Range | KSP Control |
|-----------|------|-------|-------------|
| Joystick Y | Pitch | -1 to 1 | `FlightCtrlState.pitch` |
| Joystick X | Yaw | -1 to 1 | `FlightCtrlState.yaw` |
| Roll slider | Roll | -1 to 1 | `FlightCtrlState.roll` |
| Throttle slider | Throttle | 0 to 1 | `FlightInputHandler.state.mainThrottle` |

#### EECOM Console (`eecom.html`)

The EECOM (Electrical, Environmental & Consumables) page provides real-time resource monitoring and vessel system controls.

- **Resource gauges** — four dedicated gauges for Electric Charge, Monopropellant, Liquid Fuel, and Oxidizer, each showing current/max amounts, percentage, and a fill bar. Resources are matched by name from the `resources` array (`ElectricCharge`, `MonoPropellant`, `LiquidFuel`, `Oxidizer`)
- **All Resources table** — renders every resource on the vessel with current amount, max amount, and percentage
- **Deployable toggles** — on/off switches for Solar Panels, Antennas, Radiators, Cargo Bays, Intakes, and Resource Harvesters. Toggle state reflects whether `active > 0` from the `deployables` broadcast data. Clicking sends the corresponding toggle command (e.g. `toggleSolarPanels`)
- **System toggles** — RCS and Lights, reflecting `rcsEnabled`/`lightsEnabled` from the broadcast. Clicking sends `toggleRCS`/`toggleLights`
- **Action groups** — buttons for AG 1–9 and AG 0 (Custom01–Custom10). State is synced from `actionGroups` in the broadcast (keyed by `data-ag` attribute: "1"–"9" and "0"). Clicking sends `triggerAG` with the group value

**Deployable toggle behavior (backend):** all deployable toggles use a two-pass approach — if any module of that type is active/deployed, all are retracted/stopped; if none are active, all are extended/started. This ensures uniform state. The modules targeted per command:

| Command | KSP Module | State check |
|---------|-----------|-------------|
| `toggleSolarPanels` | `ModuleDeployableSolarPanel` | `deployState` (EXTENDED/EXTENDING) |
| `toggleAntennas` | `ModuleDeployableAntenna` | `deployState` |
| `toggleRadiators` | `ModuleDeployableRadiator` | `deployState` |
| `toggleCargoBays` | `ModuleCargoBay` → `ModuleAnimateGeneric` (via `DeployModuleIndex`) | `animTime > 0.5` |
| `toggleIntakes` | `ModuleResourceIntake` | `intakeEnabled` |
| `toggleHarvesters` | `ModuleResourceHarvester` | `IsActivated` |

#### Orbital Map (`mission.html`)

The mission page includes a real-time orbital map rendered on an HTML5 canvas. Key features:

- **Data-driven rendering** — all orbits, positions, and body sizes come from live telemetry via WebSocket
- **Auto-scaling** — view automatically fits the vessel's orbit, target orbit, and visible moons
- **Vessel-centered** — the view is centered on the active vessel, with all orbital elements shifting together
- **Smooth interpolation** — vessel position is interpolated between 1s server updates using Kepler's equation (Newton's method solver for both elliptical and hyperbolic orbits)
- **Zoom** — mouse wheel to zoom in/out (0.1x–50x), double-click to reset
- **Hover tooltips** — hovering over moons, nearby vessels, or the target shows orbital info (Ap, Pe, Inc, Ecc)
- **Rendering layers** (back to front): background grid/stars, moon orbits (dashed green), nearby vessel orbits (faint dashed), target orbit (amber), vessel orbit (green), SOI boundary (dashed, shown on escape trajectories), central body with atmosphere ring, moon dots, nearby vessel markers, target diamond marker, Ap/Pe markers, vessel trail, active vessel with prograde vector
- **Escape trajectory support** — eccentricity >= 1.0 draws a hyperbolic arc clipped to the SOI boundary (computed from the conic equation `r = p/(1+e·cos(ν))` solved for ν at the SOI radius). The SOI boundary is shown as a dashed circle. The stats panel shows "ESCAPE" for Ap and "N/A" for Period. Pe markers are drawn for both elliptical and hyperbolic orbits.

## Threading Model

```
KSP Main Thread (Unity)
  ├── KspMissionControlAddon.Update()
  │     ├── ProcessCommands()         dequeues from commandQueue (every frame)
  │     ├── HookVessel()              subscribes OnFlyByWire if vessel changed
  │     ├── CameraCapture.Update()    renders cameras (every 1.5s)
  │     ├── VesselData.Build...()     reads KSP API (every 1s)
  │     └── server.Broadcast(json)    writes to all WebSocket NetworkStreams
  │
  └── OnFlyByWire(FlightCtrlState)    called each physics frame (~50Hz),
                                      applies remotePitch/remoteRoll/remoteYaw

WebServer Accept Thread (background)
  └── TcpListener.AcceptTcpClient() loop

Per-Connection Threads (background)
  ├── HTTP: serve static files, close
  └── WebSocket: handshake, register in connectedClients, frame read loop
        ├── Text frame → commandQueue.Enqueue()
        ├── Ping → Pong response
        └── Close → clean disconnect

Browser
  ├── WebSocket.onmessage → JSON.parse() → onTelemetry()  (1 Hz telemetry)
  └── User interaction → ws.send(JSON) → commandQueue      (~50ms for flight controls)
```

`Broadcast()` writes to NetworkStreams from the main thread while connection threads read — concurrent read/write on NetworkStream is safe. The `connectedClients` list is protected by `lock`. The `commandQueue` is protected by `commandLock`.

**Flight controls timing:** The browser sends `setThrottle`/`setFlightCtrl` at ~50ms intervals while the user is dragging. Commands are dequeued every `Update()` frame (~60Hz). Pitch/roll/yaw are applied via `OnFlyByWire` each physics frame (~50Hz). Telemetry flows back at 1 Hz to sync the throttle slider display.

## Building

The project uses `xbuild` (Mono) with `KspMissionControl.csproj` targeting .NET 3.5. The `build.sh` script compiles and copies the DLL and web files to the KSP `GameData` directory. The `deploy-web.sh` script copies only web files (no rebuild needed).

```
KspMissionControl/
├── KspMissionControl.cs      # Plugin entry point, command processing, OnFlyByWire hook
├── VesselData.cs             # Telemetry data extraction from KSP API
├── WebServer.cs              # TCP server, HTTP static file serving, WebSocket handling
├── WebSocketFrame.cs         # RFC 6455 frame encode/decode
├── JsonSerializer.cs         # Dictionary-to-JSON serializer
├── CameraCapture.cs          # RPM camera discovery and multi-pass rendering
├── MissionLog.cs             # Mission event recording via GameEvents
├── KspMissionControl.csproj  # Build configuration
├── build.sh                  # Build + deploy script
├── deploy-web.sh             # Deploy only web files (no rebuild)
└── web/                      # Static web files served over HTTP
    ├── index.html            # Dashboard home
    ├── mission.html          # Mission page with orbital map
    ├── fido.html             # FIDO console — navball, throttle, joystick, orbital params
    ├── eecom.html            # EECOM console — resources, deployables, action groups
    ├── capcom.html           # CAPCOM console — comms, crew, situation
    ├── style.css             # Shared CRT terminal theme
    ├── common.js             # Shared WebSocket connection and utilities
    ├── clock.js              # Shared KSP universal time clock widget
    └── camera-panel.js       # Shared camera viewer widget
```
