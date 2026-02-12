using System;
using System.Collections.Generic;
using System.IO;
using KspMissionControl;
using UnityEngine;

[KSPAddon(KSPAddon.Startup.Flight, false)]
public class KspMissionControlAddon : MonoBehaviour
{
    private WebServer server;
    private CameraCapture cameraCapture;
    private MissionLog missionLog;
    private float updateInterval = 1.0f;
    private float timeSinceLastUpdate = 0f;

    // Remote flight control state (applied via OnFlyByWire)
    private float remotePitch = 0f;
    private float remoteRoll = 0f;
    private float remoteYaw = 0f;
    private Vessel hookedVessel = null;

    public void Start()
    {
        Debug.Log("[KspMissionControl] Starting web server on port 8080...");
        string webRoot = Path.Combine(Path.Combine(Path.Combine(KSPUtil.ApplicationRootPath, "GameData"), "KspMissionControl"), "web");
        cameraCapture = new CameraCapture();
        cameraCapture.Init();
        missionLog = new MissionLog();
        missionLog.Start();
        server = new WebServer(webRoot);
        server.SetCameraCapture(cameraCapture);
        server.Start(8080);
        Debug.Log("[KspMissionControl] Web server started on port 8080.");
    }

    private void HookVessel(Vessel vessel)
    {
        if (hookedVessel == vessel)
            return;
        UnhookVessel();
        if (vessel != null)
        {
            vessel.OnFlyByWire += OnFlyByWire;
            hookedVessel = vessel;
        }
    }

    private void UnhookVessel()
    {
        if (hookedVessel != null)
        {
            hookedVessel.OnFlyByWire -= OnFlyByWire;
            hookedVessel = null;
        }
    }

    private void OnFlyByWire(FlightCtrlState st)
    {
        st.pitch = Clamp(st.pitch + remotePitch, -1f, 1f);
        st.roll = Clamp(st.roll + remoteRoll, -1f, 1f);
        st.yaw = Clamp(st.yaw + remoteYaw, -1f, 1f);
    }

    private static float Clamp(float val, float min, float max)
    {
        if (val < min) return min;
        if (val > max) return max;
        return val;
    }

    public void Update()
    {
        if (server == null)
            return;

        ProcessCommands();

        Vessel vessel = FlightGlobals.ActiveVessel;
        HookVessel(vessel);

        if (cameraCapture != null && vessel != null)
            cameraCapture.UpdateCapture(vessel);

        timeSinceLastUpdate += Time.deltaTime;
        if (timeSinceLastUpdate < updateInterval)
            return;
        timeSinceLastUpdate = 0f;

        if (vessel == null)
            return;

        var data = VesselData.BuildBroadcastData(vessel);
        if (cameraCapture != null && cameraCapture.HasCameras())
            data["cameras"] = cameraCapture.GetCameraList();
        if (missionLog != null)
            data["missionLog"] = missionLog.GetLogData();
        server.Broadcast(JsonSerializer.Serialize(data));
    }

    private void ProcessCommands()
    {
        string cmd;
        while ((cmd = server.DequeueCommand()) != null)
        {
            string command = ExtractJsonString(cmd, "command");
            if (command == "setTarget")
            {
                string name = ExtractJsonString(cmd, "name");
                if (name != null)
                {
                    // Search bodies
                    ITargetable target = null;
                    foreach (CelestialBody body in FlightGlobals.Bodies)
                    {
                        if (body.name == name)
                        {
                            target = body;
                            break;
                        }
                    }
                    // Search vessels if not found in bodies
                    if (target == null)
                    {
                        foreach (Vessel v in FlightGlobals.Vessels)
                        {
                            if (v.vesselName == name && v != FlightGlobals.ActiveVessel)
                            {
                                target = v;
                                break;
                            }
                        }
                    }
                    if (target != null)
                    {
                        FlightGlobals.fetch.SetVesselTarget(target);
                        Debug.Log("[KspMissionControl] Target set to: " + name);
                    }
                }
            }
            else if (command == "clearTarget")
            {
                FlightGlobals.fetch.SetVesselTarget(null);
                Debug.Log("[KspMissionControl] Target cleared.");
            }
            else if (command == "toggleGear")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    vessel.ActionGroups.ToggleGroup(KSPActionGroup.Gear);
            }
            else if (command == "toggleBrakes")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    vessel.ActionGroups.ToggleGroup(KSPActionGroup.Brakes);
            }
            else if (command == "toggleSAS")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    vessel.ActionGroups.ToggleGroup(KSPActionGroup.SAS);
            }
            else if (command == "setSASMode")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                string mode = ExtractJsonString(cmd, "mode");
                if (vessel != null && vessel.Autopilot != null && mode != null)
                {
                    try
                    {
                        var sasMode = (VesselAutopilot.AutopilotMode)Enum.Parse(
                            typeof(VesselAutopilot.AutopilotMode), mode);
                        vessel.Autopilot.SetMode(sasMode);
                        Debug.Log("[KspMissionControl] SAS mode set to: " + mode);
                    }
                    catch (ArgumentException)
                    {
                        Debug.LogWarning("[KspMissionControl] Unknown SAS mode: " + mode);
                    }
                }
            }
            else if (command == "toggleRCS")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    vessel.ActionGroups.ToggleGroup(KSPActionGroup.RCS);
            }
            else if (command == "toggleLights")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    vessel.ActionGroups.ToggleGroup(KSPActionGroup.Light);
            }
            else if (command == "triggerAG")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                string group = ExtractJsonString(cmd, "group");
                if (vessel != null && group != null)
                {
                    KSPActionGroup ag = KSPActionGroup.None;
                    switch (group)
                    {
                        case "1": ag = KSPActionGroup.Custom01; break;
                        case "2": ag = KSPActionGroup.Custom02; break;
                        case "3": ag = KSPActionGroup.Custom03; break;
                        case "4": ag = KSPActionGroup.Custom04; break;
                        case "5": ag = KSPActionGroup.Custom05; break;
                        case "6": ag = KSPActionGroup.Custom06; break;
                        case "7": ag = KSPActionGroup.Custom07; break;
                        case "8": ag = KSPActionGroup.Custom08; break;
                        case "9": ag = KSPActionGroup.Custom09; break;
                        case "0": ag = KSPActionGroup.Custom10; break;
                    }
                    if (ag != KSPActionGroup.None)
                        vessel.ActionGroups.ToggleGroup(ag);
                }
            }
            else if (command == "toggleSolarPanels")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    ToggleDeployables<ModuleDeployableSolarPanel>(vessel);
            }
            else if (command == "toggleAntennas")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    ToggleDeployables<ModuleDeployableAntenna>(vessel);
            }
            else if (command == "toggleRadiators")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    ToggleDeployables<ModuleDeployableRadiator>(vessel);
            }
            else if (command == "toggleCargoBays")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    ToggleCargoBays(vessel);
            }
            else if (command == "toggleIntakes")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    ToggleIntakes(vessel);
            }
            else if (command == "toggleHarvesters")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    ToggleHarvesters(vessel);
            }
            else if (command == "activateNextStage")
            {
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel != null)
                    KSP.UI.Screens.StageManager.ActivateNextStage();
            }
            else if (command == "setThrottle")
            {
                float val;
                if (ExtractJsonNumber(cmd, "value", out val))
                {
                    FlightInputHandler.state.mainThrottle = Clamp(val, 0f, 1f);
                }
            }
            else if (command == "setFlightCtrl")
            {
                float p, r, y;
                if (ExtractJsonNumber(cmd, "pitch", out p))
                    remotePitch = Clamp(p, -1f, 1f);
                if (ExtractJsonNumber(cmd, "roll", out r))
                    remoteRoll = Clamp(r, -1f, 1f);
                if (ExtractJsonNumber(cmd, "yaw", out y))
                    remoteYaw = Clamp(y, -1f, 1f);
            }
        }
    }

    private static string ExtractJsonString(string json, string key)
    {
        string search = "\"" + key + "\":\"";
        int start = json.IndexOf(search);
        if (start < 0)
            return null;
        start += search.Length;
        int end = json.IndexOf("\"", start);
        if (end < 0)
            return null;
        return json.Substring(start, end - start);
    }

    private static bool ExtractJsonNumber(string json, string key, out float result)
    {
        result = 0f;
        // Match "key": or "key" : with optional space
        string search = "\"" + key + "\":";
        int start = json.IndexOf(search);
        if (start < 0)
        {
            search = "\"" + key + "\" :";
            start = json.IndexOf(search);
            if (start < 0)
                return false;
        }
        start += search.Length;
        // Skip whitespace
        while (start < json.Length && json[start] == ' ')
            start++;
        // Find end of number (ends at , or } or ])
        int end = start;
        while (end < json.Length && json[end] != ',' && json[end] != '}' && json[end] != ']')
            end++;
        string numStr = json.Substring(start, end - start).Trim();
        try
        {
            result = float.Parse(numStr, System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void ToggleDeployables<T>(Vessel vessel) where T : ModuleDeployablePart
    {
        bool anyExtended = false;
        var modules = new List<ModuleDeployablePart>();
        foreach (Part p in vessel.Parts)
        {
            foreach (PartModule m in p.Modules)
            {
                if (m is T)
                {
                    var mod = (ModuleDeployablePart)m;
                    modules.Add(mod);
                    if (mod.deployState == ModuleDeployablePart.DeployState.EXTENDED ||
                        mod.deployState == ModuleDeployablePart.DeployState.EXTENDING)
                        anyExtended = true;
                }
            }
        }
        foreach (var mod in modules)
        {
            if (anyExtended)
                mod.Retract();
            else
                mod.Extend();
        }
    }

    private static void ToggleCargoBays(Vessel vessel)
    {
        bool anyOpen = false;
        var anims = new List<ModuleAnimateGeneric>();
        var states = new List<bool>();
        foreach (Part p in vessel.Parts)
        {
            foreach (PartModule m in p.Modules)
            {
                if (m is ModuleCargoBay)
                {
                    var bay = (ModuleCargoBay)m;
                    int idx = bay.DeployModuleIndex;
                    if (idx >= 0 && idx < p.Modules.Count)
                    {
                        var anim = p.Modules[idx] as ModuleAnimateGeneric;
                        if (anim != null)
                        {
                            bool isOpen = anim.animTime > 0.5f;
                            anims.Add(anim);
                            states.Add(isOpen);
                            if (isOpen) anyOpen = true;
                        }
                    }
                }
            }
        }
        for (int i = 0; i < anims.Count; i++)
        {
            if ((anyOpen && states[i]) || (!anyOpen && !states[i]))
                anims[i].Toggle();
        }
    }

    private static void ToggleIntakes(Vessel vessel)
    {
        bool anyOpen = false;
        foreach (Part p in vessel.Parts)
            foreach (PartModule m in p.Modules)
                if (m is ModuleResourceIntake && ((ModuleResourceIntake)m).intakeEnabled)
                    anyOpen = true;
        bool targetState = !anyOpen;
        foreach (Part p in vessel.Parts)
            foreach (PartModule m in p.Modules)
                if (m is ModuleResourceIntake)
                    ((ModuleResourceIntake)m).intakeEnabled = targetState;
    }

    private static void ToggleHarvesters(Vessel vessel)
    {
        bool anyActive = false;
        foreach (Part p in vessel.Parts)
            foreach (PartModule m in p.Modules)
                if (m is ModuleResourceHarvester && ((ModuleResourceHarvester)m).IsActivated)
                    anyActive = true;
        foreach (Part p in vessel.Parts)
        {
            foreach (PartModule m in p.Modules)
            {
                if (m is ModuleResourceHarvester)
                {
                    var h = (ModuleResourceHarvester)m;
                    if (anyActive)
                        h.StopResourceConverter();
                    else
                        h.StartResourceConverter();
                }
            }
        }
    }

    public void OnDestroy()
    {
        Debug.Log("[KspMissionControl] Stopping web server...");
        UnhookVessel();
        if (server != null)
            server.Stop();
        if (missionLog != null)
            missionLog.Stop();
        if (cameraCapture != null)
            cameraCapture.Cleanup();
        Debug.Log("[KspMissionControl] Web server stopped.");
    }

}
