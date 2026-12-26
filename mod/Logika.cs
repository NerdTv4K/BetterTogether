using System.Collections.Generic;

namespace BetterTogether
{
    // Logika bez gry (bez Unity i Assembly-CSharp): kompiluje się też w testach offline (..\testy).
    internal enum PoraRuchu { Brak, Rano, Wieczor }

    // What "Show group" looks for in the statistics window, in button order.
    internal enum GroupFilter { All, FamilyOut, GoingHome, SchoolDropOff, SchoolPickup, Tourists, Exercise, Walk, CarShare }

    internal enum ProbeStep { Wait, Swap, Drop }

    internal static class Logika
    {
        // Ruch codzienny: rano gimnastyka, wieczorem spacer. Godziny zegara gry (0–24).
        internal const float RanoOd = 6f, RanoDo = 8.5f, WieczorOd = 18f, WieczorDo = 21f;

        internal static PoraRuchu Pora(float godzina)
        {
            if (float.IsNaN(godzina) || float.IsInfinity(godzina)) return PoraRuchu.Brak;
            godzina %= 24f;
            if (godzina < 0f) godzina += 24f;
            if (godzina >= RanoOd && godzina < RanoDo) return PoraRuchu.Rano;
            if (godzina >= WieczorOd && godzina < WieczorDo) return PoraRuchu.Wieczor;
            return PoraRuchu.Brak;
        }

        // Ile grup ruchu naraz: mało w małym mieście, z górnym limitem, żeby nie zabrać ludzi z pracy i sklepów.
        internal static int MaksGrupRuchu(int mieszkancow)
        {
            if (mieszkancow <= 0) return 0;
            int n = mieszkancow / 400;
            return n < 4 ? 4 : n > 80 ? 80 : n;
        }

        // Rodzaje grup w podglądzie (kolejność jak Rodziny.Rodzaj, potem dojazdy).
        internal const int GrWyjscie = 0, GrPowrot = 1, GrDoSzkoly = 2, GrPoDziecko = 3, GrTurysci = 4, GrGimnastyka = 5, GrSpacer = 6, GrDojazd = 7;

        internal static long Klucz(int rodzaj, uint prowadzacy) => ((long)rodzaj << 32) | prowadzacy;

        // „Następna grupa”: indeks grupy po obecnie wybranej (po kluczu, bo lista zmienia się co sekundę). Brak wybranej
        // albo zniknęła → pierwsza. Pusta lista → −1.
        internal static int Nastepna(IList<long> klucze, long wybrany)
        {
            if (klucze == null || klucze.Count == 0) return -1;
            int i = klucze.IndexOf(wybrany);
            return i < 0 ? 0 : (i + 1) % klucze.Count;
        }

        // „Pokaż grupę”: ta sama, jeśli jeszcze idzie, inaczej pierwsza.
        internal static int Biezaca(IList<long> klucze, long wybrany)
        {
            if (klucze == null || klucze.Count == 0) return -1;
            int i = klucze.IndexOf(wybrany);
            return i < 0 ? 0 : i;
        }

        // kind = Gr*. The two school flags cover school runs that are not walking groups: a car with a kid on board,
        // and the walk home after the adult has collected the kid.
        internal static bool Matches(GroupFilter filter, int kind, bool takingKidToSchool, bool fetchingKidFromSchool)
        {
            switch (filter)
            {
                case GroupFilter.FamilyOut: return kind == GrWyjscie;
                case GroupFilter.GoingHome: return kind == GrPowrot;
                case GroupFilter.SchoolDropOff: return kind == GrDoSzkoly || takingKidToSchool;
                case GroupFilter.SchoolPickup: return kind == GrPoDziecko || fetchingKidFromSchool;
                case GroupFilter.Tourists: return kind == GrTurysci;
                case GroupFilter.Exercise: return kind == GrGimnastyka;
                case GroupFilter.Walk: return kind == GrSpacer;
                case GroupFilter.CarShare: return kind == GrDojazd;
                default: return true;
            }
        }

        // For ModApi: a young child started the trip and this member is an adult, so the adult is only coming along.
        internal static bool Accompanies(int kind, bool leaderIsChild, bool memberIsAdult) =>
            leaderIsChild && memberIsAdult && (kind == GrWyjscie || kind == GrPowrot || kind == GrDoSzkoly);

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
