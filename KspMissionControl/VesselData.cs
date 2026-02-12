using System;
using System.Collections.Generic;
using UnityEngine;

namespace KspMissionControl
{
    public static class VesselData
    {
        public static Dictionary<string, object> BuildBroadcastData(Vessel vessel)
        {
            Orbit orbit = vessel.orbit;
            CelestialBody refBody = orbit.referenceBody;

            double dryMass = vessel.totalMass;
            foreach (Part p in vessel.Parts)
                dryMass -= p.GetResourceMass();

            string targetName = "None";
            if (vessel.targetObject != null)
                targetName = vessel.targetObject.GetName();

            var data = new Dictionary<string, object>();
            data["vesselName"] = vessel.vesselName;
            data["bodyName"] = refBody.name;
            data["crewCount"] = vessel.GetCrewCount();
            data["crewCapacity"] = vessel.GetCrewCapacity();
            data["mass"] = Math.Round(vessel.totalMass, 2);
            data["dryMass"] = Math.Round(dryMass, 2);
            data["ut"] = Math.Round(Planetarium.GetUniversalTime(), 2);
            data["met"] = Math.Round(vessel.missionTime, 2);
            data["crew"] = GetCrewData(vessel);
            data["targetName"] = targetName;
            data["bodies"] = GetBodiesData();
            data["vessels"] = GetVesselsData(vessel);
            data["orbit"] = GetOrbitData(orbit);
            data["refBody"] = GetRefBodyData(refBody);
            data["orbitingBodies"] = GetOrbitingBodiesData(refBody);
            data["nearbyVessels"] = GetNearbyVesselsData(refBody, vessel);
            data["targetOrbit"] = GetTargetOrbitData(vessel, refBody);

            // Staging
            data["currentStage"] = vessel.currentStage;

            // Flight dynamics
            data["altitude"] = Math.Round(vessel.altitude, 1);
            data["orbitalVelocity"] = Math.Round(vessel.obt_speed, 1);
            data["surfaceVelocity"] = Math.Round(vessel.srfSpeed, 1);
            data["gForce"] = Math.Round(vessel.geeForce, 2);

            // Attitude
            double heading, pitch, roll;
            GetHeadingPitchRoll(vessel, out heading, out pitch, out roll);
            data["heading"] = Math.Round(heading, 1);
            data["pitch"] = Math.Round(pitch, 1);
            data["roll"] = Math.Round(roll, 1);

            // Action groups
            data["gearDeployed"] = vessel.ActionGroups[KSPActionGroup.Gear];
            data["brakesApplied"] = vessel.ActionGroups[KSPActionGroup.Brakes];
            data["sasEnabled"] = vessel.ActionGroups[KSPActionGroup.SAS];
            data["sasMode"] = vessel.Autopilot != null
                ? vessel.Autopilot.Mode.ToString()
                : "StabilityAssist";

            // Resources (EECOM)
            data["resources"] = GetResourcesData(vessel);

            // Deployable states (EECOM)
            data["deployables"] = GetDeployablesData(vessel);

            // Systems (EECOM)
            data["rcsEnabled"] = vessel.ActionGroups[KSPActionGroup.RCS];
            data["lightsEnabled"] = vessel.ActionGroups[KSPActionGroup.Light];

            // Action groups (EECOM)
            var agStates = new Dictionary<string, object>();
            agStates["1"] = vessel.ActionGroups[KSPActionGroup.Custom01];
            agStates["2"] = vessel.ActionGroups[KSPActionGroup.Custom02];
            agStates["3"] = vessel.ActionGroups[KSPActionGroup.Custom03];
            agStates["4"] = vessel.ActionGroups[KSPActionGroup.Custom04];
            agStates["5"] = vessel.ActionGroups[KSPActionGroup.Custom05];
            agStates["6"] = vessel.ActionGroups[KSPActionGroup.Custom06];
            agStates["7"] = vessel.ActionGroups[KSPActionGroup.Custom07];
            agStates["8"] = vessel.ActionGroups[KSPActionGroup.Custom08];
            agStates["9"] = vessel.ActionGroups[KSPActionGroup.Custom09];
            agStates["0"] = vessel.ActionGroups[KSPActionGroup.Custom10];
            data["actionGroups"] = agStates;

            // Flight controls
            data["throttle"] = Math.Round(FlightInputHandler.state.mainThrottle, 3);
            data["ctrlPitch"] = Math.Round(vessel.ctrlState.pitch, 3);
            data["ctrlRoll"] = Math.Round(vessel.ctrlState.roll, 3);
            data["ctrlYaw"] = Math.Round(vessel.ctrlState.yaw, 3);

            // Situation (CAPCOM)
            data["situation"] = FormatSituation(vessel.situation);
            data["latitude"] = Math.Round(vessel.latitude, 4);
            data["longitude"] = Math.Round(vessel.longitude, 4);
            data["biome"] = GetBiomeName(vessel);

            // CommNet (CAPCOM)
            data["signalStrength"] = 0.0;
            data["isConnected"] = false;
            data["canTransmit"] = false;
            data["relayHops"] = 0;
            if (vessel.connection != null)
            {
                data["isConnected"] = vessel.connection.IsConnected;
                data["canTransmit"] = vessel.connection.IsConnectedHome;
                data["signalStrength"] = Math.Round(vessel.connection.SignalStrength * 100.0, 1);
                if (vessel.connection.ControlPath != null)
                    data["relayHops"] = vessel.connection.ControlPath.Count;
            }

            return data;
        }

        private static List<object> GetCrewData(Vessel vessel)
        {
            var result = new List<object>();
            List<ProtoCrewMember> crew = vessel.GetVesselCrew();
            for (int i = 0; i < crew.Count; i++)
            {
                string role = crew[i].experienceTrait != null ? crew[i].experienceTrait.Title : "Tourist";
                var member = new Dictionary<string, object>();
                member["name"] = crew[i].name;
                member["role"] = role;
                member["status"] = crew[i].rosterStatus.ToString();
                result.Add(member);
            }
            return result;
        }

        private static Dictionary<string, object> GetOrbitData(Orbit orbit)
        {
            double lpeDeg = orbit.argumentOfPeriapsis + orbit.LAN;
            double trueAnomalyDeg = orbit.trueAnomaly * (180.0 / Math.PI);
            double meanAnomalyDeg = orbit.meanAnomaly * (180.0 / Math.PI);
            double meanMotion = orbit.meanMotion;

            var data = new Dictionary<string, object>();
            data["sma"] = orbit.semiMajorAxis;
            data["ecc"] = orbit.eccentricity;
            data["inc"] = orbit.inclination;
            data["lpe"] = lpeDeg;
            data["trueAnomaly"] = trueAnomalyDeg;
            data["meanAnomaly"] = meanAnomalyDeg;
            data["meanMotion"] = meanMotion;
            data["ap"] = orbit.ApA;
            data["pe"] = orbit.PeA;
            data["period"] = orbit.period;
            data["timeToAp"] = orbit.timeToAp;
            data["timeToPe"] = orbit.timeToPe;
            return data;
        }

        private static Dictionary<string, object> GetRefBodyData(CelestialBody body)
        {
            var data = new Dictionary<string, object>();
            data["name"] = body.name;
            data["radius"] = body.Radius;
            data["hasAtmo"] = body.atmosphere;
            data["atmoHeight"] = body.atmosphere ? body.atmosphereDepth : 0.0;
            data["soi"] = body.sphereOfInfluence;
            return data;
        }

        private static List<object> GetBodiesData()
        {
            var result = new List<object>();
            List<CelestialBody> bodies = FlightGlobals.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                string bodyType;
                if (bodies[i].referenceBody == bodies[i])
                    bodyType = "Star";
                else if (bodies[i].referenceBody.referenceBody == bodies[i].referenceBody)
                    bodyType = "Planet";
                else
                    bodyType = "Moon";

                var body = new Dictionary<string, object>();
                body["name"] = bodies[i].name;
                body["type"] = bodyType;
                result.Add(body);
            }
            return result;
        }

        private static List<object> GetVesselsData(Vessel active)
        {
            var result = new List<object>();
            List<Vessel> vessels = FlightGlobals.Vessels;
            for (int i = 0; i < vessels.Count; i++)
            {
                if (vessels[i] == active)
                    continue;
                var v = new Dictionary<string, object>();
                v["name"] = vessels[i].vesselName;
                v["type"] = vessels[i].vesselType.ToString();
                result.Add(v);
            }
            return result;
        }

        private static List<object> GetOrbitingBodiesData(CelestialBody refBody)
        {
            var result = new List<object>();
            if (refBody.orbitingBodies != null)
            {
                for (int i = 0; i < refBody.orbitingBodies.Count; i++)
                {
                    CelestialBody moon = refBody.orbitingBodies[i];
                    var data = GetOrbitalElementsData(moon.orbit, moon.name);
                    data["radius"] = moon.Radius;
                    result.Add(data);
                }
            }
            return result;
        }

        private static List<object> GetNearbyVesselsData(CelestialBody refBody, Vessel active)
        {
            var result = new List<object>();
            List<Vessel> vessels = FlightGlobals.Vessels;
            for (int i = 0; i < vessels.Count; i++)
            {
                if (vessels[i] == active)
                    continue;
                if (vessels[i].orbit == null || vessels[i].orbit.referenceBody != refBody)
                    continue;
                result.Add(GetOrbitalElementsData(vessels[i].orbit, vessels[i].vesselName));
            }
            return result;
        }

        private static Dictionary<string, object> GetTargetOrbitData(Vessel active, CelestialBody refBody)
        {
            ITargetable targetObj = active.targetObject;
            if (targetObj == null)
                return null;

            Orbit targetOrb = null;
            string tgtName = targetObj.GetName();
            if (targetObj is Vessel)
                targetOrb = ((Vessel)targetObj).orbit;
            else if (targetObj is CelestialBody)
                targetOrb = ((CelestialBody)targetObj).orbit;

            if (targetOrb != null && targetOrb.referenceBody == refBody)
                return GetOrbitalElementsData(targetOrb, tgtName);

            return null;
        }

        private static void GetHeadingPitchRoll(Vessel vessel, out double heading, out double pitch, out double roll)
        {
            Vector3d CoM = vessel.CoMD;
            Vector3d up = (CoM - vessel.mainBody.position).normalized;
            Vector3d north = Vector3d.Exclude(up,
                (vessel.mainBody.position + (Vector3d)vessel.mainBody.transform.up * vessel.mainBody.Radius) - CoM).normalized;
            Vector3d east = Vector3d.Cross(up, north).normalized;

            Vector3d fwd = (Vector3d)vessel.ReferenceTransform.up;
            Vector3d right = (Vector3d)vessel.ReferenceTransform.right;

            pitch = Math.Asin(Clamp(Vector3d.Dot(fwd, up), -1.0, 1.0)) * (180.0 / Math.PI);

            Vector3d fwdHoriz = Vector3d.Exclude(up, fwd).normalized;
            heading = Math.Atan2(Vector3d.Dot(fwdHoriz, east), Vector3d.Dot(fwdHoriz, north)) * (180.0 / Math.PI);
            if (heading < 0) heading += 360.0;

            Vector3d levelRight = Vector3d.Cross(fwd, up).normalized;
            Vector3d levelUp = Vector3d.Cross(levelRight, fwd).normalized;
            roll = Math.Atan2(Vector3d.Dot(right, levelUp), Vector3d.Dot(right, levelRight)) * (180.0 / Math.PI);
        }

        private static string FormatSituation(Vessel.Situations situation)
        {
            switch (situation)
            {
                case Vessel.Situations.LANDED: return "Landed";
                case Vessel.Situations.SPLASHED: return "Splashed";
                case Vessel.Situations.PRELAUNCH: return "Pre-launch";
                case Vessel.Situations.FLYING: return "Flying";
                case Vessel.Situations.SUB_ORBITAL: return "Sub-orbital";
                case Vessel.Situations.ORBITING: return "Orbiting";
                case Vessel.Situations.ESCAPING: return "Escaping";
                case Vessel.Situations.DOCKED: return "Docked";
                default: return situation.ToString();
            }
        }

        private static string GetBiomeName(Vessel vessel)
        {
            try
            {
                return ScienceUtil.GetExperimentBiome(vessel.mainBody, vessel.latitude, vessel.longitude);
            }
            catch
            {
                return "Unknown";
            }
        }

        private static double Clamp(double val, double min, double max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }

        private static List<object> GetResourcesData(Vessel vessel)
        {
            var totals = new Dictionary<string, double[]>();
            foreach (Part p in vessel.Parts)
            {
                foreach (PartResource r in p.Resources)
                {
                    if (!totals.ContainsKey(r.resourceName))
                        totals[r.resourceName] = new double[] { 0.0, 0.0 };
                    totals[r.resourceName][0] += r.amount;
                    totals[r.resourceName][1] += r.maxAmount;
                }
            }
            var result = new List<object>();
            foreach (var kvp in totals)
            {
                var res = new Dictionary<string, object>();
                res["name"] = kvp.Key;
                res["amount"] = Math.Round(kvp.Value[0], 2);
                res["maxAmount"] = Math.Round(kvp.Value[1], 2);
                result.Add(res);
            }
            return result;
        }

        private static Dictionary<string, object> GetDeployablesData(Vessel vessel)
        {
            int solarCount = 0, solarDeployed = 0;
            int antennaCount = 0, antennaDeployed = 0;
            int radiatorCount = 0, radiatorDeployed = 0;
            int cargoBayCount = 0, cargoBayOpen = 0;
            int intakeCount = 0, intakeOpen = 0;
            int harvesterCount = 0, harvesterActive = 0;

            foreach (Part p in vessel.Parts)
            {
                foreach (PartModule m in p.Modules)
                {
                    if (m is ModuleDeployableSolarPanel)
                    {
                        solarCount++;
                        if (((ModuleDeployableSolarPanel)m).deployState == ModuleDeployablePart.DeployState.EXTENDED ||
                            ((ModuleDeployableSolarPanel)m).deployState == ModuleDeployablePart.DeployState.EXTENDING)
                            solarDeployed++;
                    }
                    else if (m is ModuleDeployableAntenna)
                    {
                        antennaCount++;
                        if (((ModuleDeployableAntenna)m).deployState == ModuleDeployablePart.DeployState.EXTENDED ||
                            ((ModuleDeployableAntenna)m).deployState == ModuleDeployablePart.DeployState.EXTENDING)
                            antennaDeployed++;
                    }
                    else if (m is ModuleDeployableRadiator)
                    {
                        radiatorCount++;
                        if (((ModuleDeployableRadiator)m).deployState == ModuleDeployablePart.DeployState.EXTENDED ||
                            ((ModuleDeployableRadiator)m).deployState == ModuleDeployablePart.DeployState.EXTENDING)
                            radiatorDeployed++;
                    }
                    else if (m is ModuleCargoBay)
                    {
                        cargoBayCount++;
                        var bay = (ModuleCargoBay)m;
                        int idx = bay.DeployModuleIndex;
                        if (idx >= 0 && idx < p.Modules.Count)
                        {
                            var anim = p.Modules[idx] as ModuleAnimateGeneric;
                            if (anim != null && anim.animTime > 0.5f)
                                cargoBayOpen++;
                        }
                    }
                    else if (m is ModuleResourceIntake)
                    {
                        intakeCount++;
                        if (((ModuleResourceIntake)m).intakeEnabled)
                            intakeOpen++;
                    }
                    else if (m is ModuleResourceHarvester)
                    {
                        harvesterCount++;
                        if (((ModuleResourceHarvester)m).IsActivated)
                            harvesterActive++;
                    }
                }
            }

            var data = new Dictionary<string, object>();
            data["solarPanels"] = MakeDeployableState(solarCount, solarDeployed);
            data["antennas"] = MakeDeployableState(antennaCount, antennaDeployed);
            data["radiators"] = MakeDeployableState(radiatorCount, radiatorDeployed);
            data["cargoBays"] = MakeDeployableState(cargoBayCount, cargoBayOpen);
            data["intakes"] = MakeDeployableState(intakeCount, intakeOpen);
            data["harvesters"] = MakeDeployableState(harvesterCount, harvesterActive);
            return data;
        }

        private static Dictionary<string, object> MakeDeployableState(int count, int active)
        {
            var state = new Dictionary<string, object>();
            state["count"] = count;
            state["active"] = active;
            return state;
        }

        private static Dictionary<string, object> GetOrbitalElementsData(Orbit orbit, string name)
        {
            double lpeDeg = orbit.argumentOfPeriapsis + orbit.LAN;
            double trueAnomalyDeg = orbit.trueAnomaly * (180.0 / Math.PI);

            var data = new Dictionary<string, object>();
            data["name"] = name;
            data["sma"] = orbit.semiMajorAxis;
            data["ecc"] = orbit.eccentricity;
            data["inc"] = orbit.inclination;
            data["lpe"] = lpeDeg;
            data["trueAnomaly"] = trueAnomalyDeg;
            return data;
        }
    }
}
