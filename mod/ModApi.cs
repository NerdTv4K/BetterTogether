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
    /// </remarks>
    public static class ModApi
    {
        /// <summary>Version of this API.</summary>
        public const int ApiVersion = 1;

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

        internal static void Clear() { lock (accompanying) accompanying.Clear(); }
    }
}
