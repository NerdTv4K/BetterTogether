using System.Collections.Generic;

namespace BetterTogether
{
    // Logic without the game (no Unity or Assembly-CSharp): also compiled into the offline tests.
    internal enum WalkPeriod { None, Morning, Evening }

    // What "Show group" looks for in the statistics window, in button order.
    internal enum GroupFilter { All, FamilyOut, GoingHome, SchoolDropOff, SchoolPickup, Tourists, Exercise, Walk, CarShare }

    internal enum ProbeStep { Wait, Swap, Drop }

    internal static class Logic
    {
        // Daily walks: exercise in the morning, a walk in the evening. Hours of the game clock (0–24).
        internal const float MorningFrom = 6f, MorningTo = 8.5f, EveningFrom = 18f, EveningTo = 21f;

        internal static WalkPeriod PeriodAt(float hour)
        {
            if (float.IsNaN(hour) || float.IsInfinity(hour)) return WalkPeriod.None;
            hour %= 24f;
            if (hour < 0f) hour += 24f;
            if (hour >= MorningFrom && hour < MorningTo) return WalkPeriod.Morning;
            if (hour >= EveningFrom && hour < EveningTo) return WalkPeriod.Evening;
            return WalkPeriod.None;
        }

        // How many walking groups at a time: few in a small city, with an upper limit so that work and shops do not lose people.
        internal static int MaxWalkGroups(int population)
        {
            if (population <= 0) return 0;
            int n = population / 400;
            return n < 4 ? 4 : n > 80 ? 80 : n;
        }

        // Kinds of groups in the view (same order as Families.GroupKind, then commuting).
        internal const int GroupOuting = 0, GroupReturn = 1, GroupToSchool = 2, GroupFetchChild = 3, GroupTourists = 4, GroupExercise = 5, GroupWalk = 6, GroupCommute = 7;

        internal static long Key(int kind, uint leaderId) => ((long)kind << 32) | leaderId;

        // "Next group": index of the group after the selected one (by key, because the list changes every second). Nothing selected
        // or it is gone → the first one. Empty list → −1.
        internal static int NextIndex(IList<long> keys, long selected)
        {
            if (keys == null || keys.Count == 0) return -1;
            int i = keys.IndexOf(selected);
            return i < 0 ? 0 : (i + 1) % keys.Count;
        }

        // "Show group": the same one if it is still on the way, otherwise the first.
        internal static int CurrentIndex(IList<long> keys, long selected)
        {
            if (keys == null || keys.Count == 0) return -1;
            int i = keys.IndexOf(selected);
            return i < 0 ? 0 : i;
        }

        // kind = Gr*. The two school flags cover school runs that are not walking groups: a car with a kid on board,
        // and the walk home after the adult has collected the kid.
        internal static bool Matches(GroupFilter filter, int kind, bool takingKidToSchool, bool fetchingKidFromSchool)
        {
            switch (filter)
            {
                case GroupFilter.FamilyOut: return kind == GroupOuting;
                case GroupFilter.GoingHome: return kind == GroupReturn;
                case GroupFilter.SchoolDropOff: return kind == GroupToSchool || takingKidToSchool;
                case GroupFilter.SchoolPickup: return kind == GroupFetchChild || fetchingKidFromSchool;
                case GroupFilter.Tourists: return kind == GroupTourists;
                case GroupFilter.Exercise: return kind == GroupExercise;
                case GroupFilter.Walk: return kind == GroupWalk;
                case GroupFilter.CarShare: return kind == GroupCommute;
                default: return true;
            }
        }

        // For ModApi: what the driver and one passenger are doing. "coming" = the passenger has not left the building yet.
        internal static void CarActivity(bool toSchool, bool fromSchool, bool coming, bool waiting, out int driver, out int passenger)
        {
            if (toSchool) { driver = ModApi.TakingChildToSchool; passenger = ModApi.BeingTakenToSchool; }
            else if (fromSchool)
            {
                driver = coming || waiting ? ModApi.GoingToPickUpChild : ModApi.TakingChildHome;
                passenger = coming || waiting ? ModApi.WaitingToBePickedUp : ModApi.BeingTakenHome;
            }
            else
            {
                driver = coming || waiting ? ModApi.PickingUpPassenger : ModApi.DrivingPassenger;
                passenger = coming ? 0 : waiting ? ModApi.WaitingForRide : ModApi.RidingAsPassenger;   // still at home or work: nothing to say yet
            }
        }

        // For ModApi: a driver has up to three passengers but one text. Somebody waiting outside first, then children, then who is next.
        internal static int DriverPriority(bool pupil, bool coming, bool waiting) => waiting ? 4 : pupil ? 3 : coming ? 2 : 1;

        // For ModApi: a young child started the trip and this member is an adult, so the adult is only coming along.
        internal static bool Accompanies(int kind, bool leaderIsChild, bool memberIsAdult) =>
            leaderIsChild && memberIsAdult && (kind == GroupOuting || kind == GroupReturn || kind == GroupToSchool);

        // Child tourists (ChildTourists). Only an ordinary trip between two places inside the city gets a walking route.
        internal static bool NeedsWalk(bool child, bool tourist, bool passing, bool inVehicle, bool hasTarget, bool targetIsNode, bool outsideConnection) =>
            child && tourist && !passing && !inVehicle && hasTarget && !targetIsNode && !outsideConnection;

        // A route still being computed is asked about once per route; a finished one only if it uses a car and this trip is new.
        internal static bool AskForWalk(bool waitingForPath, bool samePath, bool sameTrip, bool pathUsesCar) =>
            waitingForPath ? !samePath : pathUsesCar && !sameTrip;

        internal const uint ProbeTimeout = 2048u;    // simulation frames

        internal static ProbeStep Probe(bool ready, bool failed, bool sameTrip, bool inVehicle, uint age)
        {
            if (failed || !sameTrip || inVehicle || age > ProbeTimeout) return ProbeStep.Drop;
            return ready ? ProbeStep.Swap : ProbeStep.Wait;
        }

        // Tourists walk on their leader's route; a child on a route with a car would take a car of its own.
        internal static bool MayShareRoute(bool child, bool routeUsesCar) => !(child && routeUsesCar);

        // Whether a group goes into the window's list. The filter applies before the cap, so rare kinds are not crowded out,
        // and the followed group always stays (otherwise the window would report it as arrived).
        internal static bool KeepInView(bool matches, long key, long followed, int count, int limit) => key == followed || (matches && count < limit);
    }
}
