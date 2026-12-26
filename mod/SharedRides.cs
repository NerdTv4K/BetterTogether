using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether
{
    // Shared rides. The driver takes THEIR OWN route (nothing is computed again) and we only pick up and drop off people whose
    // home, work or school is on that route. Works like a taxi (TaxiAI): the passenger waits at the kerb, the car
    // stops (Vehicle.Stopped), the passenger gets in (EnteringVehicle), and PassengerCarAI.CanLeave itself waits until they are in.
    internal static class SharedRides
    {
        enum RideState { NotYetOut, Waiting, GettingIn, Riding, Stopping }

        sealed class Passenger
        {
            internal uint citizen;
            internal ushort origin, headingTo;
            internal bool staysToEnd;            // gets out together with the driver
            internal bool toSchool, fromSchool;   // a kid on a school run by car
            internal Vector3 point, stopPoint;  // the kerb, and the place on the lane where the car stops (to pick them up or drop them off)
            internal float closest = float.MaxValue;
            internal RideState state;
            internal uint since;
        }

        sealed class Ride
        {
            internal uint driver;
            internal ushort vehicle, destination;
            internal uint since;
            internal bool pickedUp;             // somebody has really got in
            internal readonly List<Passenger> passengers = new List<Passenger>(3);
        }

        struct RouteSection { internal int index; internal uint lane; }

        static readonly List<Ride> rides = new List<Ride>(71);
        // Who came to work in somebody else's car: on the way back the game would conjure up a car for them.
        static readonly HashSet<uint> cameWithoutCar = new HashSet<uint>();
        // Segment of the driver's route → order and lane. One buffer, because everything happens on the simulation thread.
        static readonly Dictionary<uint, RouteSection> route = new Dictionary<uint, RouteSection>();

        internal static int DriversSeen, DriversWithPassengers, CoworkersFound, Children, PickedUpCount, DroppedOff, Missed;
        // For the statistics window: people who really got in.
        internal static int DriversWithRiders, DrivenToWork, DrivenHome, ChildrenDrivenToSchool, ChildrenDrivenFromSchool;
        internal static int ActiveCount => rides.Count;
        internal static void Clear()
        {
            rides.Clear(); cameWithoutCar.Clear();
            DriversWithRiders = DrivenToWork = DrivenHome = ChildrenDrivenToSchool = ChildrenDrivenFromSchool = 0;
            DriversSeen = DriversWithPassengers = CoworkersFound = Children = PickedUpCount = DroppedOff = Missed = 0;
        }

        const int MaxPassengers = 3, MaxStops = 2;
        const float WorkRange = 120f, ComeOutAt = 300f, NearSchool = 200f;

        internal static bool CameWithoutCar(uint o) => cameWithoutCar.Contains(o);
        internal static void ReturnedHome(uint o) => cameWithoutCar.Remove(o);

        // The driver has just got in (the car is still standing): home → work or work → home.
        internal static void DriverSetsOff(uint driver, ref Citizen c, ref CitizenInstance p, ushort vehicle)
        {
            ushort destination = p.m_targetBuilding, home = c.m_homeBuilding, work = c.m_workBuilding;
            if (work == 0 || home == 0 || (c.m_flags & Citizen.Flags.Student) != 0) return;
            bool toWork = destination == work && p.m_sourceBuilding == home;
            if (!toWork && !(destination == home && p.m_sourceBuilding == work)) return;
            DriversSeen++;
            if (!CollectRoute(ref Game.VM.m_vehicles.m_buffer[vehicle])) return;
            var k = new Ride { driver = driver, vehicle = vehicle, destination = destination, since = Game.SM.m_currentFrameIndex };
            int stops = 0;
            if (Settings.SchoolOn) FindChildren(k, ref c, toWork, ref stops);
            if (Settings.CommutingOn) FindCoworkers(k, work, toWork, ref stops);
            if (k.passengers.Count == 0) return;
            DriversWithPassengers++;
            rides.Add(k);
        }

        static bool CollectRoute(ref Vehicle v)
        {
            route.Clear();
            var pm = Game.PM.m_pathUnits.m_buffer;
            var seg = Game.NM.m_segments.m_buffer;
            uint u = v.m_path;
            int i = v.m_pathPositionIndex == 255 ? 0 : v.m_pathPositionIndex >> 1, index = 0, guard = 0;
            while (u != 0 && guard++ < 2000)
            {
                int n = pm[u].m_positionCount;
                for (; i < n; i++)
                {
                    if (!pm[u].GetPosition(i, out var position) || position.m_segment == 0) return route.Count > 3;
                    var info = seg[position.m_segment].Info;
                    if ((object)info == null || info.m_lanes == null || position.m_lane >= info.m_lanes.Length) return route.Count > 3;
                    if ((info.m_lanes[position.m_lane].m_laneType & (NetInfo.LaneType.Vehicle | NetInfo.LaneType.TransportVehicle)) == 0) return route.Count > 3;   // on foot from here on
                    index++;
                    uint key = position.m_segment;
                    if (!route.ContainsKey(key)) route[key] = new RouteSection { index = index, lane = PathManager.GetLaneID(position) };
                }
                u = pm[u].m_nextPathUnit; i = 0;
            }
            return route.Count > 3;
        }

        // Whether the building is on the route in a way that lets the car stop there safely.
        static bool ByRoute(ushort building, out Vector3 kerb, out Vector3 stopPoint)
        {
            kerb = stopPoint = default(Vector3);
            if (building == 0) return false;
            ushort s = Game.BM.m_buildings.m_buffer[building].m_accessSegment;
            if (s == 0 || !route.TryGetValue(s, out var section)) return false;
            kerb = Game.BuildingPoint(building);
            // A wide street and a house on the other side: nobody will run across it to the car.
            return CanStop(s, section, kerb, out stopPoint) && Game.DistanceSq(kerb, stopPoint) < 13f * 13f;
        }

        // Whether the car can stop on this segment at the place closest to the point: no highway, no traffic jam, no junction.
        static bool CanStop(ushort s, RouteSection section, Vector3 point, out Vector3 stopPoint)
        {
            stopPoint = default(Vector3);
            if (section.index < 3 || section.lane == 0) return false;
            ref NetSegment seg = ref Game.NM.m_segments.m_buffer[s];
            var info = seg.Info;
            if (!info.m_hasPedestrianLanes || seg.m_trafficDensity > 70) return false;
            var ai = info.m_netAI as RoadBaseAI;
            if (ai == null || ai.m_highwayRules) return false;
            ref NetLane lane = ref Game.NM.m_lanes.m_buffer[section.lane];
            lane.GetClosestPosition(point, out stopPoint, out float laneOffset);
            float length = lane.m_length;
            return length >= 40f && laneOffset * length >= 14f && (1f - laneOffset) * length >= 14f;
        }

        // A school is rarely right on the way to work: the parent drops the child off at the point of the route closest to it.
        static bool NearRoute(ushort school, out Vector3 point, out Vector3 stopPoint)
        {
            if (ByRoute(school, out point, out stopPoint)) return true;
            point = Game.BuildingPoint(school);
            float closest = NearSchool * NearSchool;
            bool found = false;
            foreach (var o in route)
            {
                if (Game.DistanceSq(Game.NM.m_segments.m_buffer[o.Key].m_middlePosition, point) > (NearSchool + 150f) * (NearSchool + 150f)) continue;
                if (!CanStop((ushort)o.Key, o.Value, point, out var m)) continue;
                float d = Game.DistanceSq(m, point);
                if (d < closest) { closest = d; stopPoint = m; found = true; }
            }
            return found;
        }

        static void FindChildren(Ride k, ref Citizen c, bool toWork, ref int stops)
        {
            var cm = Game.CM;
            uint home = Game.HouseholdOf(k.driver, ref c);
            if (home == 0) return;
            for (int i = 0; i < 5 && k.passengers.Count < MaxPassengers; i++)
            {
                uint o = cm.m_units.m_buffer[home].GetCitizen(i);
                if (o == 0 || o == k.driver) continue;
                ref Citizen d = ref cm.m_citizens.m_buffer[o];
                var age = Citizen.GetAgeGroup(d.Age);
                if (age != Citizen.AgeGroup.Child && age != Citizen.AgeGroup.Teen) continue;
                ushort school = d.m_workBuilding;
                if (school == 0 || d.m_instance != 0 || Game.ServiceOf(school) != ItemClass.Service.Education) continue;
                if (!Game.IsFree(ref d, toWork ? Citizen.Location.Home : Citizen.Location.Work) || IsTaken(o) || !RealTimeSupport.IsSchoolTime(o, toWork)) continue;
                // In the morning near the school is enough. After school the child waits at its door, so the school has to be on the route.
                Vector3 kerb, stopPoint;
                if (toWork ? !NearRoute(school, out kerb, out stopPoint) : !ByRoute(school, out kerb, out stopPoint)) continue;
                bool sameStop = IsSameStop(k, stopPoint);
                if (!sameStop && stops >= MaxStops) continue;
                var p = new Passenger { citizen = o, point = kerb, stopPoint = stopPoint };
                if (toWork)
                {
                    if (!GetInAtBuilding(o, d.m_homeBuilding, school, k.vehicle)) continue;
                    p.origin = d.m_homeBuilding; p.headingTo = school; p.toSchool = true; p.state = RideState.Riding; ChildrenDrivenToSchool++; MarkPickedUp(k);
                }
                else { p.origin = school; p.headingTo = d.m_homeBuilding; p.fromSchool = true; p.staysToEnd = true; }
                if (!sameStop) stops++;
                k.passengers.Add(p);
                Children++;
            }
        }

        static void MarkPickedUp(Ride k) { if (!k.pickedUp) { k.pickedUp = true; DriversWithRiders++; } }

        // How many are riding and waiting at the moment, for the statistics window.
        // View for the statistics window ("Show group"): the driver and the passengers. NotYetOut = still at home/work, waiting for the signal.
        internal static void CollectView(List<GroupView> l, int max, GroupFilter filter, long followed)
        {
            foreach (var k in rides)
            {
                int n = k.passengers.Count;
                if (n == 0) continue;
                bool takesKid = false, fetchesKid = false;
                foreach (var p in k.passengers) { takesKid |= p.toSchool; fetchesKid |= p.fromSchool; }
                if (!Logic.KeepInView(Logic.Matches(filter, Logic.GroupCommute, takesKid, fetchesKid), Logic.Key(Logic.GroupCommute, k.driver), followed, l.Count, max)) continue;
                var w = new GroupView { kind = Logic.GroupCommute, members = new uint[n + 1], role = new byte[n + 1], takesKid = takesKid, fetchesKid = fetchesKid };
                w.members[0] = k.driver; w.role[0] = GroupView.Driver;
                for (int i = 0; i < n; i++)
                {
                    var p = k.passengers[i];
                    w.members[i + 1] = p.citizen;
                    w.role[i + 1] = p.state == RideState.GettingIn ? GroupView.GettingIn : p.state == RideState.Riding || p.state == RideState.Stopping ? GroupView.InCar : GroupView.Waiting;
                }
                l.Add(w);
            }
        }

        internal static void Count(out int drivers, out int toWork, out int fromWork, out int waitingCount, out int toSchool, out int fromSchool)
        {
            drivers = toWork = fromWork = waitingCount = toSchool = fromSchool = 0;
            var citizens = Game.CM.m_citizens.m_buffer;
            foreach (var k in rides)
            {
                bool anyone = false;
                foreach (var p in k.passengers)
                {
                    if (p.state == RideState.NotYetOut) continue;
                    if (p.state == RideState.Waiting || p.state == RideState.GettingIn) { waitingCount++; continue; }
                    anyone = true;
                    bool isPupil = Game.ServiceOf(citizens[p.citizen].m_workBuilding) == ItemClass.Service.Education && Citizen.GetAgeGroup(citizens[p.citizen].Age) <= Citizen.AgeGroup.Teen;
                    bool goingHome = p.headingTo == citizens[p.citizen].m_homeBuilding;
                    if (isPupil) { if (goingHome) fromSchool++; else toSchool++; } else if (goingHome) fromWork++; else toWork++;
                }
                if (anyone) drivers++;
            }
        }

        // For other mods (ModApi): who is driving whom.
        internal static void ReportActivities()
        {
            var people = Game.CM.m_citizens.m_buffer;
            foreach (var k in rides)
            {
                int best = 0, bestActivity = 0;
                uint bestOther = 0;
                foreach (var p in k.passengers)
                {
                    bool coming = p.state == RideState.NotYetOut, waiting = p.state == RideState.Waiting || p.state == RideState.GettingIn, pupil = p.toSchool || p.fromSchool;
                    Logic.CarActivity(p.toSchool, p.fromSchool, coming, waiting, out int driver, out int passenger);
                    // A pupil who has already left on their own is not waiting for anybody.
                    if (coming && pupil && !Game.IsFree(ref people[p.citizen], Citizen.Location.Work)) passenger = 0;
                    if (passenger != 0) ModApi.Report(p.citizen, passenger, k.driver);
                    int priority = Logic.DriverPriority(pupil, coming, waiting);
                    if (priority > best) { best = priority; bestActivity = driver; bestOther = p.citizen; }
                }
                if (best != 0) ModApi.Report(k.driver, bestActivity, bestOther);
            }
        }

        static bool IsSameStop(Ride k, Vector3 m)
        {
            foreach (var p in k.passengers) if (Game.DistanceSq(p.stopPoint, m) < 64f) return true;
            return false;
        }

        // People from the same workplace or a building next to it who would have taken their own car anyway.
        static void FindCoworkers(Ride k, ushort work, bool toWork, ref int stops)
        {
            var bm = Game.BM;
            Vector3 workPosition = bm.m_buildings.m_buffer[work].m_position;
            AddFromWork(k, work, toWork, ref stops);
            if (!Settings.NeighboursOn) return;
            int res = (int)Mathf.Sqrt(bm.m_buildingGrid.Length);
            int x0 = GridCell(workPosition.x - WorkRange, res), x1 = GridCell(workPosition.x + WorkRange, res), z0 = GridCell(workPosition.z - WorkRange, res), z1 = GridCell(workPosition.z + WorkRange, res);
            int checkedCount = 0;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    ushort b = bm.m_buildingGrid[z * res + x];
                    int guard = 0;
                    while (b != 0 && guard++ < 65536)
                    {
                        if (k.passengers.Count >= MaxPassengers || checkedCount >= 40) return;
                        ref Building bb = ref bm.m_buildings.m_buffer[b];
                        if (b != work && bb.m_citizenUnits != 0 && Game.DistanceSq(bb.m_position, workPosition) < WorkRange * WorkRange)
                        {
                            var s = Game.ServiceOf(b);
                            if (s != ItemClass.Service.Residential && s != ItemClass.Service.Education) { checkedCount++; AddFromWork(k, b, toWork, ref stops); }
                        }
                        b = bb.m_nextGridBuilding;
                    }
                }
        }

        internal static int GridCell(float w, int res) => Mathf.Clamp((int)(w / 64f + res * 0.5f), 0, res - 1);

        static void AddFromWork(Ride k, ushort building, bool toWork, ref int stops)
        {
            var cm = Game.CM;
            uint u = Game.BM.m_buildings.m_buffer[building].m_citizenUnits;
            int guard = 0;
            while (u != 0 && guard++ < 4000)
            {
                if ((cm.m_units.m_buffer[u].m_flags & CitizenUnit.Flags.Work) != 0)
                    for (int i = 0; i < 5; i++)
                    {
                        if (k.passengers.Count >= MaxPassengers) return;
                        uint o = cm.m_units.m_buffer[u].GetCitizen(i);
                        if (o == 0 || o == k.driver) continue;
                        ref Citizen d = ref cm.m_citizens.m_buffer[o];
                        if (d.m_instance != 0 || d.m_workBuilding != building || (d.m_flags & Citizen.Flags.Student) != 0) continue;
                        if (!Game.IsFree(ref d, toWork ? Citizen.Location.Home : Citizen.Location.Work)) continue;
                        if (!toWork && d.m_parkedVehicle != 0) continue;              // their own car is parked at work, so they go back in it
                        if (!RealTimeSupport.SameShift(k.driver, o, toWork)) continue;
                        if (!Game.WouldDrive(o, ref d) || !Game.Agrees(o, Settings.CommutingChance)) continue;
                        if (!ByRoute(d.m_homeBuilding, out var kerb, out var stopPoint) || IsTaken(o)) continue;
                        bool sameStop = IsSameStop(k, stopPoint);
                        if (!sameStop && stops >= MaxStops) continue;
                        var p = new Passenger { citizen = o, point = kerb, stopPoint = stopPoint };
                        if (toWork) { p.origin = d.m_homeBuilding; p.headingTo = building; p.staysToEnd = true; }
                        else
                        {
                            if (!GetInAtBuilding(o, building, d.m_homeBuilding, k.vehicle)) continue;
                            p.origin = building; p.headingTo = d.m_homeBuilding; p.state = RideState.Riding; DrivenHome++; MarkPickedUp(k);
                            cameWithoutCar.Remove(o);
                        }
                        if (!sameStop) stops++;
                        k.passengers.Add(p);
                        CoworkersFound++;
                    }
                u = cm.m_units.m_buffer[u].m_nextUnit;
            }
        }

        static bool IsTaken(uint o)
        {
            foreach (var k in rides) foreach (var p in k.passengers) if (p.citizen == o) return true;
            return false;
        }

        internal static bool CarIsWaitingAt(ushort building, ushort vehicle)
        {
            ref Vehicle v = ref Game.VM.m_vehicles.m_buffer[vehicle];
            return (v.m_flags & Vehicle.Flags.Stopped) != 0 && Game.FreeSeats(vehicle) != 0
                && Game.DistanceSq(v.GetLastFramePosition(), Game.BuildingPoint(building)) < 40f * 40f;
        }

        // Leaves the building and goes straight to the car standing at the door.
        internal static bool GetInAtBuilding(uint o, ushort origin, ushort headingTo, ushort vehicle)
        {
            if (!CarIsWaitingAt(origin, vehicle) || !Game.CreateCitizen(o, origin, headingTo, out ushort id)) return false;
            ref CitizenInstance p = ref Game.CM.m_instances.m_buffer[id];
            p.Spawn(id);
            if (Game.GetIn(o, vehicle)) return true;
            Game.WalkingRoute(id, ref p);
            return false;
        }

        // Every ride once per 4 frames.
        internal static void Step(uint frame)
        {
            int i = 0;
            while (i < rides.Count)
            {
                var k = rides[i];
                if (((k.driver ^ frame) & 3) != 0 || StepRide(k, frame)) { i++; continue; }
                rides[i] = rides[rides.Count - 1];
                rides.RemoveAt(rides.Count - 1);
            }
        }

        static bool StepRide(Ride k, uint frame)
        {
            bool isDriving = Game.CM.m_citizens.m_buffer[k.driver].m_vehicle == k.vehicle && Game.IsDriverOf(k.driver, k.vehicle) && frame - k.since < 60000u;
            if (!isDriving)
            {
                foreach (var p in k.passengers) AfterRide(p, k);
                return false;
            }
            ref Vehicle v = ref Game.VM.m_vehicles.m_buffer[k.vehicle];
            Vector3 carPosition = v.GetLastFramePosition();
            float speed = v.GetLastFrameVelocity().magnitude;
            float braking = Mathf.Max(0.05f, v.Info.m_braking);
            float stoppingDistance = 0.5f * speed * (speed / braking + 1f) + speed + 2f;   // braking distance + one step of the car
            for (int i = k.passengers.Count - 1; i >= 0; i--)
                if (!StepPassenger(k, k.passengers[i], ref v, carPosition, speed, stoppingDistance, frame)) k.passengers.RemoveAt(i);
            return k.passengers.Count > 0;
        }

        static bool StepPassenger(Ride k, Passenger p, ref Vehicle v, Vector3 carPosition, float speed, float stoppingDistance, uint frame)
        {
            var cm = Game.CM;
            ref Citizen c = ref cm.m_citizens.m_buffer[p.citizen];
            ushort id = c.m_instance;
            float d = Mathf.Sqrt(Game.DistanceSq(carPosition, p.stopPoint));
            if (d < p.closest) p.closest = d;
            bool passed = p.closest < 60f && d > p.closest + 25f;

            if (p.state == RideState.NotYetOut)
            {
                if (passed) return false;
                if (d > ComeOutAt) return true;
                // Comes out only now: does not stand in the street for long, and until this moment could still change plans.
                var where = p.headingTo == c.m_homeBuilding ? Citizen.Location.Work : Citizen.Location.Home;
                if (id != 0 || !Game.IsFree(ref c, where) || Game.FreeSeats(k.vehicle) == 0 || !Game.IsBuildingWorking(p.headingTo)) return false;
                if (!Game.CreateCitizen(p.citizen, p.origin, p.headingTo, out id)) return false;
                ref CitizenInstance n = ref cm.m_instances.m_buffer[id];
                n.Spawn(id);
                c.SetVehicle(p.citizen, k.vehicle, 0u);
                if (c.m_vehicle != k.vehicle) { Game.WalkingRoute(id, ref n); return false; }
                // Waits as for a taxi; already has a seat in the car, so the game does not call a taxi for them (HumanAI.SimulationStep).
                n.m_flags |= CitizenInstance.Flags.WaitingTaxi;
                n.m_targetPos = new Vector4(p.point.x, p.point.y, p.point.z, 1f);
                p.state = RideState.Waiting; p.since = frame;
                return true;
            }

            if (id == 0 || c.m_vehicle != k.vehicle) return false;      // disappeared, or the game itself let them out
            ref CitizenInstance x = ref cm.m_instances.m_buffer[id];
            if (x.m_targetBuilding != p.headingTo)                       // the game changed their plans
            {
                if (p.state == RideState.Waiting) { c.SetVehicle(p.citizen, 0, 0u); Game.WalkingRoute(id, ref x); }
                return false;
            }
            switch (p.state)
            {
                case RideState.Waiting:
                    bool inPlace = (x.m_flags & CitizenInstance.Flags.Character) != 0 && Game.DistanceSq(x.GetLastFramePosition(), p.point) < 64f;
                    if (d <= stoppingDistance && inPlace)
                    {
                        v.m_flags |= Vehicle.Flags.Stopped;
                        v.m_waitCounter = 0;
                        Game.GetIn(p.citizen, k.vehicle);
                        p.state = RideState.GettingIn; p.since = frame;
                        return true;
                    }
                    if (!passed && frame - p.since < 6000u) return true;
                    GoOnAlone(p.citizen, p.headingTo);
                    return false;

                case RideState.GettingIn:
                    if ((x.m_flags & CitizenInstance.Flags.EnteringVehicle) == 0)
                    {
                        PickedUpCount++; MarkPickedUp(k);
                        if (p.headingTo == c.m_workBuilding) { cameWithoutCar.Add(p.citizen); DrivenToWork++; } else ChildrenDrivenFromSchool++;   // after work adults get in at the building, so only a child comes back this way
                        p.state = RideState.Riding;
                        return true;
                    }
                    if (frame - p.since < 900u) return true;
                    GoOnAlone(p.citizen, p.headingTo);                      // cannot get to the door; the car will not block the street
                    return false;

                case RideState.Riding:
                    if (p.staysToEnd || passed || d > stoppingDistance) return true;   // the place was passed: gets out with the driver and walks the rest
                    if ((x.m_flags & CitizenInstance.Flags.EnteringVehicle) != 0) return true;
                    v.m_flags |= Vehicle.Flags.Stopped;
                    v.m_waitCounter = 0;
                    p.state = RideState.Stopping; p.since = frame;
                    return true;

                default:                                             // Stopping
                    if (speed > 0.2f && frame - p.since < 300u) { v.m_flags |= Vehicle.Flags.Stopped; v.m_waitCounter = 0; return true; }
                    Game.DropOff(p.citizen, v.GetClosestDoorPosition(p.point, VehicleInfo.DoorType.Exit));
                    DroppedOff++;
                    return false;
            }
        }

        // The driver did not take them: they go their own way as in the plain game (SetTarget may give them their own car).
        static void GoOnAlone(uint citizen, ushort headingTo)
        {
            Missed++;
            ref Citizen c = ref Game.CM.m_citizens.m_buffer[citizen];
            ushort i = c.m_instance;
            c.SetVehicle(citizen, 0, 0u);
            if (i == 0) return;
            ref CitizenInstance x = ref Game.CM.m_instances.m_buffer[i];
            x.m_flags &= ~(CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.EnteringVehicle | CitizenInstance.Flags.BoredOfWaiting);
            x.m_waitCounter = 0;
            Vector3 here = x.GetLastFramePosition();
            x.m_targetPos = new Vector4(here.x, here.y, here.z, 1f);
            x.Info.m_citizenAI.SetTarget(i, ref x, headingTo);
        }

        // The driver has arrived or the car is gone.
        static void AfterRide(Passenger p, Ride k)
        {
            ref Citizen c = ref Game.CM.m_citizens.m_buffer[p.citizen];
            ushort i = c.m_instance;
            if (i == 0 || p.state == RideState.NotYetOut) return;
            ref CitizenInstance x = ref Game.CM.m_instances.m_buffer[i];
            if (!Game.Exists(ref x) || x.m_targetBuilding != p.headingTo) return;
            if ((x.m_flags & CitizenInstance.Flags.WaitingTaxi) != 0) { GoOnAlone(p.citizen, p.headingTo); return; }
            // The game gave them the rest of the driver's route (to the driver's building). If they are going elsewhere, they need their own.
            if (c.m_vehicle == 0 && p.headingTo != k.destination) Game.WalkingRoute(i, ref x);
        }

        // After loading: somebody may have been saved while waiting for the car (rides are not saved with the city).
        internal static void AfterLoad()
        {
            var cm = Game.CM;
            var b = cm.m_instances.m_buffer;
            for (int i = 1; i < b.Length; i++)
            {
                if (!Game.Exists(ref b[i]) || (b[i].m_flags & CitizenInstance.Flags.WaitingTaxi) == 0) continue;
                uint o = b[i].m_citizen;
                if (o == 0) continue;
                ushort vehicle = cm.m_citizens.m_buffer[o].m_vehicle;
                if (vehicle == 0 || !(Game.VM.m_vehicles.m_buffer[vehicle].Info?.m_vehicleAI is PassengerCarAI)) continue;
                GoOnAlone(o, b[i].m_targetBuilding);
            }
            Missed = 0;
        }

#if TEST
        internal static bool FindPlace(string state, int index, out Vector3 m)
        {
            m = Vector3.zero;
            foreach (var k in rides) foreach (var p in k.passengers)
                if (p.state.ToString() == state && index-- == 0) { m = state == "Waiting" ? p.point : Game.VM.m_vehicles.m_buffer[k.vehicle].GetLastFramePosition(); return true; }
            return false;
        }

        internal static string Describe()
        {
            string t = " rides:";
            for (int i = 0; i < rides.Count && i < 25; i++)
            {
                Vector3 m = Game.VM.m_vehicles.m_buffer[rides[i].vehicle].GetLastFramePosition();
                t += " car" + rides[i].vehicle + "@" + (int)m.x + "," + (int)m.z;
                foreach (var p in rides[i].passengers) t += "/" + p.state + "@" + (int)p.point.x + "," + (int)p.point.z;
            }
            return t;
        }
#endif
    }
}
