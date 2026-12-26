using System;
using System.Collections.Generic;

namespace BetterTogether
{
    // Exit code ≠ 0 on failure. Last line: "TESTS OK: n/n".
    internal static class Program
    {
        static int total, failed;
        static void Check(bool ok, string what) { total++; if (!ok) { failed++; Console.WriteLine("FAILED: " + what); } }

        static int Main()
        {
            // Times of day
            Check(Logic.PeriodAt(5.99f) == WalkPeriod.None, "5:59: nothing yet");
            Check(Logic.PeriodAt(6f) == WalkPeriod.Morning, "6:00: exercise");
            Check(Logic.PeriodAt(8.49f) == WalkPeriod.Morning, "8:29: exercise");
            Check(Logic.PeriodAt(8.5f) == WalkPeriod.None, "8:30: over");
            Check(Logic.PeriodAt(12f) == WalkPeriod.None, "noon: nothing");
            Check(Logic.PeriodAt(18f) == WalkPeriod.Evening, "18:00: walk");
            Check(Logic.PeriodAt(20.99f) == WalkPeriod.Evening, "20:59: walk");
            Check(Logic.PeriodAt(21f) == WalkPeriod.None, "21:00: over");
            Check(Logic.PeriodAt(0f) == WalkPeriod.None, "midnight: nothing");
            Check(Logic.PeriodAt(24f + 7f) == WalkPeriod.Morning, "31 h = 7:00: the day wraps around");
            Check(Logic.PeriodAt(-5f) == WalkPeriod.Evening, "-5 h = 19:00");
            Check(Logic.PeriodAt(float.NaN) == WalkPeriod.None, "NaN: nothing");
            Check(Logic.PeriodAt(float.PositiveInfinity) == WalkPeriod.None, "infinity: nothing");

            // Limit of groups
            Check(Logic.MaxWalkGroups(0) == 0, "empty city: 0");
            Check(Logic.MaxWalkGroups(-3) == 0, "negative number: 0");
            Check(Logic.MaxWalkGroups(50) == 4, "small city: at least 4");
            Check(Logic.MaxWalkGroups(10000) == 25, "10 000: 25");
            Check(Logic.MaxWalkGroups(1000000) == 80, "a million: at most 80");
            Check(Logic.MaxWalkGroups(int.MaxValue) == 80, "int.Max: 80");

            // Keys of groups
            long a = Logic.Key(Logic.GroupOuting, 5), b = Logic.Key(Logic.GroupCommute, 5), c = Logic.Key(Logic.GroupOuting, uint.MaxValue);
            Check(a != b, "same leader in different kinds: different keys");
            Check(c > 0 && c != a, "a large citizen id does not break the key");
            Check(Logic.Key(0, 0) != -1, "no key equals \"nothing selected\" (-1)");

            // Next / current group
            var k = new List<long> { 10, 20, 30 };
            Check(Logic.NextIndex(null, -1) == -1 && Logic.CurrentIndex(null, -1) == -1, "no list");
            Check(Logic.NextIndex(new List<long>(), 10) == -1 && Logic.CurrentIndex(new List<long>(), 10) == -1, "empty list");
            Check(Logic.NextIndex(k, -1) == 0, "nothing selected: the first");
            Check(Logic.NextIndex(k, 10) == 1, "after the first: the second");
            Check(Logic.NextIndex(k, 30) == 0, "after the last: from the start");
            Check(Logic.NextIndex(k, 99) == 0, "the selected one is gone: the first");
            Check(Logic.CurrentIndex(k, 20) == 1, "show: the same one if it is there");
            Check(Logic.CurrentIndex(k, 99) == 0, "show: gone, so the first");
            Check(Logic.NextIndex(new List<long> { 7 }, 7) == 0, "one group: stays the same");
            // The list changes between clicks: the selected one has moved to another place.
            Check(Logic.NextIndex(new List<long> { 5, 30, 10 }, 30) == 2, "after reshuffling: the one after the selected");
            // Going through the whole list with "Next" visits every group once.
            var list = new List<long> { 1, 2, 3, 4, 5 }; var visited = new HashSet<long>(); long w = -1;
            for (int i = 0; i < list.Count; i++) { w = list[Logic.NextIndex(list, w)]; visited.Add(w); }
            Check(visited.Count == list.Count, "a full round over all groups");

            // Group filter of the statistics window: the player picks what "Show group" looks for.
            int[] kinds = { Logic.GroupOuting, Logic.GroupReturn, Logic.GroupToSchool, Logic.GroupFetchChild, Logic.GroupTourists, Logic.GroupExercise, Logic.GroupWalk, Logic.GroupCommute };
            foreach (int kind in kinds) Check(Logic.Matches(GroupFilter.All, kind, false, false), "filter All takes kind " + kind);
            var oneKind = new[] { (GroupFilter.FamilyOut, Logic.GroupOuting), (GroupFilter.GoingHome, Logic.GroupReturn), (GroupFilter.SchoolDropOff, Logic.GroupToSchool),
                (GroupFilter.SchoolPickup, Logic.GroupFetchChild), (GroupFilter.Tourists, Logic.GroupTourists), (GroupFilter.Exercise, Logic.GroupExercise),
                (GroupFilter.Walk, Logic.GroupWalk), (GroupFilter.CarShare, Logic.GroupCommute) };
            foreach (var (filter, wanted) in oneKind)
                foreach (int kind in kinds) Check(Logic.Matches(filter, kind, false, false) == (kind == wanted), "filter " + filter + " vs kind " + kind);
            Check(oneKind.Length + 1 == Enum.GetValues(typeof(GroupFilter)).Length, "every filter is covered");
            Check(Logic.Matches(GroupFilter.SchoolDropOff, Logic.GroupCommute, true, false), "car taking a kid to school is a drop-off");
            Check(!Logic.Matches(GroupFilter.SchoolPickup, Logic.GroupCommute, true, false), "a drop-off is not a pickup");
            Check(Logic.Matches(GroupFilter.SchoolPickup, Logic.GroupCommute, false, true), "car going to fetch a kid is a pickup");
            Check(Logic.Matches(GroupFilter.SchoolPickup, Logic.GroupReturn, false, true), "walking home with a kid from school is a pickup");
            Check(!Logic.Matches(GroupFilter.SchoolDropOff, Logic.GroupReturn, false, true), "a pickup is not a drop-off");
            Check(Logic.Matches(GroupFilter.CarShare, Logic.GroupCommute, true, true), "a school run by car is still car sharing");

            // The list built on the simulation thread is capped: the filter applies before the cap, and the followed group stays.
            Check(Logic.KeepInView(true, 5, -1, 0, 300), "matching group goes in");
            Check(!Logic.KeepInView(false, 5, -1, 0, 300), "other kinds do not use up the cap");
            Check(!Logic.KeepInView(true, 5, -1, 300, 300), "cap reached");
            Check(Logic.KeepInView(true, 5, 5, 300, 300), "followed group stays beyond the cap (not reported as arrived)");
            Check(Logic.KeepInView(false, 5, 5, 0, 300), "followed group stays even when it no longer matches");

            // API for other mods: is this adult only going along with a child?
            Check(Logic.Accompanies(Logic.GroupOuting, true, true), "adult with a child on the way out");
            Check(Logic.Accompanies(Logic.GroupReturn, true, true), "adult going home with a child who started the way back");
            Check(Logic.Accompanies(Logic.GroupToSchool, true, true), "adult walking a child to school");
            Check(!Logic.Accompanies(Logic.GroupOuting, false, true), "adult started the trip: going on their own account");
            Check(!Logic.Accompanies(Logic.GroupOuting, true, false), "a sibling child or teen does not accompany");
            foreach (int kind in new[] { Logic.GroupFetchChild, Logic.GroupTourists, Logic.GroupExercise, Logic.GroupWalk, Logic.GroupCommute })
                Check(!Logic.Accompanies(kind, true, true), "no accompanying in group kind " + kind);

            ModApi.Clear();
            uint child;
            Check(ModApi.GetApiVersion() == 2, "API version 2");
            Check(!ModApi.TryGetAccompaniedChild(7, out child) && child == 0, "unknown citizen: false, child 0");
            ModApi.Add(7, 3);
            Check(ModApi.TryGetAccompaniedChild(7, out child) && child == 3, "adult 7 accompanies child 3");
            Check(!ModApi.TryGetAccompaniedChild(3, out child), "the child itself is not an accompanying adult");
            ModApi.Add(7, 4);
            Check(ModApi.TryGetAccompaniedChild(7, out child) && child == 4, "a new trip replaces the old one");
            ModApi.Remove(7);
            Check(!ModApi.TryGetAccompaniedChild(7, out child) && child == 0, "gone after the adult leaves the group");
            ModApi.Add(8, 3); ModApi.Clear();
            Check(!ModApi.TryGetAccompaniedChild(8, out child), "empty after the city is unloaded");

            // Other mods call it through reflection, by these names.
            var type = typeof(Logic).Assembly.GetType("BetterTogether.ModApi");
            Check(type != null && type.IsPublic, "public type BetterTogether.ModApi");
            var method = type.GetMethod("TryGetAccompaniedChild");
            ModApi.Add(9, 5);
            var args = new object[] { 9u, 0u };
            Check(method != null && method.IsStatic && (bool)method.Invoke(null, args) && (uint)args[1] == 5u, "reflection call returns the child");
            ModApi.Clear();

            // API version 2: what somebody is doing and with whom.
            int act; uint other;
            Check(!ModApi.TryGetActivity(7, out act, out other) && act == 0 && other == 0, "no activity: false, 0, 0");
            ModApi.Report(7, ModApi.GoingToPickUpChild, 3); ModApi.Report(3, ModApi.WaitingToBePickedUp, 7);
            Check(!ModApi.TryGetActivity(7, out act, out other), "nothing is visible before Publish");
            ModApi.Publish();
            Check(ModApi.TryGetActivity(7, out act, out other) && act == 3 && other == 3, "adult 7 is going to pick up child 3");
            Check(ModApi.TryGetActivity(3, out act, out other) && act == 4 && other == 7, "child 3 is waiting for adult 7");
            ModApi.Report(7, ModApi.TakingChildHome, 3); ModApi.Report(7, ModApi.EveningWalk, 9); ModApi.Publish();
            Check(ModApi.TryGetActivity(7, out act, out other) && act == 5 && other == 3, "the first report of a round stays");
            Check(!ModApi.TryGetActivity(3, out act, out other) && act == 0 && other == 0, "gone when not reported in the next round");
            ModApi.Publish();
            Check(!ModApi.TryGetActivity(7, out act, out other), "an empty round clears everything (old entries do not come back)");
            ModApi.Report(8, ModApi.MorningExercise, 1); ModApi.Publish(); ModApi.Report(9, ModApi.EveningWalk, 1); ModApi.Clear();
            Check(!ModApi.TryGetActivity(8, out act, out other), "activities empty after the city is unloaded");
            ModApi.Publish();
            Check(!ModApi.TryGetActivity(9, out act, out other), "a half-made round does not survive unloading");
            ModApi.Report(9, ModApi.WaitingForRide, 5); ModApi.Publish();
            var args2 = new object[] { 9u, 0, 0u };
            Check((bool)type.GetMethod("TryGetActivity").Invoke(null, args2) && (int)args2[1] == 8 && (uint)args2[2] == 5u, "reflection call returns the activity");
            ModApi.Clear();

            // Other mods keep these numbers in their own code, so they must never change.
            string numbers = "";
            foreach (var f in type.GetFields()) if (f.IsLiteral && f.Name != "ApiVersion") numbers += f.Name + "=" + f.GetRawConstantValue() + " ";
            Check(numbers == "TakingChildToSchool=1 BeingTakenToSchool=2 GoingToPickUpChild=3 WaitingToBePickedUp=4 TakingChildHome=5 BeingTakenHome=6 PickingUpPassenger=7 WaitingForRide=8 DrivingPassenger=9 RidingAsPassenger=10 MorningExercise=11 EveningWalk=12 ", "activity numbers are fixed: " + numbers);

            // Car sharing: driver and passenger texts at every stage.
            void Car(bool toSchool, bool fromSchool, bool coming, bool waiting, int d, int p, string what)
            {
                Logic.CarActivity(toSchool, fromSchool, coming, waiting, out int driver, out int passenger);
                Check(driver == d && passenger == p, "car: " + what);
            }
            Car(true, false, false, false, 1, 2, "taking a child to school");
            Car(false, true, true, false, 3, 4, "child still in school, parent driving there");
            Car(false, true, false, true, 3, 4, "child at the kerb");
            Car(false, true, false, false, 5, 6, "child in the car");
            Car(false, false, true, false, 7, 0, "co-worker has not left yet");
            Car(false, false, false, true, 7, 8, "co-worker waiting outside");
            Car(false, false, false, false, 9, 10, "co-worker in the car");
            int waits = Logic.DriverPriority(false, false, true), pupilAboard = Logic.DriverPriority(true, false, false), later = Logic.DriverPriority(false, true, false), aboard = Logic.DriverPriority(false, false, false);
            Check(waits > pupilAboard && pupilAboard > later && later > aboard && aboard > 0, "driver text: waiting, child, next one, in the car");

            // Many threads at once must not break the list.
            System.Threading.Tasks.Parallel.Invoke(
                () => { for (int i = 0; i < 20000; i++) { ModApi.Report((uint)(i % 50 + 1), 1, 1); if (i % 60 == 0) ModApi.Publish(); } },
                () => { for (int i = 0; i < 200000; i++) ModApi.TryGetActivity((uint)(i % 50), out _, out _); },
                () => { for (int i = 0; i < 200000; i++) ModApi.TryGetActivity((uint)(i % 50), out _, out _); });
            System.Threading.Tasks.Parallel.For(0, 20000, i => { ModApi.Add((uint)(i % 50), 1); ModApi.TryGetAccompaniedChild((uint)(i % 7), out _); if (i % 3 == 0) ModApi.Remove((uint)(i % 50)); });
            ModApi.Clear();
            Check(true, "parallel use");

            // Child tourists must not drive. Who gets a walking route: (child, tourist, arriving/passing through, in a vehicle,
            // has a target building, target is a node, trip starts or ends at an outside connection).
            Check(Logic.NeedsWalk(true, true, false, false, true, false, false), "child tourist going to a building");
            Check(!Logic.NeedsWalk(false, true, false, false, true, false, false), "adult tourist keeps the car");
            Check(!Logic.NeedsWalk(true, false, false, false, true, false, false), "residents are the game's business");
            Check(!Logic.NeedsWalk(true, true, true, false, true, false, false), "arriving or pass-through: untouched");
            Check(!Logic.NeedsWalk(true, true, false, true, true, false, false), "already in a vehicle: untouched");
            Check(!Logic.NeedsWalk(true, true, false, false, false, false, false), "no target: untouched");
            Check(!Logic.NeedsWalk(true, true, false, false, true, true, false), "node target (stop, pedestrian zone): untouched");
            Check(!Logic.NeedsWalk(true, true, false, false, true, false, true), "highway or other outside connection: the game's route stays");

            // When to look for one: (waiting for a path, this very path already handled, this trip already handled, ready path uses a car).
            Check(Logic.AskForWalk(true, false, false, false), "new path being computed: ask before the game uses it");
            Check(!Logic.AskForWalk(true, true, false, false), "our own walking path waiting for the game: no loop");
            Check(Logic.AskForWalk(true, false, true, false), "the game asked again for the same trip: ask again");
            Check(Logic.AskForWalk(false, false, false, true), "car route computed before we saw it: still ask");
            Check(!Logic.AskForWalk(false, false, false, false), "walking already: leave it");
            Check(!Logic.AskForWalk(false, false, true, true), "no walking route for this trip: ask only once");

            // The walking route is computed on the side and only replaces the game's route when it succeeded, so nobody despawns.
            Check(Logic.Probe(false, false, true, false, 0) == ProbeStep.Wait, "still computing");
            Check(Logic.Probe(true, false, true, false, 10) == ProbeStep.Swap, "walking route found");
            Check(Logic.Probe(false, true, true, false, 10) == ProbeStep.Drop, "no walking route: the game's route stays");
            Check(Logic.Probe(true, false, false, false, 10) == ProbeStep.Drop, "plans changed meanwhile");
            Check(Logic.Probe(true, false, true, true, 10) == ProbeStep.Drop, "already driving");
            Check(Logic.Probe(false, false, true, false, Logic.ProbeTimeout + 1) == ProbeStep.Drop, "give up after a while");

            // Tourist groups share the leader's route: a child must not be put on a route with a car.
            Check(!Logic.MayShareRoute(true, true), "child on a car route would take its own car");
            Check(Logic.MayShareRoute(true, false), "child on a walking route");
            Check(Logic.MayShareRoute(false, true), "adult on a car route");

            Console.WriteLine((failed == 0 ? "TESTS OK: " : "TESTS FAILED: ") + (total - failed) + "/" + total);
            return failed == 0 ? 0 : 1;
        }
    }
}
