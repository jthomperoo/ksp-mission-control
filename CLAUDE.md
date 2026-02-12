# CLAUDE.md

## Project Overview

KSP Mission Control is a Kerbal Space Program mod that runs an embedded web server during flight scenes, providing a browser-based mission control dashboard over HTTP and WebSocket on port 8080.

## Build

```bash
cd KspMissionControl && xbuild /p:Configuration=Release
```

This runs `xbuild` (Mono) targeting .NET Framework 3.5. If `KspDir` is set in `Directory.Build.props`, it also deploys the DLL and web files to KSP's `GameData/KspMissionControl/` directory.

To deploy only the web files (no rebuild needed — just refresh the browser):

```bash
cd KspMissionControl && xbuild /t:DeployWeb
```

## Key Constraints

- **Must target .NET Framework 3.5** — KSP uses Unity's Mono runtime
- **No external dependencies** — WebSocket protocol (RFC 6455) is implemented from scratch on top of `TcpListener`
- **KSP API calls must happen on the Unity main thread** — vessel data is read in `Update()`, not on background threads
- **Networking runs on background threads** — never block KSP's game loop
- **UI is served from static files** — HTML/CSS/JS live in the `web/` directory and are served from disk by the WebServer

## File Structure

```
KspMissionControl/
├── KspMissionControl.cs      # Plugin entry point, Update() loop for vessel data + orbital data
├── WebServer.cs              # TcpListener server, static file serving, WebSocket handshake, connection handling, Broadcast()
├── WebSocketFrame.cs         # RFC 6455 frame encoder/decoder
├── KspMissionControl.csproj  # MSBuild project (references in KSP Managed folder)
├── build.sh                  # Build + deploy script
├── deploy-web.sh             # Deploy only web files (no rebuild)
└── web/                      # Static web files served over HTTP
    ├── index.html            # Dashboard home — links to console pages
    ├── mission.html          # Mission page — MET, crew, target selector, orbital map
    ├── fido.html             # FIDO console — orbital/navigation data
    ├── eecom.html            # EECOM console — resources and electrical
    ├── capcom.html           # CAPCOM console — communications and crew
    ├── style.css             # Shared green-on-black terminal theme
    └── clock.js              # Shared KSP universal time clock widget
```

## Architecture

- `KspMissionControlAddon` — MonoBehaviour with `[KSPAddon(KSPAddon.Startup.Flight, false)]`. Creates `WebServer` in `Start()`, reads vessel data and broadcasts JSON every 1s in `Update()`, stops server in `OnDestroy()`.
- `WebServer` — Accepts TCP connections on a background thread. Routes to HTTP (serves static files from the `web/` directory with MIME type detection and path traversal prevention) or WebSocket (RFC 6455 handshake + frame loop). Tracks connected WebSocket clients and exposes `Broadcast(string)` for sending data from the main thread.
- `WebSocketFrame` — Encodes/decodes RFC 6455 frames. Handles masking, variable-length payloads, text/close/ping/pong opcodes.

## JSON Broadcast Schema

The server broadcasts a JSON object every 1s containing:

| Field | Type | Description |
|-------|------|-------------|
| `vesselName` | string | Active vessel name |
| `bodyName` | string | Reference body name |
| `crewCount` / `crewCapacity` | number | Crew counts |
| `mass` / `dryMass` | number | Mass in tonnes |
| `ut` / `met` | number | Universal time / mission elapsed time in seconds |
| `crew` | array | `[{name, role, status}]` |
| `targetName` | string | Current target name or "None" |
| `bodies` | array | `[{name, type}]` — all celestial bodies |
| `vessels` | array | `[{name, type}]` — all vessels except active |
| `orbit` | object | Active vessel orbital params (see below) |
| `refBody` | object | Reference body info (see below) |
| `orbitingBodies` | array | Moons of the reference body with orbital elements |
| `nearbyVessels` | array | Other vessels orbiting the same body with orbital elements |
| `targetOrbit` | object/null | Target's orbit if it orbits the same body |

**`orbit` fields:** `sma`, `ecc`, `inc`, `lpe` (longitude of periapsis), `trueAnomaly`, `meanAnomaly`, `meanMotion`, `ap`, `pe`, `period`, `timeToAp`, `timeToPe`

**`refBody` fields:** `name`, `radius`, `hasAtmo`, `atmoHeight`

**`orbitingBodies` / `nearbyVessels` / `targetOrbit` fields:** `name`, `sma`, `ecc`, `inc`, `lpe`, `trueAnomaly` (+ `radius` for moons)

## Threading Model

```
KSP Main Thread
  └── KspMissionControlAddon.Update() → reads KSP API → server.Broadcast(json)

WebServer Accept Thread (background)
  └── TcpListener.AcceptTcpClient() loop

Per-Connection Threads (background)
  ├── HTTP: serve page, close
  └── WebSocket: handshake, register in connectedClients, frame read loop, unregister on close
```

`Broadcast()` writes to NetworkStreams from the main thread while connection threads read — concurrent read/write on NetworkStream is safe. The `connectedClients` list is protected by `lock`.

## Adding New Vessel Data

To expose additional KSP data to the browser:

1. Read it from the KSP API in `KspMissionControlAddon.Update()` (runs on main thread)
2. Add the field to the JSON string being built
3. Update the HTML/JS in the relevant `web/*.html` page to display it

## Assembly References

Defined in `.csproj` via `$(KspManaged)` HintPaths. The `KspManaged` property is set in `KspMissionControl/Directory.Build.props` (gitignored, copy from `Directory.Build.props.example`) and points to KSP's `KSP_Data/Managed/` directory.

Referenced assemblies:
- `UnityEngine.dll`, `UnityEngine.CoreModule.dll`, `UnityEngine.UI.dll`, `UnityEngine.ImageConversionModule.dll`
- `Assembly-CSharp.dll` (KSP game code)
- `System.dll` (from Mono 2.0 API)

If the compiler reports missing types from assemblies not yet referenced, find the DLL in KSP's Managed folder and add a `<Reference>` with `<HintPath>$(KspManaged)/TheDll.dll</HintPath>` to the `.csproj`.
