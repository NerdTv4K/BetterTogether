using System;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;

namespace BetterTogether
{
    // Drobne operacje na mieszkańcach wspólne dla rodzin i przejazdów. Wszystko na wątku symulacji, między klatkami gry.
    // Mod celowo NIE łata żadnej metody gry (bez Harmony): nie wchodzi w drogę TM:PE, Real Time ani Simulation Boost.
    internal static class Gra
    {
        internal static CitizenManager CM => Singleton<CitizenManager>.instance;
        internal static BuildingManager BM => Singleton<BuildingManager>.instance;
        internal static VehicleManager VM => Singleton<VehicleManager>.instance;
        internal static NetManager NM => Singleton<NetManager>.instance;
        internal static PathManager PM => Singleton<PathManager>.instance;
        internal static SimulationManager SM => Singleton<SimulationManager>.instance;

        // CitizenAI.StartPathFind(…, VehicleInfo, …) jest protected i niewirtualna; null = pieszo i komunikacją, bez własnego auta.
        delegate bool TrasaD(CitizenAI ai, ushort id, ref CitizenInstance data, Vector3 start, Vector3 cel, VehicleInfo pojazd, bool transport, bool bezKosztu);
        static TrasaD trasa;

        internal static bool Przygotuj()
        {
            if (trasa != null) return true;
            foreach (var m in typeof(CitizenAI).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                if (m.Name == "StartPathFind" && m.GetParameters().Length == 7)
                    trasa = (TrasaD)Delegate.CreateDelegate(typeof(TrasaD), null, m);
            return trasa != null;
        }

        internal static bool Jest(ref CitizenInstance i) =>
            (i.m_flags & (CitizenInstance.Flags.Created | CitizenInstance.Flags.Deleted)) == CitizenInstance.Flags.Created;

        // Zdrowy, stały mieszkaniec, który jest w danym miejscu i nigdzie nie jedzie.
        internal static bool Wolny(ref Citizen c, Citizen.Location gdzie)
        {
            const Citizen.Flags zle = Citizen.Flags.Tourist | Citizen.Flags.DummyTraffic | Citizen.Flags.MovingIn | Citizen.Flags.Evacuating;
            return (c.m_flags & Citizen.Flags.Created) != 0 && (c.m_flags & zle) == 0 && c.CurrentLocation == gdzie && c.m_vehicle == 0
                && c.m_homeBuilding != 0 && !c.Dead && !c.Sick && !c.Arrested;
        }

        internal static bool Dorosly(ref Citizen c)
        {
            var w = Citizen.GetAgeGroup(c.Age);
            return w != Citizen.AgeGroup.Child && w != Citizen.AgeGroup.Teen;
        }

        internal static bool DzialaBudynek(ushort b)
        {
            if (b == 0) return false;
            var f = BM.m_buildings.m_buffer[b].m_flags;
            return (f & Building.Flags.Active) != 0 && (f & (Building.Flags.Evacuating | Building.Flags.Deleted)) == 0;
        }

        internal static ItemClass.Service Usluga(ushort b)
        {
            var info = BM.m_buildings.m_buffer[b].Info;
            return (object)info == null ? ItemClass.Service.None : info.m_class.m_service;
        }

        // Zapas miejsca na nowe postacie (limit gry albo powiększony przez Limit Changer).
        internal static bool JestMiejsce()
        {
            var cm = CM;
            return cm.m_instanceCount < cm.m_instances.m_size * 0.9f;
        }

        internal static uint Gospodarstwo(uint obywatel, ref Citizen c) =>
            c.GetContainingUnit(obywatel, BM.m_buildings.m_buffer[c.m_homeBuilding].m_citizenUnits, CitizenUnit.Flags.Home);

        internal static float OdlKw(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z; }

        // Nowa postać bez liczenia trasy: stoi przy wyjściu z budynku i ma ustawiony cel.
        internal static bool NowaPostac(uint obywatel, ushort skad, ushort dokad, out ushort id)
        {
            id = 0;
            var cm = CM;
            if (cm.m_citizens.m_buffer[obywatel].m_instance != 0 || !JestMiejsce()) return false;
            var info = cm.m_citizens.m_buffer[obywatel].GetCitizenInfo(obywatel);
            if ((object)info == null || !(info.m_citizenAI is HumanAI)) return false;
            if (!cm.CreateCitizenInstance(out id, ref SM.m_randomizer, info, obywatel)) return false;
            info.m_citizenAI.SetSource(id, ref cm.m_instances.m_buffer[id], skad);
            UstawCel(id, ref cm.m_instances.m_buffer[id], dokad);
            cm.m_citizens.m_buffer[obywatel].CurrentLocation = Citizen.Location.Moving;
            return true;
        }

        // Zmiana celu bez liczenia trasy (SetTarget gry od razu zleca trasę).
        internal static void UstawCel(ushort id, ref CitizenInstance p, ushort cel)
        {
            if (p.m_targetBuilding != 0)
            {
                if ((p.m_flags & CitizenInstance.Flags.TargetIsNode) != 0) NM.m_nodes.m_buffer[p.m_targetBuilding].RemoveTargetCitizen(id, ref p);
                else BM.m_buildings.m_buffer[p.m_targetBuilding].RemoveTargetCitizen(id, ref p);
            }
            p.m_flags &= ~(CitizenInstance.Flags.TargetIsNode | CitizenInstance.Flags.OnTour | CitizenInstance.Flags.BorrowCar
                         | CitizenInstance.Flags.TargetFlags | CitizenInstance.Flags.AtTarget);
            p.m_targetBuilding = cel;
            if (cel != 0) BM.m_buildings.m_buffer[cel].AddTargetCitizen(id, ref p);
            p.m_targetSeed = (byte)SM.m_randomizer.Int32(256u);
        }

        internal static void ZwolnijTrase(ref CitizenInstance p)
        {
            if (p.m_path != 0) { PM.ReleasePath(p.m_path); p.m_path = 0u; }
            p.m_flags &= ~CitizenInstance.Flags.WaitingPath;
        }

        internal static Vector3 PunktBudynku(ushort b) => BM.m_buildings.m_buffer[b].CalculateSidewalkPosition();

        // Dalej pieszo albo komunikacją, bez wyciągania własnego auta „z powietrza”. Gdy trasy nie ma, postać znika
        // tak jak w grze po nieudanej trasie (CitizenAI.InvalidPath) – inaczej szłaby na przełaj.
        internal static bool TrasaPieszo(ushort id, ref CitizenInstance p) => TrasaPieszo(id, ref p, true);

        // komunikacja = false: tylko pieszo (ruch codzienny do pobliskiego parku).
        internal static bool TrasaPieszo(ushort id, ref CitizenInstance p, bool komunikacja)
        {
            if (p.m_targetBuilding == 0 || (p.m_flags & CitizenInstance.Flags.TargetIsNode) != 0) return false;
            ZwolnijTrase(ref p);
            p.m_flags &= ~(CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.WaitingTransport | CitizenInstance.Flags.EnteringVehicle
                         | CitizenInstance.Flags.TryingSpawnVehicle | CitizenInstance.Flags.BoredOfWaiting);
            p.m_waitCounter = 0;
            if (trasa(p.Info.m_citizenAI, id, ref p, p.GetLastFramePosition(), PunktBudynku(p.m_targetBuilding), null, komunikacja, false)) return true;
            p.Unspawn(id);
            return false;
        }

        // A route without a car to the current target, computed next to the one the citizen has: nothing about the citizen
        // changes, the caller owns the returned path (0 = no route could even be requested).
        internal static uint WalkingRouteAside(ushort id, ref CitizenInstance p)
        {
            var copy = p;
            copy.m_path = 0u;      // the game releases the path it replaces; the copy has none
            if (!trasa(p.Info.m_citizenAI, id, ref copy, p.GetLastFramePosition(), PunktBudynku(p.m_targetBuilding), null, true, false)) return 0u;
            return copy.m_path;
        }

        // Wysiada z auta na podany punkt i idzie dalej.
        internal static void Wysadz(uint obywatel, Vector3 gdzie)
        {
            var cm = CM;
            ushort id = cm.m_citizens.m_buffer[obywatel].m_instance;
            cm.m_citizens.m_buffer[obywatel].SetVehicle(obywatel, 0, 0u);
            if (id == 0) return;
            ref CitizenInstance p = ref cm.m_instances.m_buffer[id];
            p.Unspawn(id);
            Postaw(ref p, gdzie);
            if (TrasaPieszo(id, ref p)) p.Spawn(id);
        }

        internal static void Postaw(ref CitizenInstance p, Vector3 gdzie)
        {
            p.m_targetPos = new Vector4(gdzie.x, gdzie.y, gdzie.z, 1f);
            var f = default(CitizenInstance.Frame);
            f.m_position = gdzie; f.m_rotation = Quaternion.identity; f.m_velocity = Vector3.zero;
            p.m_frame0 = f; p.m_frame1 = f; p.m_frame2 = f; p.m_frame3 = f;
        }

        // Wsiada do stojącego auta (tak samo jak robi to gra w ResidentAI.TryJoinVehicle).
        internal static bool Wsiadaj(uint obywatel, ushort auto)
        {
            var cm = CM;
            ushort id = cm.m_citizens.m_buffer[obywatel].m_instance;
            if (id == 0) return false;
            if (cm.m_citizens.m_buffer[obywatel].m_vehicle != auto) cm.m_citizens.m_buffer[obywatel].SetVehicle(obywatel, auto, 0u);
            if (cm.m_citizens.m_buffer[obywatel].m_vehicle != auto) return false;
            ref CitizenInstance p = ref cm.m_instances.m_buffer[id];
            ZwolnijTrase(ref p);
            p.m_flags &= ~(CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.WaitingTransport | CitizenInstance.Flags.TryingSpawnVehicle
                         | CitizenInstance.Flags.BoredOfWaiting);
            p.m_flags |= CitizenInstance.Flags.EnteringVehicle;
            p.m_waitCounter = 0;
            return true;
        }

        // Auto osobowe, które prowadzi ten mieszkaniec (pierwsza osoba w aucie, jak w PassengerCarAI.GetDriverInstance).
        internal static bool Prowadzi(uint obywatel, ushort auto)
        {
            if (auto == 0) return false;
            var v = VM.m_vehicles.m_buffer;
            if ((v[auto].m_flags & (Vehicle.Flags.Created | Vehicle.Flags.Deleted)) != Vehicle.Flags.Created) return false;
            if (!(v[auto].Info?.m_vehicleAI is PassengerCarAI)) return false;
            uint u = v[auto].m_citizenUnits;
            return u != 0 && CM.m_units.m_buffer[u].m_citizen0 == obywatel;
        }

        internal static int WolneMiejsca(ushort auto)
        {
            int n = 0;
            uint u = VM.m_vehicles.m_buffer[auto].m_citizenUnits;
            if (u == 0) return 0;
            for (int i = 0; i < 5; i++) if (CM.m_units.m_buffer[u].GetCitizen(i) == 0) n++;
            return n;
        }

        // Czy gra dałaby temu mieszkańcowi auto (ResidentAI.GetVehicleInfo: stały los z numeru mieszkańca, szansa wg wieku).
        internal static bool JezdziAutem(uint obywatel, ref Citizen c)
        {
            int szansa;
            switch (Citizen.GetAgeGroup(c.Age))
            {
                case Citizen.AgeGroup.Teen: szansa = 5; break;
                case Citizen.AgeGroup.Young: szansa = 15; break;
                case Citizen.AgeGroup.Adult: szansa = 20; break;
                case Citizen.AgeGroup.Senior: szansa = 10; break;
                default: return false;
            }
            var r = new Randomizer(obywatel);
            return r.Int32(100u) < szansa;
        }

        // Stała zgoda mieszkańca (nie losowana co wyjazd): ci sami ludzie jeżdżą razem codziennie.
        internal static bool Zgoda(uint obywatel, int procent)
        {
            var r = new Randomizer(unchecked(obywatel * 2654435761u + 77u));
            return r.Int32(100u) < procent;
        }
    }
}
