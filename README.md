# KspMissionControl

A Kerbal Space Program mod that exposes a web-based mission control dashboard for monitoring telemetry, viewing orbital data, and sending commands to your craft from a browser.

## Features

- **Real-time telemetry** — vessel name, mass, crew, mission elapsed time, universal time, resources, deployable states, and more
- **Orbital map** — live 2D orbital map with auto-scaling, smooth vessel interpolation, zoom, hover tooltips, and escape trajectory support
- **Flight controls** — throttle slider, pitch/yaw joystick, and roll slider for remote vessel control
- **Target selector** — set or clear targets (celestial bodies and vessels) from the browser
- **Resource monitoring** — dedicated gauges for key resources plus a full resource table
- **Deployable & system toggles** — control solar panels, antennas, radiators, cargo bays, intakes, harvesters, RCS, and lights
- **Action groups** — trigger custom action groups 1–10 from the browser
- **Camera viewer** — live external camera feeds via RasterPropMonitor (RPM) integration (optional dependency)
- **Mission log** — automatic recording of mission events (via KSP GameEvents)
- **Multiple console pages** — Mission overview, FIDO (orbital/navigation/flight controls), EECOM (resources/deployables/action groups), CAPCOM (comms/crew)
- **Green-on-black CRT terminal aesthetic** — retro mission control look

### Orbital Map

The mission page (`mission.html`) features an interactive orbital map rendered on an HTML5 canvas:

- Displays the vessel's orbit, central body, moons, nearby vessels, and target orbit
- Auto-scales to fit all visible objects; vessel-centered view
- Smooth vessel position interpolation using Kepler's equation between server updates
- Mouse wheel zoom (0.1x–50x), double-click to reset
- Hover tooltips showing Ap, Pe, Inc, and Ecc for moons, vessels, and targets
- Supports both elliptical and hyperbolic orbits
- Target orbit highlighted in amber; vessel orbit in green

## Requirements

- [Kerbal Space Program](https://www.kerbalspaceprogram.com/)
- [Mono](https://www.mono-project.com/) (for building on Linux)

## Building

The project targets .NET Framework 3.5 and references KSP/Unity assemblies from your KSP installation.

Before building, copy `KspMissionControl/Directory.Build.props.example` to `KspMissionControl/Directory.Build.props` and set `KspDir` to your KSP installation root:

```sh
cp KspMissionControl/Directory.Build.props.example KspMissionControl/Directory.Build.props
# Edit Directory.Build.props and set <KspDir> to your KSP installation path
```

Then build with:

```sh
cd KspMissionControl && xbuild /p:Configuration=Release
```

If `KspDir` is set, the build automatically deploys the DLL and web files to `GameData/KspMissionControl/`. If not set, it compiles only.

### Web-only deploy

To deploy only HTML/CSS/JS changes without recompiling:

```sh
cd KspMissionControl && xbuild /t:DeployWeb
```

Then just refresh the browser — no KSP restart needed.

## Installation

After building, the files are automatically copied to `GameData/`. For manual installation, copy the output to:

```
GameData/
  KspMissionControl/
    Plugins/
      KspMissionControl.dll
    web/
      index.html
      mission.html
      fido.html
      eecom.html
      capcom.html
      style.css
      common.js
      clock.js
      camera-panel.js
```

## Usage

1. Launch KSP and enter a flight scene
2. Open a browser and navigate to `http://localhost:8080`
3. Click through to the console pages:
   - **Mission** — MET, crew, target selector, orbital map
   - **FIDO** — orbital/navigation data, navball, throttle slider, attitude joystick
   - **EECOM** — resource gauges and table, deployable/system toggles, action groups
   - **CAPCOM** — communications, crew, vessel situation

### Orbital Map Controls

| Action | Effect |
|--------|--------|
| Mouse wheel up | Zoom in |
| Mouse wheel down | Zoom out |
| Double-click | Reset zoom to auto-fit |
| Hover over object | Show orbital info tooltip (Ap, Pe, Inc, Ecc) |

### Flight Controls (FIDO)

| Control | Description |
|---------|-------------|
| Throttle slider | Vertical slider (0–100%) to the left of the navball |
| Attitude joystick | Drag to control pitch (Y) and yaw (X); springs back to center on release |
| Roll slider | Horizontal slider below the joystick; springs back to center on release |

## Architecture

See [ARCHITECTURE.md](ARCHITECTURE.md) for detailed technical documentation.

## License

MIT
