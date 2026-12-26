using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether
{
    // Small children do not walk around the city alone, and an adult from home comes to pick them up from school.
    internal static class Children
    {
        struct Pickup { internal uint adult, since; }
        static readonly Dictionary<uint, Pickup> pickups = new Dictionary<uint, Pickup>();   // child → who is coming for them
        static readonly HashSet<uint> onTheWay = new HashSet<uint>();                           // adults on their way to a child

        internal static int KeptHome, TurnedBack, AdultsSent, FetchedOnFoot;
        internal static void Clear() { pickups.Clear(); onTheWay.Clear(); KeptHome = TurnedBack = AdultsSent = FetchedOnFoot = 0; }

        internal const float Yard = 150f;
        const float MaxWalk = 1500f;
        const uint Patience = 30000u;

        internal static bool IsFetchingChild(uint adult) => onTheWay.Contains(adult);
        internal static void FinishFetching(uint adult) => onTheWay.Remove(adult);

        // The child went out and no adult is going along.
        internal static void WentAlone(uint o, ref Citizen c, ref CitizenInstance p, bool fromHome, Vector3 here)
        {
            ushort destination = p.m_targetBuilding, home = c.m_homeBuilding, school = c.m_workBuilding;
            if (destination == school) return;                            // going to school is a must, even when nobody is at home
            if (destination == home)
            {
                if (Settings.SchoolOn && school != 0 && Game.ServiceOf(school) == ItemClass.Service.Education
                    && Game.DistanceSq(here, Game.BM.m_buildings.m_buffer[school].m_position) < 150f * 150f) FetchFromSchool(o, ref c, school);
                return;
            }
            if (!Settings.ChildrenOn || Game.ServiceOf(destination) == ItemClass.Service.HealthCare) return;
            Vector3 d = Game.BM.m_buildings.m_buffer[home].m_position;
            if (Game.DistanceSq(d, Game.BM.m_buildings.m_buffer[destination].m_position) < Yard * Yard) return;
            if (fromHome)
            {
                // Stays at home. The game has already added the shopping when they left (ResidentAI.StartTransfer); taken back, because there will be none.
                if (Game.ServiceOf(destination) == ItemClass.Service.Commercial)
                {
                    uint g = Game.HouseholdOf(o, ref c);
                    if (g != 0) { ref CitizenUnit u = ref Game.CM.m_units.m_buffer[g]; u.m_goods = (ushort)Mathf.Max(0, u.m_goods - 100); }
                }
                c.SetVisitplace(o, 0, 0u);
                GoBack(ref c, Citizen.Location.Home);
                KeptHome++;
                return;
            }
            // Is at school or in a park and wants to go on into the city: goes back home.
            ushort id = c.m_instance;
            c.SetVisitplace(o, 0, 0u);
            Game.SetDestination(id, ref p, home);
            Game.WalkingRoute(id, ref p);
            TurnedBack++;
        }

        static void GoBack(ref Citizen c, Citizen.Location where)
        {
            ushort id = c.m_instance;
            c.CurrentLocation = where;
            Game.CM.ReleaseCitizenInstance(id);
        }

        // The child waits at school and an adult from home comes for them. They go back together through Families (GroupKind.Return).
        static void FetchFromSchool(uint o, ref Citizen c, ushort school)
        {
            var cm = Game.CM;
            uint frame = Game.SM.m_currentFrameIndex;
            // An old entry (for example, the child was picked up by car that time) does not block today's pickup.
            if (pickups.TryGetValue(o, out var existing) && frame - existing.since < 2 * Patience)
            {
                ushort i = cm.m_citizens.m_buffer[existing.adult].m_instance;
                if (frame - existing.since < Patience && onTheWay.Contains(existing.adult) && i != 0 && cm.m_instances.m_buffer[i].m_targetBuilding == school)
                {
                    GoBack(ref c, Citizen.Location.Work);
                    return;
                }
                pickups.Remove(o);
                onTheWay.Remove(existing.adult);
                return;                                           // nobody made it there, the child goes alone
            }
            Vector3 d = Game.BM.m_buildings.m_buffer[c.m_homeBuilding].m_position, s = Game.BM.m_buildings.m_buffer[school].m_position;
            float distance = Game.DistanceSq(d, s);
            if (distance < 100f * 100f || distance > MaxWalk * MaxWalk || !Game.IsBuildingWorking(school)) return;
            uint home = Game.HouseholdOf(o, ref c);
            if (home == 0) return;
            for (int i = 0; i < 5; i++)
            {
                uint a = cm.m_units.m_buffer[home].GetCitizen(i);
                if (a == 0 || a == o) continue;
                ref Citizen k = ref cm.m_citizens.m_buffer[a];
                if (k.m_instance != 0 || k.m_homeBuilding != c.m_homeBuilding || !Game.IsAdult(ref k) || !Game.IsFree(ref k, Citizen.Location.Home) || !RealTimeSupport.CanGoOut(a)) continue;
                if (!Game.CreateCitizen(a, k.m_homeBuilding, school, out ushort id)) return;
                if (!Game.WalkingRoute(id, ref cm.m_instances.m_buffer[id])) return;
                pickups[o] = new Pickup { adult = a, since = frame };
                onTheWay.Add(a);
                Families.FetchChild(o, a, school);
                GoBack(ref c, Citizen.Location.Work);
                AdultsSent++;
                return;
            }
        }

        internal static void PickedUp(uint child) { pickups.Remove(child); FetchedOnFoot++; }
    }

    // On the way back from work, stops at a shop near home before the household runs out of goods and somebody has to make a separate trip.
    internal static class Shopping
    {
        internal static int AfterWork, NoShopFound;
        internal static void Clear() { AfterWork = NoShopFound = 0; }

        // The game sends somebody shopping below 200 (ResidentAI.SimulationStep); we do it a little earlier.
        const int LowGoods = 300;
        const float NearHome = 320f;

        // The route home is still being computed, so the change of destination is invisible and replaces that route.
        internal static bool OnTheWayHome(uint o, ref Citizen c, ref CitizenInstance p)
        {
            if (!Game.IsAdult(ref c) || (c.m_flags & Citizen.Flags.Student) != 0 || c.CurrentLocation != Citizen.Location.Moving) return false;
            uint home = Game.HouseholdOf(o, ref c);
            if (home == 0 || Game.CM.m_units.m_buffer[home].m_goods >= LowGoods) return false;
            ushort shop = Find(c.m_workBuilding, c.m_homeBuilding);
            if (shop == 0) { NoShopFound++; return false; }
            c.SetVisitplace(o, shop, 0u);
            if (c.m_visitBuilding != shop) { c.SetVisitplace(o, 0, 0u); return false; }
            ref CitizenUnit u = ref Game.CM.m_units.m_buffer[home];
            u.m_goods += 100;                                     // the same amount the game adds when somebody leaves for a shop
            for (int i = 0; i < 5; i++)
            {
                uint k = u.GetCitizen(i);
                if (k != 0) Game.CM.m_citizens.m_buffer[k].m_flags &= ~Citizen.Flags.NeedGoods;
            }
            ushort id = c.m_instance;
            if (SharedRides.CameWithoutCar(o))
            {
                SharedRides.ReturnedHome(o);
                Game.SetDestination(id, ref p, shop);
                Game.WalkingRoute(id, ref p);
            }
            else
            {
                Game.ReleaseRoute(ref p);
                p.Info.m_citizenAI.SetTarget(id, ref p, shop);
            }
            AfterWork++;
            return true;
        }

        static ushort Find(ushort work, ushort home)
        {
            var bm = Game.BM;
            Vector3 a = bm.m_buildings.m_buffer[work].m_position, b = bm.m_buildings.m_buffer[home].m_position;
            float straight = Mathf.Sqrt(Game.DistanceSq(a, b)), shortest = straight * 0.2f + 100f;   // how much longer the way may get
            int res = (int)Mathf.Sqrt(bm.m_buildingGrid.Length);
            int x0 = SharedRides.GridCell(b.x - NearHome, res), x1 = SharedRides.GridCell(b.x + NearHome, res);
            int z0 = SharedRides.GridCell(b.z - NearHome, res), z1 = SharedRides.GridCell(b.z + NearHome, res);
            ushort result = 0;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    ushort s = bm.m_buildingGrid[z * res + x];
                    int guard = 0;
                    while (s != 0 && guard++ < 65536)
                    {
                        ref Building bb = ref bm.m_buildings.m_buffer[s];
                        if (bb.m_citizenUnits != 0 && Game.ServiceOf(s) == ItemClass.Service.Commercial && Game.IsBuildingWorking(s))
                        {
                            float detour = Mathf.Sqrt(Game.DistanceSq(a, bb.m_position)) + Mathf.Sqrt(Game.DistanceSq(bb.m_position, b)) - straight;
                            if (detour < shortest)
                            {
                                bb.Info.m_buildingAI.GetMaterialAmount(s, ref bb, TransferManager.TransferReason.Shopping, out int stock, out _);
                                if (stock >= 500) { shortest = detour; result = s; }
                            }
                        }
                        s = bb.m_nextGridBuilding;
                    }
                }
            return result;
        }
    }

    // Tourists who are at the same place join into groups of 2–4 and go on sightseeing together; they also leave the city together.
    internal static class Tourists
    {
        static readonly Dictionary<uint, uint> groupOf = new Dictionary<uint, uint>();   // tourist → group number
        static readonly List<uint> candidates = new List<uint>(4);
        internal static int Trips, Joined;
        internal static void Clear() { groupOf.Clear(); Trips = Joined = 0; }

        internal static void SetsOff(uint leader, ref Citizen c, ref CitizenInstance p)
        {
            ushort destination = p.m_targetBuilding;
            bool leavingCity = (c.m_flags & Citizen.Flags.DummyTraffic) != 0;
            uint index;
            bool hasGroup = groupOf.TryGetValue(leader, out index);
            if (leavingCity) { if (!hasGroup) return; }
            else if (destination != c.m_visitBuilding || !Game.IsBuildingWorking(destination) || (!hasGroup && !Game.Agrees(leader, Settings.TouristChance))) return;

            Vector3 here = p.GetLastFramePosition();
            var bm = Game.BM;
            ushort origin = p.m_sourceBuilding;                     // can be out of date when they go on to another place
            if (origin == 0 || Game.DistanceSq(here, bm.m_buildings.m_buffer[origin].m_position) > 150f * 150f)
                origin = bm.FindBuilding(here, 100f, ItemClass.Service.None, ItemClass.SubService.None, Building.Flags.Created | Building.Flags.Active, Building.Flags.Deleted);
            if (origin == 0 || origin == destination) return;

            var cm = Game.CM;
            int missing = hasGroup ? 3 : 1 + (int)(leader % 3u);            // a new group has 2–4 people, an existing one goes in full
            candidates.Clear();
            uint u = bm.m_buildings.m_buffer[origin].m_citizenUnits;
            int guard = 0;
            while (u != 0 && guard++ < 2000 && candidates.Count < missing)
            {
                if ((cm.m_units.m_buffer[u].m_flags & CitizenUnit.Flags.Visit) != 0)
                    for (int i = 0; i < 5 && candidates.Count < missing; i++)
                    {
                        uint o = cm.m_units.m_buffer[u].GetCitizen(i);
                        if (o == 0 || o == leader || !IsFree(ref cm.m_citizens.m_buffer[o], origin) || Families.IsInGroup(o)) continue;
                        bool inOtherGroup = groupOf.TryGetValue(o, out uint theirGroup);
                        if (hasGroup ? !inOtherGroup || theirGroup != index
                               : inOtherGroup || cm.m_citizens.m_buffer[o].WealthLevel != c.WealthLevel || !Game.Agrees(o, Settings.TouristChance)) continue;
                        candidates.Add(o);
                    }
                u = cm.m_units.m_buffer[u].m_nextUnit;
            }
            if (leavingCity) groupOf.Remove(leader);
            else if (hasGroup && candidates.Count == 0) groupOf.Remove(leader);   // left alone; may join others next time they go out
            if (candidates.Count == 0 || !Families.CanShareRoute(ref p, destination)) return;
            bool car = ChildTourists.HasCarLane(p.m_path, p.m_pathPositionIndex);
            if (!Logic.MayShareRoute(Citizen.GetAgeGroup(c.Age) == Citizen.AgeGroup.Child, car)) return;   // the child leader gets a walking route first
            if (!hasGroup) index = leader;

            int n = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                uint o = candidates[i];
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                if (!Logic.MayShareRoute(Citizen.GetAgeGroup(k.Age) == Citizen.AgeGroup.Child, car)) continue;
                if (!leavingCity)
                {
                    k.SetVisitplace(o, destination, 0u);
                    if (k.m_visitBuilding != destination) { k.SetVisitplace(o, origin, 0u); continue; }
                }
                if (!Families.Join(o, ref k, ref p, origin, destination, here, i + 1))
                {
                    if (!leavingCity) k.SetVisitplace(o, origin, 0u);
                    continue;
                }
                if (leavingCity)
                {
                    k.m_flags |= Citizen.Flags.DummyTraffic;      // like TouristAI.StartTransfer for LeaveCity
                    k.SetVisitplace(o, 0, 0u);
                    k.SetHotel(o, 0, 0u);
                    groupOf.Remove(o);
                }
                else groupOf[o] = index;
                Families.AddTourist(leader, o, destination);
                n++;
            }
            if (n == 0) return;
            if (!leavingCity) groupOf[leader] = index;
            Trips++; Joined += n;
        }

        static bool IsFree(ref Citizen k, ushort where)
        {
            const Citizen.Flags excluded = Citizen.Flags.DummyTraffic | Citizen.Flags.MovingIn | Citizen.Flags.Evacuating;
            return (k.m_flags & (Citizen.Flags.Created | Citizen.Flags.Tourist)) == (Citizen.Flags.Created | Citizen.Flags.Tourist) && (k.m_flags & excluded) == 0
                && k.CurrentLocation == Citizen.Location.Visit && k.m_visitBuilding == where && k.m_vehicle == 0
                && !k.Dead && !k.Sick && !k.Arrested && !k.Collapsed;
        }
    }
}
