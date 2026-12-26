using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether
{
    // Going out together: when somebody leaves home for a shop, a park and so on, the household goes along on THE SAME route
    // (the game computes it once; routes count their users). They come back the same way. A parent walks a child to school.
    internal static partial class Families
    {
        // Order = Logic.Group* (view of groups in the statistics window).
        enum GroupKind { Outing, Return, ToSchool, FetchChild, Tourists, Exercise, Walk }

        sealed class WalkingGroup
        {
            internal uint leaderId;
            internal ushort destination;
            internal uint since;
            internal GroupKind kind;
            internal readonly List<uint> members = new List<uint>(4);
            internal int stepFrames;                   // bits: in which of the 16 frames somebody from the group takes a step (Formation.cs)
            internal List<uint> pupils;           // children picked up from school who walk home with this group (ModApi)
            internal int waitCount, fromSchool;       // fromSchool: how many children picked up from school go back with this group
#if TEST
            internal Vector3 lastPlace; internal uint lastMoved;
#endif
        }

        static readonly List<WalkingGroup> groups = new List<WalkingGroup>(81);
        // Everyone who is walking together now (the leader too): they do not start a new group on the way.
        static readonly HashSet<uint> inGroup = new HashSet<uint>();
        internal static bool IsInGroup(uint o) => inGroup.Contains(o);
        internal static int Outings, Returns, WalkedToSchool, Joined, HouseholdMembersJoined, JoinedCar, LeftBehind;
        internal static int ActiveCount => groups.Count;
        internal static void Clear() { groups.Clear(); inGroup.Clear(); WalksNow = 0; Outings = Returns = WalkedToSchool = Joined = HouseholdMembersJoined = JoinedCar = LeftBehind = 0; }

        const float NearHome = 60f;

        // A pedestrian who has just got a route and sets off.
        internal static void SetsOff(uint leader, ref Citizen c, ref CitizenInstance p)
        {
            ushort destination = p.m_targetBuilding;
            if (inGroup.Contains(leader) || !Game.IsBuildingWorking(destination)) return;
            bool isSmallChild = Citizen.GetAgeGroup(c.Age) == Citizen.AgeGroup.Child, withAdult = false;
            Vector3 here = p.GetLastFramePosition();
            bool fromHome = Game.DistanceSq(here, Game.BM.m_buildings.m_buffer[c.m_homeBuilding].m_position) < NearHome * NearHome;
            if (destination == c.m_homeBuilding)
            {
                if (fromHome) return;
                bool fetchingChild = Children.IsFetchingChild(leader);
                if (Settings.FamiliesOn || fetchingChild) withAdult = Gather(leader, ref c, ref p, destination, GroupKind.Return, here, fetchingChild);
                Children.FinishFetching(leader);
            }
            else if (!fromHome) { }
            else if (DailyWalks.Take(leader, destination, out var period, out var companions))
                withAdult = GatherWalk(leader, ref p, destination, period, companions, here);
            else if (destination == c.m_workBuilding)
            {
                if (Settings.SchoolOn && isSmallChild && Game.ServiceOf(destination) == ItemClass.Service.Education)
                    withAdult = Gather(leader, ref c, ref p, destination, GroupKind.ToSchool, here);
            }
            else if ((Settings.FamiliesOn || (isSmallChild && Settings.ChildrenOn)) && destination == c.m_visitBuilding && IsFamilyPlace(Game.ServiceOf(destination)))
                withAdult = Gather(leader, ref c, ref p, destination, GroupKind.Outing, here);
            if (isSmallChild && !withAdult) Children.WentAlone(leader, ref c, ref p, fromHome, here);
        }

        static bool IsFamilyPlace(ItemClass.Service s) =>
            s == ItemClass.Service.Commercial || s == ItemClass.Service.Beautification || s == ItemClass.Service.Monument
            || s == ItemClass.Service.Museums || s == ItemClass.Service.VarsitySports;

        // Returns whether there is an adult in the group besides the leader.
        static bool Gather(uint leader, ref Citizen c, ref CitizenInstance p, ushort destination, GroupKind kind, Vector3 here, bool fetchingChild = false)
        {
            var cm = Game.CM;
            uint home = Game.HouseholdOf(leader, ref c);
            if (home == 0) return false;
            bool routeChecked = false, hasAdult = false;
            bool isSmallChild = Citizen.GetAgeGroup(c.Age) == Citizen.AgeGroup.Child;
            WalkingGroup g = null;
            for (int i = 0; i < 5; i++)
            {
                uint o = cm.m_units.m_buffer[home].GetCitizen(i);
                if (o == 0 || o == leader) continue;
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                if (k.m_homeBuilding != c.m_homeBuilding || inGroup.Contains(o)) continue;
                bool fromSchool = fetchingChild && Citizen.GetAgeGroup(k.Age) == Citizen.AgeGroup.Child && Game.IsFree(ref k, Citizen.Location.Work);
                if (!fromSchool && !Game.IsFree(ref k, kind == GroupKind.Return ? Citizen.Location.Visit : Citizen.Location.Home)) continue;
                ushort origin;
                if (fromSchool)
                {
                    origin = k.m_workBuilding;
                    if (origin == 0 || k.m_instance != 0 || Game.ServiceOf(origin) != ItemClass.Service.Education || Game.DistanceSq(here, Game.BM.m_buildings.m_buffer[origin].m_position) > 150f * 150f) continue;
                }
                else if (kind == GroupKind.Return)
                {
                    origin = k.m_visitBuilding;                     // only those who are at the same place go back together
                    if (origin == 0 || !IsFamilyPlace(Game.ServiceOf(origin)) || Game.DistanceSq(here, Game.BM.m_buildings.m_buffer[origin].m_position) > 150f * 150f) continue;
                    if (p.m_sourceBuilding != 0 && p.m_sourceBuilding != c.m_homeBuilding && p.m_sourceBuilding != origin) continue;
                }
                else
                {
                    if (k.m_instance != 0 || !RealTimeSupport.CanGoOut(o)) continue;
                    origin = c.m_homeBuilding;
                    if (kind == GroupKind.ToSchool)
                    {
                        var age = Citizen.GetAgeGroup(k.Age);
                        if (g != null || age == Citizen.AgeGroup.Child || age == Citizen.AgeGroup.Teen) continue;   // one adult is enough
                    }
                    else if (!(isSmallChild && !hasAdult && Game.IsAdult(ref k)) && Game.SM.m_randomizer.Int32(100u) >= Settings.FamilyChance) continue;   // with a child an adult always goes along
                }
                if (!routeChecked) { if (!CanShareRoute(ref p, destination)) return false; routeChecked = true; }
                if (kind == GroupKind.Outing)
                {
                    k.SetVisitplace(o, destination, 0u);
                    if (k.m_visitBuilding != destination) continue;       // no room left in the building
                }
                if (!Join(o, ref k, ref p, origin, destination, here, i))
                {
                    if (kind == GroupKind.Outing) k.SetVisitplace(o, 0, 0u);
                    continue;
                }
                if (kind == GroupKind.Outing) BuyAlsoFor(home, destination);
                if (kind == GroupKind.Return && !fromSchool) k.SetVisitplace(o, 0, 0u);
                                if (Game.IsAdult(ref k)) hasAdult = true;
                if (g == null) g = new WalkingGroup { leaderId = leader, destination = destination, kind = kind, since = Game.SM.m_currentFrameIndex };
                g.members.Add(o); inGroup.Add(o);
                if (Logic.Accompanies((int)kind, isSmallChild, Game.IsAdult(ref k))) ModApi.Add(o, leader);
                if (fromSchool) { Children.PickedUp(o); g.fromSchool++; (g.pupils ?? (g.pupils = new List<uint>(2))).Add(o); }
                else if (kind != GroupKind.ToSchool) HouseholdMembersJoined++;
                Joined++;
            }
            if (g == null) return false;
            groups.Add(g); inGroup.Add(leader);
            if (kind == GroupKind.Outing) Outings++; else if (kind == GroupKind.ToSchool) WalkedToSchool++; else if (g.fromSchool < g.members.Count) Returns++;
            return hasAdult;
        }

        // An adult goes alone to fetch a child; turns back at the school in StepGroup.
        internal static void FetchChild(uint child, uint adult, ushort school)
        {
            var g = new WalkingGroup { leaderId = child, destination = school, kind = GroupKind.FetchChild, since = Game.SM.m_currentFrameIndex };
            g.members.Add(adult);
            groups.Add(g);
        }

        internal static void AddTourist(uint leader, uint o, ushort destination)
        {
            WalkingGroup g = groups.Count == 0 ? null : groups[groups.Count - 1];
            if (g == null || g.leaderId != leader || g.kind != GroupKind.Tourists || g.destination != destination)
            {
                g = new WalkingGroup { leaderId = leader, destination = destination, kind = GroupKind.Tourists, since = Game.SM.m_currentFrameIndex };
                groups.Add(g); inGroup.Add(leader);
            }
            g.members.Add(o); inGroup.Add(o);
        }

        // A shop sells 100 goods to everyone who enters (CommercialBuildingAI.VisitorEnter), so the same amount goes to the household:
        // the family needs to go shopping less often and the city's goods still add up.
        static void BuyAlsoFor(uint home, ushort destination)
        {
            if (Game.ServiceOf(destination) != ItemClass.Service.Commercial) return;
            ref CitizenUnit u = ref Game.CM.m_units.m_buffer[home];
            u.m_goods = (ushort)Mathf.Min(60000, u.m_goods + 100);
        }

        // A route suits a group if it leads right to the destination (with TM:PE parking the first route ends at the car;
        // the family then gets in in JoinParkedCar) and does not go by bicycle, because everyone would need their own.
        internal static bool CanShareRoute(ref CitizenInstance p, ushort destination)
        {
            var pm = Game.PM.m_pathUnits.m_buffer;
            var seg = Game.NM.m_segments.m_buffer;
            uint u = p.m_path;
            int guard = 0;
            ushort last = 0;
            while (u != 0 && guard++ < 2000)
            {
                int n = pm[u].m_positionCount;
                for (int i = 0; i < n; i++)
                {
                    if (!pm[u].GetPosition(i, out var position) || position.m_segment == 0) continue;
                    var info = seg[position.m_segment].Info;
                    if ((object)info == null || info.m_lanes == null || position.m_lane >= info.m_lanes.Length) return false;
                    if (info.m_lanes[position.m_lane].m_vehicleType == VehicleInfo.VehicleType.Bicycle) return false;
                    last = position.m_segment;
                }
                u = pm[u].m_nextPathUnit;
            }
            return last != 0 && Game.DistanceSq(seg[last].m_middlePosition, Game.BM.m_buildings.m_buffer[destination].m_position) < 250f * 250f;
        }

        internal static bool Join(uint o, ref Citizen k, ref CitizenInstance leader, ushort origin, ushort destination, Vector3 here, int place)
        {
            var cm = Game.CM;
            ushort id = k.m_instance;
            uint route = leader.m_path;
            if (!Game.PM.AddPathReference(route)) return false;
            if (id == 0)
            {
                if (!Game.CreateCitizen(o, origin, destination, out id)) { Game.PM.ReleasePath(route); return false; }
            }
            else
            {
                // Already hanging around at the place (for example in a park): the same instance sets off for home.
                ref CitizenInstance st = ref cm.m_instances.m_buffer[id];
                if (!Game.Exists(ref st) || (st.m_flags & (CitizenInstance.Flags.TargetIsNode | CitizenInstance.Flags.WaitingPath)) != 0) { Game.PM.ReleasePath(route); return false; }
                Game.ReleaseRoute(ref st);
                Game.SetDestination(id, ref st, destination);
                k.CurrentLocation = Citizen.Location.Moving;
            }
            ref CitizenInstance p = ref cm.m_instances.m_buffer[id];
            const CitizenInstance.Flags shared = CitizenInstance.Flags.CannotUseTaxi | CitizenInstance.Flags.CannotUseTransport | CitizenInstance.Flags.OnPath
                | CitizenInstance.Flags.Underground | CitizenInstance.Flags.InsideBuilding | CitizenInstance.Flags.Transition;
            p.m_flags = (p.m_flags & ~shared) | (leader.m_flags & shared);
            p.m_path = route;
            p.m_pathPositionIndex = leader.m_pathPositionIndex;
            p.m_lastPathOffset = leader.m_lastPathOffset;
            p.m_waitCounter = 0;
            if ((p.m_flags & CitizenInstance.Flags.Character) == 0)
            {
                float angle = place * 2.1f;                       // next to the leader, not at the same point
                Game.PlaceAt(ref p, here + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.2f);
                p.m_targetPos = leader.m_targetPos;
                p.Spawn(id);
            }
            return true;
        }

        // Every group once per 16 frames: getting into the shared car, stragglers, a parent going back from the school.
        internal static void Step(uint frame)
        {
            int i = 0;
            while (i < groups.Count)
            {
                var g = groups[i];
                if (((g.leaderId ^ frame) & 15) != 0 || (StepGroup(g) && frame - g.since < 60000u)) { i++; continue; }
                foreach (uint o in g.members) { inGroup.Remove(o); ModApi.Remove(o); }
                if (g.kind != GroupKind.FetchChild) inGroup.Remove(g.leaderId);
                if (g.kind == GroupKind.Exercise || g.kind == GroupKind.Walk) WalksNow--;
                groups[i] = groups[groups.Count - 1];
                groups.RemoveAt(groups.Count - 1);
            }
        }

        static void Leave(WalkingGroup g, int i) { inGroup.Remove(g.members[i]); ModApi.Remove(g.members[i]); g.members.RemoveAt(i); }

        static bool StepGroup(WalkingGroup g)
        {
            var cm = Game.CM;
            ushort vehicle = cm.m_citizens.m_buffer[g.leaderId].m_vehicle;
            bool isDriving = vehicle != 0 && Game.IsDriverOf(g.leaderId, vehicle);
            bool stopped = isDriving && (Game.VM.m_vehicles.m_buffer[vehicle].m_flags & Vehicle.Flags.Stopped) != 0;
            for (int i = g.members.Count - 1; i >= 0; i--)
            {
                uint o = g.members[i];
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                ushort id = k.m_instance;
                if (id == 0 || k.CurrentLocation != Citizen.Location.Moving) { Leave(g, i); continue; }
                ref CitizenInstance p = ref cm.m_instances.m_buffer[id];
                if (!Game.Exists(ref p) || p.m_targetBuilding != g.destination || (p.m_flags & CitizenInstance.Flags.TargetIsNode) != 0) { Leave(g, i); continue; }
                if (k.m_vehicle != 0 || (p.m_flags & CitizenInstance.Flags.WaitingPath) != 0) continue;
                Vector3 here = p.GetLastFramePosition();
                if ((g.kind == GroupKind.ToSchool || g.kind == GroupKind.FetchChild) && Game.DistanceSq(here, Game.BuildingPoint(g.destination)) < 30f * 30f)
                {
                    // A parent at the school turns back. (Otherwise the game would treat them as "at home" at the school and they would vanish at the entrance.)
                    Game.SetDestination(id, ref p, k.m_homeBuilding);
                    Game.WalkingRoute(id, ref p);
                    Leave(g, i);
                    continue;
                }
                if (!isDriving || g.kind == GroupKind.FetchChild) continue;
                if (stopped && Game.DistanceSq(here, Game.VM.m_vehicles.m_buffer[vehicle].GetLastFramePosition()) < 40f * 40f && Game.GetIn(o, vehicle)) { JoinedCar++; continue; }
                // The car left without them: they go on by foot or public transport, not in a second car.
                LeftBehind++;
                if (g.kind == GroupKind.Tourists)
                {
                    Game.ReleaseRoute(ref p); p.Info.m_citizenAI.SetTarget(id, ref p, g.destination);    // a tourist may take their own car, for example to leave the city
                    if (ChildTourists.IsChildTourist(ref k)) ChildTourists.Check(id, ref p, ref k);   // but not a child
                }
                else Game.WalkingRoute(id, ref p);
                Leave(g, i);
            }
            if (!isDriving && g.kind != GroupKind.FetchChild) { KeepTogether(g); StoreSteps(g); } else g.stepFrames = 0;
            return g.members.Count > 0;
        }

        const float CloseEnough = 4f, TooFar = 70f;
        const int MaxWaits = 400;

        // Everyone walks at their own pace, so the group would drift apart. Whoever is ahead pauses for a moment, using the flag the game uses
        // for getting up from a bench (RequireSlowStart: stands until m_waitCounter reaches 8). Limited, so that nobody gets stuck.
        static void KeepTogether(WalkingGroup g)
        {
            if (g.waitCount >= MaxWaits) return;
            var cm = Game.CM;
            ushort l = cm.m_citizens.m_buffer[g.leaderId].m_instance;
            if (l == 0 || !WalksOnPavement(g.leaderId, ref cm.m_instances.m_buffer[l])) return;
            ref CitizenInstance a = ref cm.m_instances.m_buffer[l];
            Vector3 leaderPosition = a.GetLastFramePosition(), leaderVelocity = a.GetLastFrameData().m_velocity;
            bool stopped = false;
            for (int i = 0; i < g.members.Count; i++)
            {
                ushort n = cm.m_citizens.m_buffer[g.members[i]].m_instance;
                if (n == 0) continue;
                ref CitizenInstance b = ref cm.m_instances.m_buffer[n];
                if (!WalksOnPavement(g.members[i], ref b)) continue;
                Vector3 otherPosition = b.GetLastFramePosition();
                float d = Game.DistanceSq(leaderPosition, otherPosition);
                if (d < CloseEnough * CloseEnough || d > TooFar * TooFar) continue;
                Vector3 toOther = otherPosition - leaderPosition;
                if (Vector3.Dot(toOther, leaderVelocity) < 0f) stopped = true;                                            // somebody is behind the leader
                else if (!stopped && Vector3.Dot(toOther, b.GetLastFrameData().m_velocity) > 0f) { Pause(ref b); g.waitCount++; }
            }
            if (stopped) { Pause(ref a); g.waitCount++; }
        }

        // A pedestrian on the pavement; an odd path index is a passage between segments (for example a crossing), nobody stops there.
        static bool WalksOnPavement(uint o, ref CitizenInstance p) => (p.m_pathPositionIndex & 1) == 0 && IsWalking(o, ref p);

        static bool IsWalking(uint o, ref CitizenInstance p) =>
            Game.CM.m_citizens.m_buffer[o].m_vehicle == 0 && p.m_path != 0
            && (p.m_flags & (CitizenInstance.Flags.Character | CitizenInstance.Flags.OnPath)) == (CitizenInstance.Flags.Character | CitizenInstance.Flags.OnPath)
            && (p.m_flags & (CitizenInstance.Flags.WaitingTransport | CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.EnteringVehicle | CitizenInstance.Flags.TryingSpawnVehicle
                           | CitizenInstance.Flags.WaitingPath | CitizenInstance.Flags.RidingBicycle | CitizenInstance.Flags.AtTarget | CitizenInstance.Flags.Panicking | CitizenInstance.Flags.Blown)) == 0;

        static void Pause(ref CitizenInstance p)
        {
            p.m_flags |= CitizenInstance.Flags.RequireSlowStart;
            p.m_waitCounter = 7;                                  // one step of a citizen (16 frames)
        }

        // The leader is already at the car in front of the house and the family is inside (TM:PE parking): they get in before it leaves.
        internal static void JoinParkedCar(uint leader, ref Citizen c, ushort destination, ushort vehicle)
        {
            if (!Settings.FamiliesOn || destination == c.m_homeBuilding || destination == c.m_workBuilding || destination != c.m_visitBuilding || !IsFamilyPlace(Game.ServiceOf(destination))) return;
            foreach (var g in groups) if (g.leaderId == leader) return;
            var cm = Game.CM;
            uint home = Game.HouseholdOf(leader, ref c);
            if (home == 0) return;
            bool anyone = false;
            for (int i = 0; i < 5; i++)
            {
                uint o = cm.m_units.m_buffer[home].GetCitizen(i);
                if (o == 0 || o == leader) continue;
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                if (k.m_instance != 0 || !Game.IsFree(ref k, Citizen.Location.Home) || !RealTimeSupport.CanGoOut(o) || !SharedRides.CarIsWaitingAt(c.m_homeBuilding, vehicle)
                    || Game.SM.m_randomizer.Int32(100u) >= Settings.FamilyChance) continue;
                k.SetVisitplace(o, destination, 0u);
                if (k.m_visitBuilding != destination) continue;
                if (!SharedRides.GetInAtBuilding(o, c.m_homeBuilding, destination, vehicle)) { k.SetVisitplace(o, 0, 0u); continue; }
                BuyAlsoFor(home, destination);
                Joined++; HouseholdMembersJoined++; JoinedCar++; anyone = true;
            }
            if (anyone) Outings++;
        }

        // For other mods (ModApi): who walks whom to school or home, who waits, who exercises or is on a walk.
        internal static void ReportActivities()
        {
            var people = Game.CM.m_citizens.m_buffer;
            foreach (var g in groups)
            {
                if (g.members.Count == 0) continue;
                uint first = g.members[0];
                switch (g.kind)
                {
                    case GroupKind.ToSchool:                         // the child leads, the adult comes along
                        ModApi.Report(first, ModApi.TakingChildToSchool, g.leaderId);
                        ModApi.Report(g.leaderId, ModApi.BeingTakenToSchool, first);
                        break;
                    case GroupKind.FetchChild:                        // the "leader" is the child waiting at school
                        ModApi.Report(first, ModApi.GoingToPickUpChild, g.leaderId);
                        if (Game.IsFree(ref people[g.leaderId], Citizen.Location.Work)) ModApi.Report(g.leaderId, ModApi.WaitingToBePickedUp, first);
                        break;
                    case GroupKind.Return:
                        if (g.pupils == null) break;
                        foreach (uint o in g.pupils)
                        {
                            if (!g.members.Contains(o)) continue;
                            ModApi.Report(g.leaderId, ModApi.TakingChildHome, o);
                            ModApi.Report(o, ModApi.BeingTakenHome, g.leaderId);
                        }
                        break;
                    case GroupKind.Exercise:
                    case GroupKind.Walk:
                        int activity = g.kind == GroupKind.Exercise ? ModApi.MorningExercise : ModApi.EveningWalk;
                        ModApi.Report(g.leaderId, activity, first);
                        foreach (uint o in g.members) ModApi.Report(o, activity, g.leaderId);
                        break;
                }
            }
        }

        // How many are on the way now, for the statistics window.
        internal static void Count(out int outings, out int returns, out int householdMembers, out int toSchool, out int fetchingChild, out int withChild, out int trips, out int tourists)
        {
            outings = returns = householdMembers = toSchool = fetchingChild = withChild = trips = tourists = 0;
            foreach (var g in groups)
            {
                int n = g.members.Count;
                switch (g.kind)
                {
                    case GroupKind.Outing: outings++; householdMembers += n; break;
                    case GroupKind.ToSchool: toSchool++; break;
                    case GroupKind.FetchChild: fetchingChild++; break;
                    case GroupKind.Tourists: trips++; tourists += n; break;
                    case GroupKind.Exercise: case GroupKind.Walk: break;   // CountWalks
                    default:
                        int d = Mathf.Min(g.fromSchool, n);
                        withChild += d; householdMembers += n - d;
                        if (d < n) returns++;
                        break;
                }
            }
        }

        internal static void CountWalks(out int exerciseGroups, out int walkGroups)
        {
            exerciseGroups = walkGroups = 0;
            foreach (var g in groups) if (g.kind == GroupKind.Exercise) exerciseGroups++; else if (g.kind == GroupKind.Walk) walkGroups++;
        }

        // View for the statistics window ("Show group"): who walks with whom. Simulation thread, once a second while the window is open.
        internal static void CollectView(List<GroupView> l, int max, GroupFilter filter, long followed)
        {
            foreach (var g in groups)
            {
                int n = g.members.Count;
                if (n == 0) continue;
                bool fetchesKid = g.kind == GroupKind.Return && g.fromSchool > 0;
                uint first = g.kind == GroupKind.FetchChild ? g.members[0] : g.leaderId;
                if (!Logic.KeepInView(Logic.Matches(filter, (int)g.kind, false, fetchesKid), Logic.Key((int)g.kind, first), followed, l.Count, max)) continue;
                GroupView w;
                if (g.kind == GroupKind.FetchChild)
                    // The leader here is the child waiting at school; the camera follows the adult.
                    w = new GroupView { members = new[] { g.members[0], g.leaderId }, role = new[] { GroupView.Leads, GroupView.AtSchool } };
                else
                {
                    w = new GroupView { members = new uint[n + 1], role = new byte[n + 1] };
                    w.members[0] = g.leaderId; w.role[0] = GroupView.Leads;
                    for (int i = 0; i < n; i++) { w.members[i + 1] = g.members[i]; w.role[i + 1] = GroupView.Walks; }
                }
                w.kind = (int)g.kind;
                w.fetchesKid = fetchesKid;
                l.Add(w);
            }
        }

#if TEST
        // What the groups are waiting for and how far apart the people are, to tell a pause from being stuck.
        internal static string Diagnose()
        {
            var cm = Game.CM; uint now = Game.SM.m_currentFrameIndex;
            int[,] n = new int[2, 8]; int notMoving = 0; string stuck = ""; int waits = 0, old = 0, nextToLeader = 0, apart = 0;
            foreach (var g in groups)
            {
                ushort li = cm.m_citizens.m_buffer[g.leaderId].m_instance;
                if (li != 0)
                {
                    Vector3 m = cm.m_instances.m_buffer[li].GetLastFramePosition();
                    if (Game.DistanceSq(m, g.lastPlace) > 25f || cm.m_citizens.m_buffer[g.leaderId].m_vehicle != 0
                        || (cm.m_instances.m_buffer[li].m_flags & CitizenInstance.Flags.WaitingTransport) != 0) { g.lastPlace = m; g.lastMoved = now; }
                    else if (now - g.lastMoved > 1500u)
                    {
                        notMoving++;
                        if (stuck.Length < 900) stuck += " " + g.kind + "@" + (int)m.x + "," + (int)m.z + " waits " + g.waitCount + " " + (cm.m_instances.m_buffer[li].m_flags & ~CitizenInstance.Flags.CustomColor);
                    }
                }
                bool st = now - g.since > 12000u; if (st) old++; waits += g.waitCount;
                for (int i = -1; i < g.members.Count; i++)
                {
                    uint o = i < 0 ? g.leaderId : g.members[i];
                    ref Citizen c = ref cm.m_citizens.m_buffer[o]; ushort id = c.m_instance;
                    int w = i < 0 ? 0 : 1, s;
                    var f = id == 0 ? 0 : cm.m_instances.m_buffer[id].m_flags;
                    if (id == 0) s = 0;
                    else if (c.m_vehicle != 0) s = 1;
                    else if ((f & CitizenInstance.Flags.WaitingTransport) != 0) s = 2;
                    else if ((f & CitizenInstance.Flags.WaitingTaxi) != 0) s = 3;
                    else if ((f & CitizenInstance.Flags.TryingSpawnVehicle) != 0) s = 4;
                    else if ((f & CitizenInstance.Flags.WaitingPath) != 0) s = 5;
                    else if (c.CurrentLocation != Citizen.Location.Moving) s = 6;
                    else s = 7;
                    n[w, s]++;
                    if (i >= 0 && s == 7 && li != 0 && cm.m_citizens.m_buffer[g.leaderId].m_vehicle == 0)
                        if (Game.DistanceSq(cm.m_instances.m_buffer[id].GetLastFramePosition(), cm.m_instances.m_buffer[li].GetLastFramePosition()) < 400f) nextToLeader++; else apart++;
                }
            }
            string[] stateNames = { "at destination", "in a vehicle", "at a stop", "taxi", "looking for a car", "waiting for a route", "in place", "walking" };
            string t = "diagnosis: groups " + groups.Count + ", older than 12000 frames " + old + "; side by side " + nextToLeader + ", apart " + apart + ", pauses for the others " + waits;
            for (int w = 0; w < 2; w++) { t += w == 0 ? "; leaders:" : "; companions:"; for (int s = 0; s < 8; s++) if (n[w, s] != 0) t += " " + stateNames[s] + " " + n[w, s]; }
            return t + "; not moving " + notMoving + ":" + stuck;
        }

        // Place of the n-th group of the given kind that is walking together.
        internal static bool FindPlace(string kind, int index, out Vector3 m)
        {
            m = Vector3.zero; var cm = Game.CM;
            foreach (var g in groups)
            {
                if (g.kind.ToString() != kind || g.members.Count < (g.kind == GroupKind.Outing || g.kind == GroupKind.Tourists ? 2 : 1)) continue;
                ushort a = cm.m_citizens.m_buffer[g.leaderId].m_instance, b = cm.m_citizens.m_buffer[g.members[0]].m_instance;
                if (g.kind == GroupKind.FetchChild) a = b;
                if (a == 0 || b == 0) continue;
                ref CitizenInstance p = ref cm.m_instances.m_buffer[a]; ref CitizenInstance q = ref cm.m_instances.m_buffer[b];
                if ((p.m_flags & q.m_flags & CitizenInstance.Flags.Character) == 0 || (p.m_flags & (CitizenInstance.Flags.Underground | CitizenInstance.Flags.WaitingTransport)) != 0) continue;
                if (Game.DistanceSq(p.GetLastFramePosition(), q.GetLastFramePosition()) > 36f || p.GetLastFrameData().m_velocity.magnitude < 0.3f) continue;
                if (index-- > 0) continue;
                m = p.GetLastFramePosition(); return true;
            }
            return false;
        }

        internal static string Describe()
        {
            string t = "groups:";
            for (int i = 0; i < groups.Count && i < 25; i++)
            {
                ushort id = Game.CM.m_citizens.m_buffer[groups[i].leaderId].m_instance;
                Vector3 m = id == 0 ? Vector3.zero : Game.CM.m_instances.m_buffer[id].GetLastFramePosition();
                t += " " + groups[i].kind + "x" + (groups[i].members.Count + 1) + "@" + (int)m.x + "," + (int)m.z;
            }
            return t;
        }
#endif
    }
}
