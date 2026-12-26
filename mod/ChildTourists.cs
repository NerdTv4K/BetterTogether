using System.Collections.Generic;

namespace BetterTogether
{
    // The game gives tourists a car without looking at their age (TouristAI.GetCarProbability), so a child can drive.
    // Without Harmony the choice cannot be changed, so the route is: for a child tourist the mod computes a route without a car
    // on the side and, only when it succeeded, hands it to the child. No walking route means the game's own route stays,
    // so nobody disappears. Highway and other outside connections are left alone. Simulation thread only; nothing is saved
    // by the mod.
    internal static class ChildTourists
    {
        struct Trip { internal uint citizen, probe, path, since; internal ushort target; internal bool pending; }

        // By citizen instance: the walking route being computed, or what was last done for this trip.
        static readonly Dictionary<ushort, Trip> trips = new Dictionary<ushort, Trip>();
        static readonly List<ushort> due = new List<ushort>();
        static int pending;

        internal static int Rerouted, NoWalkingRoute;

        internal static void Clear() { trips.Clear(); pending = 0; Rerouted = NoWalkingRoute = 0; }

        internal static bool IsChildTourist(ref Citizen c) =>
            (c.m_flags & Citizen.Flags.Tourist) != 0 && Citizen.GetAgeGroup(c.Age) == Citizen.AgeGroup.Child;

        // Called for a child tourist that has a new route being computed, or (in case the scan missed that) a finished one.
        internal static void Check(ushort id, ref CitizenInstance p, ref Citizen c)
        {
            ushort target = p.m_targetBuilding;
            const Citizen.Flags passing = Citizen.Flags.MovingIn | Citizen.Flags.DummyTraffic | Citizen.Flags.Evacuating;
            bool node = (p.m_flags & CitizenInstance.Flags.TargetIsNode) != 0;
            if (!Logic.NeedsWalk(Citizen.GetAgeGroup(c.Age) == Citizen.AgeGroup.Child, (c.m_flags & Citizen.Flags.Tourist) != 0,
                    (c.m_flags & passing) != 0, c.m_vehicle != 0, target != 0, node, !node && (Outside(target) || Outside(p.m_sourceBuilding)))) return;
            if (p.m_path == 0) return;
            bool known = trips.TryGetValue(id, out var t);
            if (known && t.pending)
            {
                if (t.citizen == p.m_citizen && t.target == target) return;     // already being computed
                Drop(id, t);
                known = false;
            }
            bool waiting = (p.m_flags & CitizenInstance.Flags.WaitingPath) != 0;
            if (!Logic.AskForWalk(waiting, known && t.path == p.m_path, known && t.citizen == p.m_citizen && t.target == target,
                    !waiting && HasCarLane(p.m_path, p.m_pathPositionIndex))) return;
            uint probe = Game.WalkingRouteAside(id, ref p);
            if (probe == 0) NoWalkingRoute++; else pending++;
            trips[id] = new Trip { citizen = p.m_citizen, target = target, path = p.m_path, probe = probe, pending = probe != 0, since = Game.SM.m_currentFrameIndex };
        }

        // Every simulation frame; normally there is nothing or next to nothing to do.
        internal static void Step(uint frame)
        {
            if (pending == 0) return;
            due.Clear();
            foreach (var t in trips) if (t.Value.pending) due.Add(t.Key);
            var cm = Game.CM;
            foreach (ushort id in due)
            {
                var t = trips[id];
                ref CitizenInstance p = ref cm.m_instances.m_buffer[id];
                byte flags = Game.PM.m_pathUnits.m_buffer[t.probe].m_pathFindFlags;
                bool alone = Game.Exists(ref p) && p.m_citizen == t.citizen && p.m_targetBuilding == t.target;
                var step = Logic.Probe((flags & PathUnit.FLAG_READY) != 0, (flags & PathUnit.FLAG_FAILED) != 0, alone,
                    alone && (cm.m_citizens.m_buffer[t.citizen].m_vehicle != 0 || (p.m_flags & (CitizenInstance.Flags.EnteringVehicle | CitizenInstance.Flags.WaitingTransport)) != 0), frame - t.since);
                if (step == ProbeStep.Wait) continue;
                if (step == ProbeStep.Drop)
                {
                    if ((flags & PathUnit.FLAG_FAILED) != 0) NoWalkingRoute++;
                    Drop(id, t);
                    continue;
                }
                // The probe replaces the car route the same way the game gives a walking person a new route.
                Game.ReleaseRoute(ref p);
                p.m_flags &= ~(CitizenInstance.Flags.TryingSpawnVehicle | CitizenInstance.Flags.BoredOfWaiting | CitizenInstance.Flags.WaitingTaxi);
                p.m_path = t.probe;
                p.m_flags |= CitizenInstance.Flags.WaitingPath;
                p.m_waitCounter = 0;
                t.pending = false; t.path = t.probe; t.probe = 0;
                trips[id] = t;
                pending--; Rerouted++;
            }
        }

        static void Drop(ushort id, Trip t)
        {
            Game.PM.ReleasePath(t.probe);
            t.pending = false; t.probe = 0;
            trips[id] = t;                       // remembered, so the same trip is not asked for again
            pending--;
        }

        static bool Outside(ushort building) => building != 0 && (Game.BM.m_buildings.m_buffer[building].m_flags & Building.Flags.IncomingOutgoing) != 0;

        // Does the rest of this route use a car lane? Sharing such a route makes every walker on it take their own car.
        internal static bool HasCarLane(uint path, byte positionIndex)
        {
            var units = Game.PM.m_pathUnits.m_buffer;
            var segments = Game.NM.m_segments.m_buffer;
            int i = positionIndex == 255 ? 0 : positionIndex >> 1, guard = 0;
            while (path != 0 && guard++ < 2000)
            {
                for (; i < units[path].m_positionCount; i++)
                {
                    if (!units[path].GetPosition(i, out var pos) || pos.m_segment == 0) continue;
                    var info = segments[pos.m_segment].Info;
                    if ((object)info == null || info.m_lanes == null || pos.m_lane >= info.m_lanes.Length) continue;
                    var lane = info.m_lanes[pos.m_lane];
                    if ((lane.m_laneType & (NetInfo.LaneType.Vehicle | NetInfo.LaneType.TransportVehicle)) != 0
                        && (lane.m_vehicleType & VehicleInfo.VehicleType.Car) != 0) return true;
                }
                path = units[path].m_nextPathUnit; i = 0;
            }
            return false;
        }
    }
}
