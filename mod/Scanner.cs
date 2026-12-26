using System;
using System.Diagnostics;
using ICities;
using Debug = UnityEngine.Debug;

namespace BetterTogether
{
    // Scans the citizens bit by bit: each one every 16 frames. Catches people who are just leaving or have got into a car.
    public sealed class Scanner : ThreadingExtensionBase
    {
        static uint[] seen = new uint[0];        // signature of the last handled trip of each citizen instance
        const uint WaitingForRoute = 2u;                       // waits for a route and has already been checked
        static volatile bool ready;
        static bool broken;
        static long ticks, frames, longest;
        static readonly Stopwatch stopwatch = new Stopwatch();

        internal static void AfterLoad()
        {
            seen = new uint[Game.CM.m_instances.m_buffer.Length];
            ClearAll();
            RealTimeSupport.Detect();
            ticks = frames = longest = 0;
            broken = !Game.Prepare();
            if (broken) { Debug.LogError("[Better Together] CitizenAI.StartPathFind is missing, the mod is inactive"); return; }
            Statistics.Start();
            Game.SM.AddAction(() =>
            {
                try { SharedRides.AfterLoad(); ready = true; }
                catch (Exception e) { broken = true; Debug.LogError("[Better Together] " + e); }
            });
        }

        internal static void Stop() { ready = false; Statistics.Stop(); ClearAll(); }

        static void ClearAll() { Families.Clear(); SharedRides.Clear(); Children.Clear(); Shopping.Clear(); Tourists.Clear(); DailyWalks.Clear(); ModApi.Clear(); ChildTourists.Clear(); }

        public override void OnAfterSimulationFrame()
        {
            if (!ready || broken) return;
            stopwatch.Reset(); stopwatch.Start();
            try
            {
                uint frame = Game.SM.m_currentFrameIndex;
                SharedRides.Step(frame); Stage(0);
                ChildTourists.Step(frame); Families.Step(frame); Families.Formation(frame); DailyWalks.Step(frame);
                if ((frame & 15) == 0) { SharedRides.ReportActivities(); Families.ReportActivities(); ModApi.Publish(); }
                Stage(1);
                ScanCitizens(frame); Stage(2);
            }
            catch (Exception e) { broken = true; ModApi.Clear(); Debug.LogError("[Better Together] error, the mod is off until the game is restarted: " + e); }
            stopwatch.Stop();
            ticks += stopwatch.ElapsedTicks; frames++;
            if (stopwatch.ElapsedTicks > longest) longest = stopwatch.ElapsedTicks;
        }

        // How much time each part takes (test build only): rides, groups, scan, and within it outings, shopping and looking for passengers.
        internal static readonly long[] PartTicks = new long[6], PartPeak = new long[6];
        internal static void ResetTimings() { ticks = frames = longest = 0; Array.Clear(PartTicks, 0, 6); Array.Clear(PartPeak, 0, 6); }
        static long start;
        [Conditional("TEST")] static void Stage(int n) { long t = stopwatch.ElapsedTicks, d = t - (n == 0 ? 0 : start); start = t; PartTicks[n] += d; if (d > PartPeak[n]) PartPeak[n] = d; }
        static long enteredAt;
        [Conditional("TEST")] static void Enter() => enteredAt = stopwatch.ElapsedTicks;
        [Conditional("TEST")] static void Leave(int n) { long d = stopwatch.ElapsedTicks - enteredAt; PartTicks[n] += d; if (d > PartPeak[n]) PartPeak[n] = d; }
        internal static string Timings()
        {
            string[] n = { "rides", "groups", "scan in total", "- outings", "- shopping", "- passengers" };
            string t = "time/frame:";
            for (int i = 0; i < 6; i++) t += " " + n[i] + " " + (frames == 0 ? 0 : PartTicks[i] * 1e6 / Stopwatch.Frequency / frames).ToString("0") + " µs (max " + (PartPeak[i] * 1e3 / Stopwatch.Frequency).ToString("0.0") + " ms)";
            return t;
        }

        static void ScanCitizens(uint frame)
        {
            var cm = Game.CM;
            var b = cm.m_instances.m_buffer;
            if (seen.Length < b.Length) Array.Resize(ref seen, b.Length);
            var w = seen; var citizens = cm.m_citizens.m_buffer;   // local copies: a static field inside a loop is expensive in Mono
            const CitizenInstance.Flags excluded = CitizenInstance.Flags.Deleted | CitizenInstance.Flags.TargetIsNode | CitizenInstance.Flags.OnTour
                | CitizenInstance.Flags.HangAround | CitizenInstance.Flags.Blown | CitizenInstance.Flags.Floating;
            // A continuous piece of the array, not every sixteenth instance: memory is then read in order (before that, about 0.45 ms per frame).
            // The piece one frame BEFORE the game's step (CitizenManager goes the same way, by sixteenths of the array): after its step the route is
            // usually assigned already and it is too late to change the destination (shopping on the way).
            int chunk = (b.Length + 15) >> 4, first = (int)((frame + 1) & 15) * chunk, stop = Math.Min(b.Length, first + chunk);
            for (int i = first; i < stop; i++)
            {
                ref CitizenInstance p = ref b[i];
                if ((p.m_flags & CitizenInstance.Flags.Created) == 0) { if (w[i] != 0) w[i] = 0; continue; }
                if ((p.m_flags & excluded) != 0) continue;
                if (w[i] != 0)
                {
                    // Handled: a new trip is announced by a route being computed, getting into a car by the EnteringVehicle flag. The rest is checked less often,
                    // because reading the citizen is a jump to another place in memory every time.
                    if ((p.m_flags & CitizenInstance.Flags.WaitingPath) != 0) { if (w[i] == WaitingForRoute) continue; w[i] = 0; }
                    else if (w[i] == WaitingForRoute) w[i] = 0;
                    else if ((p.m_flags & CitizenInstance.Flags.EnteringVehicle) == 0 && (((frame >> 4) + (uint)i) & 7u) != 0) continue;
                }
                uint o = p.m_citizen;
                if (o == 0 || p.m_targetBuilding == 0) continue;
                ref Citizen c = ref citizens[o];
                bool isTourist = (c.m_flags & (Citizen.Flags.Tourist | Citizen.Flags.MovingIn | Citizen.Flags.Evacuating)) == Citizen.Flags.Tourist;
                // Before the tourist option below: a child must not drive whether or not tourists go in groups.
                if ((c.m_flags & Citizen.Flags.Tourist) != 0 && ChildTourists.IsChildTourist(ref c)) ChildTourists.Check((ushort)i, ref p, ref c);
                if (isTourist) { if (!Settings.TouristsOn || c.m_vehicle != 0) { w[i] = 1u; continue; } }
                else if (c.m_homeBuilding == 0 || (c.m_flags & (Citizen.Flags.Tourist | Citizen.Flags.DummyTraffic | Citizen.Flags.MovingIn | Citizen.Flags.Evacuating)) != 0) { w[i] = 1u; continue; }   // 1 = nothing for us, we will look again in a while
                uint vehicle = c.m_vehicle;
                // Another destination, another car or another origin = a new trip.
                uint signature = unchecked((((o * 31u + p.m_targetBuilding) * 31u + vehicle) * 31u + p.m_sourceBuilding) | 0x80000000u);
                if (w[i] == signature) continue;
                if (vehicle == 0)
                {
                    if ((p.m_flags & CitizenInstance.Flags.WaitingPath) != 0)
                    {
                        // Only once per trip: when a crowd leaves work at the same time (Real Time), they wait long for routes, and looking for a shop
                        // on every pass took 7 ms per frame.
                        w[i] = WaitingForRoute;
                        if (isTourist) continue;
                        bool fromWork = p.m_targetBuilding == c.m_homeBuilding && p.m_sourceBuilding == c.m_workBuilding && c.m_workBuilding != 0
                                   && (p.m_flags & CitizenInstance.Flags.Character) == 0;
                        if (fromWork && Settings.ShoppingOn)
                        {
                            Enter(); bool isShopping = Shopping.OnTheWayHome(o, ref c, ref p); Leave(4);
                            if (isShopping) continue;
                        }
                        // Going back after a shared ride: the game computes a route with a car that is not here.
                        if (SharedRides.CameWithoutCar(o) && p.m_sourceBuilding == c.m_workBuilding && c.m_parkedVehicle == 0 && (p.m_flags & CitizenInstance.Flags.Character) == 0)
                        {
                            SharedRides.ReturnedHome(o);
                            Game.WalkingRoute(c.m_instance, ref p);
                        }
                        continue;
                    }
                    if (p.m_path == 0 || (p.m_flags & CitizenInstance.Flags.Character) == 0
                        || (p.m_flags & (CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.WaitingTransport | CitizenInstance.Flags.EnteringVehicle)) != 0) continue;
                    w[i] = signature;
                    if (c.CurrentLocation != Citizen.Location.Moving) continue;
                    Enter();
                    if (!isTourist) Families.SetsOff(o, ref c, ref p);
                    else if (!Families.IsInGroup(o)) Tourists.SetsOff(o, ref c, ref p);
                    Leave(3);
                }
                else
                {
                    ref Vehicle v = ref Game.VM.m_vehicles.m_buffer[c.m_vehicle];
                    if ((v.m_flags & Vehicle.Flags.WaitingPath) != 0) continue;
                    w[i] = signature;
                    if ((v.m_flags & Vehicle.Flags.Stopped) == 0 || v.m_path == 0 || !Game.IsDriverOf(o, c.m_vehicle)) continue;
                    Enter();
                    SharedRides.DriverSetsOff(o, ref c, ref p, c.m_vehicle);
                    Leave(5);
                    Families.JoinParkedCar(o, ref c, p.m_targetBuilding, c.m_vehicle);
                }
            }
        }

        internal static string Report()
        {
            double us = frames == 0 ? 0 : ticks * 1e6 / Stopwatch.Frequency / frames;
            return "families: outings " + Families.Outings + ", returns " + Families.Returns + ", walked to school " + Families.WalkedToSchool + ", people joined " + Families.Joined
                 + ", of them into a car " + Families.JoinedCar + ", left behind " + Families.LeftBehind + ", now " + Families.ActiveCount
                 + " | children: kept home " + Children.KeptHome + ", turned back " + Children.TurnedBack + ", adults sent to fetch a child " + Children.AdultsSent + ", picked up on foot " + Children.FetchedOnFoot
                 + " | daily walks: exercise groups " + DailyWalks.ExerciseGroups + ", walks " + DailyWalks.WalkGroups + ", joined " + DailyWalks.Joined + ", no park " + DailyWalks.NoParkFound + ", now " + Families.WalksNow + " (+" + DailyWalks.PlanCount + " waiting for a route)"
                 + " | shopping after work " + Shopping.AfterWork + ", no shop " + Shopping.NoShopFound + " | tourists: trips " + Tourists.Trips + ", joined " + Tourists.Joined + ", children given a walking route " + ChildTourists.Rerouted + ", no walking route " + ChildTourists.NoWalkingRoute
                 + " | rides: drivers " + SharedRides.DriversSeen + ", with a passenger " + SharedRides.DriversWithPassengers + ", co-workers " + SharedRides.CoworkersFound
                 + ", children " + SharedRides.Children + ", picked up " + SharedRides.PickedUpCount + ", dropped off " + SharedRides.DroppedOff + ", missed " + SharedRides.Missed
                 + ", now " + SharedRides.ActiveCount + " | " + us.ToString("0") + " µs/frame, longest " + (longest * 1e3 / Stopwatch.Frequency).ToString("0.0") + " ms";
        }

        float sinceLog;
#if TEST
        int lastHour = -1;
#endif
        public override void OnUpdate(float realTimeDelta, float simulationTimeDelta)
        {
            Statistics.OnFrame();
#if TEST
            int hour = Game.SM.m_currentGameTime.Hour;
            if (ready && hour != lastHour) { lastHour = hour; Debug.Log("[Better Together] test: hour " + hour + ", driven to school " + SharedRides.ChildrenDrivenToSchool + ", from school/children in total " + SharedRides.Children + ", RT " + RealTimeSupport.IsPresent + ", busy " + RealTimeSupport.BusyCount + ", different shift " + RealTimeSupport.DifferentShift + ", same shift " + RealTimeSupport.SameShiftCount + ", outside school hours " + RealTimeSupport.OutsideSchoolHours); }
#endif
            if (!ready || (sinceLog += realTimeDelta) < 60f) return;
            sinceLog = 0f;
            Debug.Log("[Better Together] " + Report());
        }
    }
}
