using System;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;

namespace BetterTogether
{
    // Small operations on citizens shared by families and rides. All on the simulation thread, between the game's frames.
    // The mod deliberately patches NO game method (no Harmony), so it stays out of the way of TM:PE, Real Time and Simulation Boost.
    internal static class Game
    {
        internal static CitizenManager CM => Singleton<CitizenManager>.instance;
        internal static BuildingManager BM => Singleton<BuildingManager>.instance;
        internal static VehicleManager VM => Singleton<VehicleManager>.instance;
        internal static NetManager NM => Singleton<NetManager>.instance;
        internal static PathManager PM => Singleton<PathManager>.instance;
        internal static SimulationManager SM => Singleton<SimulationManager>.instance;

        // CitizenAI.StartPathFind(…, VehicleInfo, …) is protected and not virtual; null = on foot and by public transport, without a car of their own.
        delegate bool StartPathFindCall(CitizenAI ai, ushort id, ref CitizenInstance data, Vector3 start, Vector3 destination, VehicleInfo vehicleInfo, bool transport, bool noCost);
        static StartPathFindCall startPathFind;

        internal static bool Prepare()
        {
            if (startPathFind != null) return true;
            foreach (var m in typeof(CitizenAI).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                if (m.Name == "StartPathFind" && m.GetParameters().Length == 7)
                    startPathFind = (StartPathFindCall)Delegate.CreateDelegate(typeof(StartPathFindCall), null, m);
            return startPathFind != null;
        }

        internal static bool Exists(ref CitizenInstance i) =>
            (i.m_flags & (CitizenInstance.Flags.Created | CitizenInstance.Flags.Deleted)) == CitizenInstance.Flags.Created;

        // A healthy, permanent resident who is at the given place and is not going anywhere.
        internal static bool IsFree(ref Citizen c, Citizen.Location where)
        {
            const Citizen.Flags excluded = Citizen.Flags.Tourist | Citizen.Flags.DummyTraffic | Citizen.Flags.MovingIn | Citizen.Flags.Evacuating;
            return (c.m_flags & Citizen.Flags.Created) != 0 && (c.m_flags & excluded) == 0 && c.CurrentLocation == where && c.m_vehicle == 0
                && c.m_homeBuilding != 0 && !c.Dead && !c.Sick && !c.Arrested;
        }

        internal static bool IsAdult(ref Citizen c)
        {
            var w = Citizen.GetAgeGroup(c.Age);
            return w != Citizen.AgeGroup.Child && w != Citizen.AgeGroup.Teen;
        }

        internal static bool IsBuildingWorking(ushort b)
        {
            if (b == 0) return false;
            var f = BM.m_buildings.m_buffer[b].m_flags;
            return (f & Building.Flags.Active) != 0 && (f & (Building.Flags.Evacuating | Building.Flags.Deleted)) == 0;
        }

        internal static ItemClass.Service ServiceOf(ushort b)
        {
            var info = BM.m_buildings.m_buffer[b].Info;
            return (object)info == null ? ItemClass.Service.None : info.m_class.m_service;
        }

        // Room left for new citizen instances (the game's limit, or the one raised by Limit Changer).
        internal static bool HasRoom()
        {
            var cm = CM;
            return cm.m_instanceCount < cm.m_instances.m_size * 0.9f;
        }

        internal static uint HouseholdOf(uint citizen, ref Citizen c) =>
            c.GetContainingUnit(citizen, BM.m_buildings.m_buffer[c.m_homeBuilding].m_citizenUnits, CitizenUnit.Flags.Home);

        internal static float DistanceSq(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z; }

        // A new citizen instance without computing a route: stands at the building's exit and has its destination set.
        internal static bool CreateCitizen(uint citizen, ushort origin, ushort headingTo, out ushort id)
        {
            id = 0;
            var cm = CM;
            if (cm.m_citizens.m_buffer[citizen].m_instance != 0 || !HasRoom()) return false;
            var info = cm.m_citizens.m_buffer[citizen].GetCitizenInfo(citizen);
            if ((object)info == null || !(info.m_citizenAI is HumanAI)) return false;
            if (!cm.CreateCitizenInstance(out id, ref SM.m_randomizer, info, citizen)) return false;
            info.m_citizenAI.SetSource(id, ref cm.m_instances.m_buffer[id], origin);
            SetDestination(id, ref cm.m_instances.m_buffer[id], headingTo);
            cm.m_citizens.m_buffer[citizen].CurrentLocation = Citizen.Location.Moving;
            return true;
        }

        // Changes the destination without computing a route (the game's SetTarget asks for one right away).
        internal static void SetDestination(ushort id, ref CitizenInstance p, ushort destination)
        {
            if (p.m_targetBuilding != 0)
            {
                if ((p.m_flags & CitizenInstance.Flags.TargetIsNode) != 0) NM.m_nodes.m_buffer[p.m_targetBuilding].RemoveTargetCitizen(id, ref p);
                else BM.m_buildings.m_buffer[p.m_targetBuilding].RemoveTargetCitizen(id, ref p);
            }
            p.m_flags &= ~(CitizenInstance.Flags.TargetIsNode | CitizenInstance.Flags.OnTour | CitizenInstance.Flags.BorrowCar
                         | CitizenInstance.Flags.TargetFlags | CitizenInstance.Flags.AtTarget);
            p.m_targetBuilding = destination;
            if (destination != 0) BM.m_buildings.m_buffer[destination].AddTargetCitizen(id, ref p);
            p.m_targetSeed = (byte)SM.m_randomizer.Int32(256u);
        }

        internal static void ReleaseRoute(ref CitizenInstance p)
        {
            if (p.m_path != 0) { PM.ReleasePath(p.m_path); p.m_path = 0u; }
            p.m_flags &= ~CitizenInstance.Flags.WaitingPath;
        }

        internal static Vector3 BuildingPoint(ushort b) => BM.m_buildings.m_buffer[b].CalculateSidewalkPosition();

        // Goes on by foot or public transport, without pulling their own car out of thin air. If there is no route, the instance disappears
        // just like in the game after a failed route (CitizenAI.InvalidPath); otherwise it would walk straight across everything.
        internal static bool WalkingRoute(ushort id, ref CitizenInstance p) => WalkingRoute(id, ref p, true);

        // publicTransport = false: on foot only (daily walks to a nearby park).
        internal static bool WalkingRoute(ushort id, ref CitizenInstance p, bool publicTransport)
        {
            if (p.m_targetBuilding == 0 || (p.m_flags & CitizenInstance.Flags.TargetIsNode) != 0) return false;
            ReleaseRoute(ref p);
            p.m_flags &= ~(CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.WaitingTransport | CitizenInstance.Flags.EnteringVehicle
                         | CitizenInstance.Flags.TryingSpawnVehicle | CitizenInstance.Flags.BoredOfWaiting);
            p.m_waitCounter = 0;
            if (startPathFind(p.Info.m_citizenAI, id, ref p, p.GetLastFramePosition(), BuildingPoint(p.m_targetBuilding), null, publicTransport, false)) return true;
            p.Unspawn(id);
            return false;
        }

        // A route without a car to the current target, computed next to the one the citizen has: nothing about the citizen
        // changes, the caller owns the returned path (0 = no route could even be requested).
        internal static uint WalkingRouteAside(ushort id, ref CitizenInstance p)
        {
            var copy = p;
            copy.m_path = 0u;      // the game releases the path it replaces; the copy has none
            if (!startPathFind(p.Info.m_citizenAI, id, ref copy, p.GetLastFramePosition(), BuildingPoint(p.m_targetBuilding), null, true, false)) return 0u;
            return copy.m_path;
        }

        // Gets out of the car at the given point and walks on.
        internal static void DropOff(uint citizen, Vector3 where)
        {
            var cm = CM;
            ushort id = cm.m_citizens.m_buffer[citizen].m_instance;
            cm.m_citizens.m_buffer[citizen].SetVehicle(citizen, 0, 0u);
            if (id == 0) return;
            ref CitizenInstance p = ref cm.m_instances.m_buffer[id];
            p.Unspawn(id);
            PlaceAt(ref p, where);
            if (WalkingRoute(id, ref p)) p.Spawn(id);
        }

        internal static void PlaceAt(ref CitizenInstance p, Vector3 where)
        {
            p.m_targetPos = new Vector4(where.x, where.y, where.z, 1f);
            var f = default(CitizenInstance.Frame);
            f.m_position = where; f.m_rotation = Quaternion.identity; f.m_velocity = Vector3.zero;
            p.m_frame0 = f; p.m_frame1 = f; p.m_frame2 = f; p.m_frame3 = f;
        }

        // Gets into a standing car (the same way the game does it in ResidentAI.TryJoinVehicle).
        internal static bool GetIn(uint citizen, ushort vehicle)
        {
            var cm = CM;
            ushort id = cm.m_citizens.m_buffer[citizen].m_instance;
            if (id == 0) return false;
            if (cm.m_citizens.m_buffer[citizen].m_vehicle != vehicle) cm.m_citizens.m_buffer[citizen].SetVehicle(citizen, vehicle, 0u);
            if (cm.m_citizens.m_buffer[citizen].m_vehicle != vehicle) return false;
            ref CitizenInstance p = ref cm.m_instances.m_buffer[id];
            ReleaseRoute(ref p);
            p.m_flags &= ~(CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.WaitingTransport | CitizenInstance.Flags.TryingSpawnVehicle
                         | CitizenInstance.Flags.BoredOfWaiting);
            p.m_flags |= CitizenInstance.Flags.EnteringVehicle;
            p.m_waitCounter = 0;
            return true;
        }

        // A passenger car driven by this citizen (the first person in the car, as in PassengerCarAI.GetDriverInstance).
        internal static bool IsDriverOf(uint citizen, ushort vehicle)
        {
            if (vehicle == 0) return false;
            var v = VM.m_vehicles.m_buffer;
            if ((v[vehicle].m_flags & (Vehicle.Flags.Created | Vehicle.Flags.Deleted)) != Vehicle.Flags.Created) return false;
            if (!(v[vehicle].Info?.m_vehicleAI is PassengerCarAI)) return false;
            uint u = v[vehicle].m_citizenUnits;
            return u != 0 && CM.m_units.m_buffer[u].m_citizen0 == citizen;
        }

        internal static int FreeSeats(ushort vehicle)
        {
            int n = 0;
            uint u = VM.m_vehicles.m_buffer[vehicle].m_citizenUnits;
            if (u == 0) return 0;
            for (int i = 0; i < 5; i++) if (CM.m_units.m_buffer[u].GetCitizen(i) == 0) n++;
            return n;
        }

        // Whether the game would give this citizen a car (ResidentAI.GetVehicleInfo: a fixed roll from the citizen id, chance by age).
        internal static bool WouldDrive(uint citizen, ref Citizen c)
        {
            int chance;
            switch (Citizen.GetAgeGroup(c.Age))
            {
                case Citizen.AgeGroup.Teen: chance = 5; break;
                case Citizen.AgeGroup.Young: chance = 15; break;
                case Citizen.AgeGroup.Adult: chance = 20; break;
                case Citizen.AgeGroup.Senior: chance = 10; break;
                default: return false;
            }
            var r = new Randomizer(citizen);
            return r.Int32(100u) < chance;
        }

        // A citizen's permanent consent (not rolled per trip): the same people ride together every day.
        internal static bool Agrees(uint citizen, int percent)
        {
            var r = new Randomizer(unchecked(citizen * 2654435761u + 77u));
            return r.Int32(100u) < percent;
        }
    }
}
