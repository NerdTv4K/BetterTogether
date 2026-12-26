using System.Collections.Generic;

namespace BetterTogether
{
    /// <summary>
    /// Public API of Better Together for other mods. No game types, so it can be called through reflection.
    /// Find the type by its full name "BetterTogether.ModApi" among the loaded assemblies (do not rely on the DLL name).
    /// </summary>
    /// <remarks>
    /// <code>
    /// Type api = null;
    /// foreach (var plugin in PluginManager.instance.GetPluginsInfo())
    ///     if (plugin.isEnabled)
    ///         foreach (var assembly in plugin.GetAssemblies())
    ///             api = assembly.GetType("BetterTogether.ModApi", false) ?? api;
    /// if (api == null) return;   // Better Together is missing, disabled or older than 1.0.5
    /// var args = new object[] { citizenId, 0u };
    /// bool accompanying = (bool)api.GetMethod("TryGetAccompaniedChild").Invoke(null, args);
    /// uint childId = (uint)args[1];
    /// </code>
    /// Thread safety: every member may be called from any thread (a short lock, no game data is read).
    /// Lifetime: the answer is true only while the two travel together. It starts when the child sets off and the adult joins,
    /// and ends when the adult arrives, leaves the group (new plans, the child left in a car) or the city is unloaded.
    /// Groups are checked every 16 simulation frames, so the answer can be that much out of date. Nothing is saved:
    /// after loading a city it is false until a new trip starts.
    /// Since version 2 (check GetApiVersion first): TryGetActivity tells what a citizen is doing and with whom.
    /// <code>
    /// var args = new object[] { citizenId, 0, 0u };
    /// bool known = (bool)api.GetMethod("TryGetActivity").Invoke(null, args);
    /// int activity = (int)args[1]; uint otherCitizenId = (uint)args[2];
    /// </code>
    /// </remarks>
    public static class ModApi
    {
        /// <summary>Version of this API.</summary>
        public const int ApiVersion = 2;

        /// <summary>Returns <see cref="ApiVersion"/>.</summary>
        public static int GetApiVersion() => ApiVersion;

        // adult → child. Written on the simulation thread, read by anyone.
        static readonly Dictionary<uint, uint> accompanying = new Dictionary<uint, uint>();

        /// <summary>
        /// Is this citizen an adult who is only coming along with a child (the child started the trip)? Covers family trips out
        /// (park, playground, shop, ...), the way back home when the child set off first, and walking a child to school.
        /// False for an adult who goes on their own account or started the trip. "Child" means the Child age group, not teenagers.
        /// The destination is not reported here: use the adult's target or visit building.
        /// </summary>
        /// <param name="adultCitizenId">Citizen id of the adult.</param>
        /// <param name="childCitizenId">Citizen id of the child, 0 when the result is false.</param>
        public static bool TryGetAccompaniedChild(uint adultCitizenId, out uint childCitizenId)
        {
            lock (accompanying) return accompanying.TryGetValue(adultCitizenId, out childCitizenId);
        }

        internal static void Add(uint adult, uint child) { lock (accompanying) accompanying[adult] = child; }

        internal static void Remove(uint adult) { lock (accompanying) accompanying.Remove(adult); }

        internal static void Clear()
        {
            lock (accompanying) accompanying.Clear();
            next.Clear();
            lock (activityLock) current.Clear();
        }

        // ---- Version 2: activities. The numbers never change; new ones may be added, so ignore a number you do not know. ----

        /// <summary>Adult walking or driving a child to school. Other: the child.</summary>
        public const int TakingChildToSchool = 1;
        /// <summary>Child on the way to school with somebody from home. Other: that person.</summary>
        public const int BeingTakenToSchool = 2;
        /// <summary>Adult on the way to pick a child up from school. Other: the child.</summary>
        public const int GoingToPickUpChild = 3;
        /// <summary>Child waiting at school (inside or at the kerb) to be picked up. Other: the person coming.</summary>
        public const int WaitingToBePickedUp = 4;
        /// <summary>Adult going home with a child picked up from school. Other: the child.</summary>
        public const int TakingChildHome = 5;
        /// <summary>Child going home from school with the person who picked them up. Other: that person.</summary>
        public const int BeingTakenHome = 6;
        /// <summary>Driver on the way to pick up a co-worker. Other: the co-worker.</summary>
        public const int PickingUpPassenger = 7;
        /// <summary>Co-worker standing outside and waiting for the car, or getting in. Other: the driver.</summary>
        public const int WaitingForRide = 8;
        /// <summary>Driver with a co-worker in the car. Other: the co-worker.</summary>
        public const int DrivingPassenger = 9;
        /// <summary>Co-worker riding in somebody else's car. Other: the driver.</summary>
        public const int RidingAsPassenger = 10;
        /// <summary>On the way to morning exercise in a group. Other: the person leading, or for the leader the first companion.</summary>
        public const int MorningExercise = 11;
        /// <summary>On an evening walk in a group. Other: the person leading, or for the leader the first companion.</summary>
        public const int EveningWalk = 12;

        struct Entry { internal int activity; internal uint other; }

        // "next" belongs to the simulation thread; "current" is what other mods read. They swap places, so nothing is allocated.
        static readonly object activityLock = new object();
        static Dictionary<uint, Entry> current = new Dictionary<uint, Entry>(), next = new Dictionary<uint, Entry>();

        /// <summary>
        /// What this citizen is doing together with somebody else, and with whom. Since API version 2.
        /// "Child" is a school pupil here: on car trips also a teenager. Refreshed every 16 simulation frames.
        /// Between two stages (for example when an adult has just reached the school) the result can be false for a moment.
        /// Exercise and walks cover the way there, not the time spent at the place.
        /// </summary>
        /// <param name="citizenId">Citizen id.</param>
        /// <param name="activity">One of the constants above, 0 when the result is false.</param>
        /// <param name="otherCitizenId">The other citizen, 0 when the result is false. With more than one, the most relevant.</param>
        public static bool TryGetActivity(uint citizenId, out int activity, out uint otherCitizenId)
        {
            Entry e;
            bool known;
            lock (activityLock) known = current.TryGetValue(citizenId, out e);
            activity = e.activity;
            otherCitizenId = e.other;
            return known;
        }

        // The first entry of a citizen stays: car trips are reported before groups on foot.
        internal static void Report(uint citizen, int activity, uint other)
        {
            if (citizen != 0 && !next.ContainsKey(citizen)) next[citizen] = new Entry { activity = activity, other = other };
        }

        internal static void Publish()
        {
            lock (activityLock) { var old = current; current = next; next = old; }
            next.Clear();
        }
    }
}
