using System;
using System.Collections.Generic;

namespace KspMissionControl
{
    public class MissionLog
    {
        private struct LogEntry
        {
            public double met;
            public string message;
        }

        private readonly List<LogEntry> entries = new List<LogEntry>();
        private const int MaxEntries = 100;

        public void Start()
        {
            GameEvents.onVesselSituationChange.Add(OnSituationChange);
            GameEvents.onVesselSOIChanged.Add(OnSOIChanged);
            GameEvents.onStageSeparation.Add(OnStageSeparation);
            GameEvents.onLaunch.Add(OnLaunch);
            GameEvents.onCrewOnEva.Add(OnCrewEVA);
            GameEvents.onCrewBoardVessel.Add(OnCrewBoard);
            GameEvents.onPartCouple.Add(OnDock);
            GameEvents.onPartUndock.Add(OnUndock);
            GameEvents.onCrashSplashdown.Add(OnCrash);
        }

        public void Stop()
        {
            GameEvents.onVesselSituationChange.Remove(OnSituationChange);
            GameEvents.onVesselSOIChanged.Remove(OnSOIChanged);
            GameEvents.onStageSeparation.Remove(OnStageSeparation);
            GameEvents.onLaunch.Remove(OnLaunch);
            GameEvents.onCrewOnEva.Remove(OnCrewEVA);
            GameEvents.onCrewBoardVessel.Remove(OnCrewBoard);
            GameEvents.onPartCouple.Remove(OnDock);
            GameEvents.onPartUndock.Remove(OnUndock);
            GameEvents.onCrashSplashdown.Remove(OnCrash);
        }

        private void AddEntry(string message)
        {
            double met = 0;
            if (FlightGlobals.ActiveVessel != null)
                met = FlightGlobals.ActiveVessel.missionTime;

            entries.Add(new LogEntry { met = met, message = message });
            if (entries.Count > MaxEntries)
                entries.RemoveAt(0);
        }

        public List<object> GetLogData()
        {
            var result = new List<object>();
            foreach (var entry in entries)
            {
                var d = new Dictionary<string, object>();
                d["met"] = Math.Round(entry.met, 1);
                d["message"] = entry.message;
                result.Add(d);
            }
            return result;
        }

        private void OnSituationChange(GameEvents.HostedFromToAction<Vessel, Vessel.Situations> data)
        {
            if (data.host != FlightGlobals.ActiveVessel) return;
            string situation;
            switch (data.to)
            {
                case Vessel.Situations.LANDED: situation = "Landed"; break;
                case Vessel.Situations.SPLASHED: situation = "Splashed down"; break;
                case Vessel.Situations.PRELAUNCH: situation = "Pre-launch"; break;
                case Vessel.Situations.FLYING: situation = "Flying"; break;
                case Vessel.Situations.SUB_ORBITAL: situation = "Sub-orbital trajectory"; break;
                case Vessel.Situations.ORBITING: situation = "Orbit achieved"; break;
                case Vessel.Situations.ESCAPING: situation = "Escaping"; break;
                case Vessel.Situations.DOCKED: situation = "Docked"; break;
                default: situation = data.to.ToString(); break;
            }
            AddEntry(situation + " \u2014 " + data.host.mainBody.name);
        }

        private void OnSOIChanged(GameEvents.HostedFromToAction<Vessel, CelestialBody> data)
        {
            if (data.host != FlightGlobals.ActiveVessel) return;
            AddEntry("Entered " + data.to.name + " sphere of influence");
        }

        private void OnStageSeparation(EventReport report)
        {
            AddEntry("Stage separation");
        }

        private void OnLaunch(EventReport report)
        {
            AddEntry("Launch!");
        }

        private void OnCrewEVA(GameEvents.FromToAction<Part, Part> data)
        {
            string name = "Crew member";
            if (data.from != null && data.from.protoModuleCrew != null && data.from.protoModuleCrew.Count > 0)
                name = data.from.protoModuleCrew[0].name;
            AddEntry(name + " began EVA");
        }

        private void OnCrewBoard(GameEvents.FromToAction<Part, Part> data)
        {
            AddEntry("Crew boarded vessel");
        }

        private void OnDock(GameEvents.FromToAction<Part, Part> data)
        {
            AddEntry("Docking confirmed");
        }

        private void OnUndock(Part data)
        {
            AddEntry("Undocking");
        }

        private void OnCrash(EventReport report)
        {
            AddEntry("Impact detected!");
        }
    }
}
