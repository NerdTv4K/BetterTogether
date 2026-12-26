using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether
{
    // Ruch codzienny: rano część wolnych dorosłych idzie na gimnastykę do pobliskiego parku, wieczorem na spacer – w parach
    // albo grupkach (domownicy, potem sąsiedzi z tego samego budynku). Prowadzący dostaje trasę pieszo (bez auta i komunikacji),
    // a gdy rusza, reszta dołącza do jego trasy jak w Rodziny.Zbierz. Powrót do domu zostawiamy grze (albo Real Time).
    // Koszt: tylko w godzinach ruchu, 16 budynków na klatkę, najwyżej jedno wyjście na klatkę i limit grup naraz.
    internal static class Ruch
    {
        sealed class Plan
        {
            internal PoraRuchu pora;
            internal ushort park;
            internal uint od;
            internal readonly List<uint> towarzysze = new List<uint>(3);
        }

        static readonly Dictionary<uint, Plan> plany = new Dictionary<uint, Plan>(145);     // prowadzący → kto z nim pójdzie
        static readonly HashSet<uint> zajeci = new HashSet<uint>();                       // prowadzący i towarzysze z planów
        static readonly Dictionary<ushort, ushort> parki = new Dictionary<ushort, ushort>(); // dom → najbliższy park (0 = brak)
        static readonly List<uint> chetni = new List<uint>(16), stare = new List<uint>(8);
        static readonly List<uint> chetniJednostka = new List<uint>(16);
        static int wskaznik;
        static uint parkiOd;

        internal static int Gimnastyk, Spacerow, Osob, BezParku;   // od wczytania miasta
        internal static int Planow => plany.Count;

        internal static void Wyczysc()
        {
            plany.Clear(); zajeci.Clear(); parki.Clear(); chetni.Clear(); stare.Clear(); chetniJednostka.Clear();
            wskaznik = 0; parkiOd = 0;
            Gimnastyk = Spacerow = Osob = BezParku = 0;
        }

        const float ZasiegParku = 600f;     // „pobliski” park: ok. 7 minut pieszo w grze
        const int SzansaDomu = 15;          // % budynków na jedno przejście, żeby nie zaczynać zawsze od tych samych

        // Zegar: z Real Time jego (m_currentGameTime), bez niego słońce gry (m_currentDayTimeHour), a bez nocy data gry.
        internal static float Godzina
        {
            get
            {
                var sm = Gra.SM;
                if (ZgodnoscRT.Obecny || !sm.m_enableDayNight) return (float)sm.m_currentGameTime.TimeOfDay.TotalHours;
                return sm.m_currentDayTimeHour;
            }
        }

        // Wątek symulacji, co klatkę.
        internal static void Krok(uint klatka)
        {
            if ((klatka & 255u) == 0) Sprzataj(klatka);
            if (!Ustawienia.RuchWl || !ZgodnoscRT.MozeRuch) return;
            var pora = Logika.Pora(Godzina);
            if (pora == PoraRuchu.Brak) return;
            if (plany.Count + Rodziny.RuchTeraz >= Logika.MaksGrupRuchu(Gra.CM.m_citizenCount) || !Gra.JestMiejsce()) return;
            var b = Gra.BM.m_buildings.m_buffer;
            for (int n = 0; n < 16; n++)
            {
                if (++wskaznik >= b.Length) wskaznik = 1;
                ref Building bud = ref b[wskaznik];
                if ((bud.m_flags & (Building.Flags.Created | Building.Flags.Active | Building.Flags.Deleted | Building.Flags.Evacuating | Building.Flags.Abandoned))
                    != (Building.Flags.Created | Building.Flags.Active) || bud.m_citizenUnits == 0) continue;
                var info = bud.Info;
                if ((object)info == null || info.m_class.m_service != ItemClass.Service.Residential) continue;
                if (Gra.SM.m_randomizer.Int32(100u) >= SzansaDomu) continue;
                if (Zacznij((ushort)wskaznik, ref bud, pora, klatka)) return;
            }
        }

        static ushort Park(ushort dom, ref Building bud, uint klatka)
        {
            // Raz na dobę gry (65536 klatek) od nowa: parki się budują i burzą.
            if (klatka - parkiOd > 65536u) { parki.Clear(); parkiOd = klatka; }
            if (!parki.TryGetValue(dom, out ushort park) || (park != 0 && !Gra.DzialaBudynek(park)))
            {
                park = Gra.BM.FindBuilding(bud.m_position, ZasiegParku, ItemClass.Service.Beautification, ItemClass.SubService.None,
                                           Building.Flags.Created | Building.Flags.Active, Building.Flags.Deleted | Building.Flags.Evacuating | Building.Flags.Abandoned);
                parki[dom] = park;
            }
            return park;
        }

        // Ktoś może iść: zdrowy, w domu, nigdzie nie idzie, Real Time nie ma dla niego innych planów.
        static bool Moze(uint o, ref Citizen c, bool tylkoDorosli)
        {
            if (!Gra.Wolny(ref c, Citizen.Location.Home) || c.m_instance != 0 || zajeci.Contains(o) || Rodziny.WGrupie(o)) return false;
            if (tylkoDorosli && !Gra.Dorosly(ref c)) return false;
            return ZgodnoscRT.MozeWyjsc(o);
        }

        static bool Zacznij(ushort dom, ref Building bud, PoraRuchu pora, uint klatka)
        {
            var cm = Gra.CM;
            // Prowadzący: dorosły z losowego gospodarstwa w budynku.
            chetni.Clear();
            uint u = bud.m_citizenUnits; int straz = 0;
            while (u != 0 && straz++ < 512 && chetni.Count < 16)
            {
                ref CitizenUnit j = ref cm.m_units.m_buffer[u];
                if ((j.m_flags & CitizenUnit.Flags.Home) != 0)
                    for (int i = 0; i < 5; i++)
                    {
                        uint o = j.GetCitizen(i);
                        if (o != 0 && Moze(o, ref cm.m_citizens.m_buffer[o], true)) chetni.Add(o);
                    }
                u = j.m_nextUnit;
            }
            if (chetni.Count < 2) return false;                  // nikt nie pójdzie z nim – zostaje w domu
            ushort park = Park(dom, ref bud, klatka);
            if (park == 0) { BezParku++; return false; }

            uint lider = chetni[Gra.SM.m_randomizer.Int32((uint)chetni.Count)];
            ref Citizen c = ref cm.m_citizens.m_buffer[lider];
            uint jego = Gra.Gospodarstwo(lider, ref c);
            var plan = new Plan { pora = pora, park = park, od = klatka };
            int ile = 1 + Gra.SM.m_randomizer.Int32(3u);      // 1–3 osoby z nim

            // Najpierw domownicy (wieczorem też dzieci i nastolatki – rodzinny spacer), potem sąsiedzi (tylko dorośli).
            if (jego != 0)
            {
                chetniJednostka.Clear();
                for (int i = 0; i < 5; i++)
                {
                    uint o = cm.m_units.m_buffer[jego].GetCitizen(i);
                    if (o != 0 && o != lider && Moze(o, ref cm.m_citizens.m_buffer[o], pora == PoraRuchu.Rano)) chetniJednostka.Add(o);
                }
                for (int i = 0; i < chetniJednostka.Count && plan.towarzysze.Count < ile; i++) plan.towarzysze.Add(chetniJednostka[i]);
            }
            for (int i = 0; i < chetni.Count && plan.towarzysze.Count < ile; i++)
            {
                uint o = chetni[i];
                if (o != lider && !plan.towarzysze.Contains(o)) plan.towarzysze.Add(o);
            }
            if (plan.towarzysze.Count == 0) return false;

            if (!Wyjdz(lider, ref c, dom, park)) return false;
            plany[lider] = plan;
            zajeci.Add(lider);
            foreach (uint o in plan.towarzysze) zajeci.Add(o);
            return true;
        }

        // Prowadzący wychodzi z domu pieszo (null zamiast auta, bez komunikacji). Reszta dołączy, gdy będzie trasa.
        static bool Wyjdz(uint o, ref Citizen c, ushort dom, ushort park)
        {
            c.SetVisitplace(o, park, 0u);
            if (c.m_visitBuilding != park) return false;          // park pełny
            if (!Gra.NowaPostac(o, dom, park, out ushort id)) { c.SetVisitplace(o, 0, 0u); return false; }
            ref CitizenInstance p = ref Gra.CM.m_instances.m_buffer[id];
            if (Gra.TrasaPieszo(id, ref p, false)) return true;
            Gra.CM.ReleaseCitizenInstance(id);
            c.CurrentLocation = Citizen.Location.Home;
            c.SetVisitplace(o, 0, 0u);
            return false;
        }

        // Prowadzący właśnie ruszył (Rodziny.Wychodzi): plan, jeśli to jego wyjście na ruch.
        internal static bool Wez(uint lider, ushort cel, out PoraRuchu pora, out List<uint> towarzysze)
        {
            pora = PoraRuchu.Brak; towarzysze = null;
            if (plany.Count == 0 || !plany.TryGetValue(lider, out var plan)) return false;
            plany.Remove(lider);
            zajeci.Remove(lider);
            foreach (uint o in plan.towarzysze) zajeci.Remove(o);
            if (plan.park != cel) return false;
            pora = plan.pora; towarzysze = plan.towarzysze;
            return true;
        }

        // Plany, których prowadzący nie ruszył (brak trasy, Real Time go zawrócił): po ok. 3 godzinach gry zwalniamy ludzi.
        static void Sprzataj(uint klatka)
        {
            if (plany.Count == 0) return;
            stare.Clear();
            foreach (var p in plany) if (klatka - p.Value.od > 8192u) stare.Add(p.Key);
            foreach (uint o in stare)
            {
                foreach (uint t in plany[o].towarzysze) zajeci.Remove(t);
                plany.Remove(o); zajeci.Remove(o);
            }
        }
    }

    internal static partial class Rodziny
    {
        internal static int RuchTeraz;     // grupy gimnastyki i spaceru w drodze

        // Prowadzący gimnastyki albo spaceru rusza: dołączają do jego trasy ci, których wybrał Ruch.Zacznij (jeśli dalej są wolni).
        static bool ZbierzRuch(uint lider, ref CitizenInstance p, ushort cel, PoraRuchu pora, List<uint> towarzysze, Vector3 tu)
        {
            if (towarzysze == null || towarzysze.Count == 0 || !WspolnaTrasa(ref p, cel)) return false;
            var cm = Gra.CM;
            Grupa g = null;
            bool dorosly = false;
            int miejsce = 0;
            foreach (uint o in towarzysze)
            {
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                if (wGrupie.Contains(o) || k.m_instance != 0 || !Gra.Wolny(ref k, Citizen.Location.Home) || !ZgodnoscRT.MozeWyjsc(o)) continue;
                if (Gra.OdlKw(tu, Gra.BM.m_buildings.m_buffer[k.m_homeBuilding].m_position) > BliskoDomu * BliskoDomu * 4f) continue;
                k.SetVisitplace(o, cel, 0u);
                if (k.m_visitBuilding != cel) continue;
                if (!Dolacz(o, ref k, ref p, k.m_homeBuilding, cel, tu, miejsce++)) { k.SetVisitplace(o, 0, 0u); continue; }
                if (Gra.Dorosly(ref k)) dorosly = true;
                if (g == null) g = new Grupa { prowadzacy = lider, cel = cel, rodzaj = pora == PoraRuchu.Rano ? Rodzaj.Gimnastyka : Rodzaj.Spacer, od = Gra.SM.m_currentFrameIndex };
                g.osoby.Add(o); wGrupie.Add(o);
                Ruch.Osob++;
            }
            if (g == null) return false;
            grupy.Add(g); wGrupie.Add(lider); RuchTeraz++;
            if (g.rodzaj == Rodzaj.Gimnastyka) Ruch.Gimnastyk++; else Ruch.Spacerow++;
            return dorosly;
        }
    }
}
