using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether
{
    // Daily walks: in the morning some free adults go to exercise in a nearby park, in the evening for a walk, in pairs
    // or small groups (household first, then neighbours from the same building). The leader gets a walking route (no car, no public transport)
    // and when they set off, the others join their route as in Families.Gather. Going back home is left to the game (or Real Time).
    // Cost: only in the walking hours, 16 buildings per frame, at most one group leaving per frame and a limit of groups at a time.
    internal static class DailyWalks
    {
        sealed class Plan
        {
            internal WalkPeriod period;
            internal ushort park;
            internal uint since;
            internal readonly List<uint> companions = new List<uint>(3);
        }

        static readonly Dictionary<uint, Plan> plans = new Dictionary<uint, Plan>(145);     // leader → who will go along
        static readonly HashSet<uint> busy = new HashSet<uint>();                       // leaders and companions from the plans
        static readonly Dictionary<ushort, ushort> parks = new Dictionary<ushort, ushort>(); // home → closest park (0 = none)
        static readonly List<uint> candidates = new List<uint>(16), old = new List<uint>(8);
        static readonly List<uint> householdCandidates = new List<uint>(16);
        static int cursor;
        static uint parksSince;

        internal static int ExerciseGroups, WalkGroups, Joined, NoParkFound;   // since the city was loaded
        internal static int PlanCount => plans.Count;

        internal static void Clear()
        {
            plans.Clear(); busy.Clear(); parks.Clear(); candidates.Clear(); old.Clear(); householdCandidates.Clear();
            cursor = 0; parksSince = 0;
            ExerciseGroups = WalkGroups = Joined = NoParkFound = 0;
        }

        const float ParkRange = 600f;     // a "nearby" park: about 7 minutes of walking in the game
        const int HomeChance = 15;          // % of buildings per pass, so that it does not always start from the same ones

        // Clock: with Real Time its own (m_currentGameTime), without it the game's sun (m_currentDayTimeHour), and with nights off the game date.
        internal static float Hour
        {
            get
            {
                var sm = Game.SM;
                if (RealTimeSupport.IsInstalled || !sm.m_enableDayNight) return (float)sm.m_currentGameTime.TimeOfDay.TotalHours;
                return sm.m_currentDayTimeHour;
            }
        }

        // Simulation thread, every frame.
        internal static void Step(uint frame)
        {
            if ((frame & 255u) == 0) Cleanup(frame);
            if (!Settings.DailyWalksOn || !RealTimeSupport.WalksAllowed) return;
            var period = Logic.PeriodAt(Hour);
            if (period == WalkPeriod.None) return;
            if (plans.Count + Families.WalksNow >= Logic.MaxWalkGroups(Game.CM.m_citizenCount) || !Game.HasRoom()) return;
            var b = Game.BM.m_buildings.m_buffer;
            for (int n = 0; n < 16; n++)
            {
                if (++cursor >= b.Length) cursor = 1;
                ref Building building = ref b[cursor];
                if ((building.m_flags & (Building.Flags.Created | Building.Flags.Active | Building.Flags.Deleted | Building.Flags.Evacuating | Building.Flags.Abandoned))
                    != (Building.Flags.Created | Building.Flags.Active) || building.m_citizenUnits == 0) continue;
                var info = building.Info;
                if ((object)info == null || info.m_class.m_service != ItemClass.Service.Residential) continue;
                if (Game.SM.m_randomizer.Int32(100u) >= HomeChance) continue;
                if (StartWalk((ushort)cursor, ref building, period, frame)) return;
            }
        }

        static ushort Park(ushort home, ref Building building, uint frame)
        {
            // Refreshed once per game day (65536 frames): parks get built and demolished.
            if (frame - parksSince > 65536u) { parks.Clear(); parksSince = frame; }
            if (!parks.TryGetValue(home, out ushort park) || (park != 0 && !Game.IsBuildingWorking(park)))
            {
                park = Game.BM.FindBuilding(building.m_position, ParkRange, ItemClass.Service.Beautification, ItemClass.SubService.None,
                                           Building.Flags.Created | Building.Flags.Active, Building.Flags.Deleted | Building.Flags.Evacuating | Building.Flags.Abandoned);
                parks[home] = park;
            }
            return park;
        }

        // Somebody can go: healthy, at home, not going anywhere, and Real Time has no other plans for them.
        static bool CanJoin(uint o, ref Citizen c, bool adultsOnly)
        {
            if (!Game.IsFree(ref c, Citizen.Location.Home) || c.m_instance != 0 || busy.Contains(o) || Families.IsInGroup(o)) return false;
            if (adultsOnly && !Game.IsAdult(ref c)) return false;
            return RealTimeSupport.CanGoOut(o);
        }

        static bool StartWalk(ushort home, ref Building building, WalkPeriod period, uint frame)
        {
            var cm = Game.CM;
            // Leader: an adult from a random household in the building.
            candidates.Clear();
            uint u = building.m_citizenUnits; int guard = 0;
            while (u != 0 && guard++ < 512 && candidates.Count < 16)
            {
                ref CitizenUnit j = ref cm.m_units.m_buffer[u];
                if ((j.m_flags & CitizenUnit.Flags.Home) != 0)
                    for (int i = 0; i < 5; i++)
                    {
                        uint o = j.GetCitizen(i);
                        if (o != 0 && CanJoin(o, ref cm.m_citizens.m_buffer[o], true)) candidates.Add(o);
                    }
                u = j.m_nextUnit;
            }
            if (candidates.Count < 2) return false;                  // nobody would go along, so they stay at home
            ushort park = Park(home, ref building, frame);
            if (park == 0) { NoParkFound++; return false; }

            uint leader = candidates[Game.SM.m_randomizer.Int32((uint)candidates.Count)];
            ref Citizen c = ref cm.m_citizens.m_buffer[leader];
            uint household = Game.HouseholdOf(leader, ref c);
            var plan = new Plan { period = period, park = park, since = frame };
            int howMany = 1 + Game.SM.m_randomizer.Int32(3u);      // 1–3 people with the leader

            // Household first (in the evening also children and teenagers: a family walk), then neighbours (adults only).
            if (household != 0)
            {
                householdCandidates.Clear();
                for (int i = 0; i < 5; i++)
                {
                    uint o = cm.m_units.m_buffer[household].GetCitizen(i);
                    if (o != 0 && o != leader && CanJoin(o, ref cm.m_citizens.m_buffer[o], period == WalkPeriod.Morning)) householdCandidates.Add(o);
                }
                for (int i = 0; i < householdCandidates.Count && plan.companions.Count < howMany; i++) plan.companions.Add(householdCandidates[i]);
            }
            for (int i = 0; i < candidates.Count && plan.companions.Count < howMany; i++)
            {
                uint o = candidates[i];
                if (o != leader && !plan.companions.Contains(o)) plan.companions.Add(o);
            }
            if (plan.companions.Count == 0) return false;

            if (!GoOut(leader, ref c, home, park)) return false;
            plans[leader] = plan;
            busy.Add(leader);
            foreach (uint o in plan.companions) busy.Add(o);
            return true;
        }

        // The leader leaves home on foot (null instead of a car, no public transport). The others join once there is a route.
        static bool GoOut(uint o, ref Citizen c, ushort home, ushort park)
        {
            c.SetVisitplace(o, park, 0u);
            if (c.m_visitBuilding != park) return false;          // the park is full
            if (!Game.CreateCitizen(o, home, park, out ushort id)) { c.SetVisitplace(o, 0, 0u); return false; }
            ref CitizenInstance p = ref Game.CM.m_instances.m_buffer[id];
            if (Game.WalkingRoute(id, ref p, false)) return true;
            Game.CM.ReleaseCitizenInstance(id);
            c.CurrentLocation = Citizen.Location.Home;
            c.SetVisitplace(o, 0, 0u);
            return false;
        }

        // The leader has just set off (Families.SetsOff): their plan, if this is the walk we sent them on.
        internal static bool Take(uint leader, ushort destination, out WalkPeriod period, out List<uint> companions)
        {
            period = WalkPeriod.None; companions = null;
            if (plans.Count == 0 || !plans.TryGetValue(leader, out var plan)) return false;
            plans.Remove(leader);
            busy.Remove(leader);
            foreach (uint o in plan.companions) busy.Remove(o);
            if (plan.park != destination) return false;
            period = plan.period; companions = plan.companions;
            return true;
        }

        // Plans whose leader never set off (no route, or Real Time turned them back): people are released after about 3 game hours.
        static void Cleanup(uint frame)
        {
            if (plans.Count == 0) return;
            old.Clear();
            foreach (var p in plans) if (frame - p.Value.since > 8192u) old.Add(p.Key);
            foreach (uint o in old)
            {
                foreach (uint t in plans[o].companions) busy.Remove(t);
                plans.Remove(o); busy.Remove(o);
            }
        }
    }

    internal static partial class Families
    {
        internal static int WalksNow;     // exercise and walk groups on the way

        // The leader of an exercise or walk group sets off: those chosen by DailyWalks.StartWalk join their route (if they are still free).
        static bool GatherWalk(uint leader, ref CitizenInstance p, ushort destination, WalkPeriod period, List<uint> companions, Vector3 here)
        {
            if (companions == null || companions.Count == 0 || !CanShareRoute(ref p, destination)) return false;
            var cm = Game.CM;
            WalkingGroup g = null;
            bool hasAdult = false;
            int place = 0;
            foreach (uint o in companions)
            {
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                if (inGroup.Contains(o) || k.m_instance != 0 || !Game.IsFree(ref k, Citizen.Location.Home) || !RealTimeSupport.CanGoOut(o)) continue;
                if (Game.DistanceSq(here, Game.BM.m_buildings.m_buffer[k.m_homeBuilding].m_position) > NearHome * NearHome * 4f) continue;
                k.SetVisitplace(o, destination, 0u);
                if (k.m_visitBuilding != destination) continue;
                if (!Join(o, ref k, ref p, k.m_homeBuilding, destination, here, place++)) { k.SetVisitplace(o, 0, 0u); continue; }
                if (Game.IsAdult(ref k)) hasAdult = true;
                if (g == null) g = new WalkingGroup { leaderId = leader, destination = destination, kind = period == WalkPeriod.Morning ? GroupKind.Exercise : GroupKind.Walk, since = Game.SM.m_currentFrameIndex };
                g.members.Add(o); inGroup.Add(o);
                DailyWalks.Joined++;
            }
            if (g == null) return false;
            groups.Add(g); inGroup.Add(leader); WalksNow++;
            if (g.kind == GroupKind.Exercise) DailyWalks.ExerciseGroups++; else DailyWalks.WalkGroups++;
            return hasAdult;
        }
    }
}
