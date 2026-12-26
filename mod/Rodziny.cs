using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether
{
    // Wspólne wyjścia: gdy ktoś wychodzi z domu do sklepu, parku itp., domownicy idą z nim po TEJ SAMEJ trasie
    // (gra liczy ją raz; trasy mają licznik użytkowników). Tak samo wracają. Rodzic odprowadza dziecko do szkoły.
    internal static partial class Rodziny
    {
        // Kolejność = Logika.Gr* (podgląd grup w oknie statystyk).
        enum Rodzaj { Wyjscie, Powrot, DoSzkoly, PoDziecko, Turysci, Gimnastyka, Spacer }

        sealed class Grupa
        {
            internal uint prowadzacy;
            internal ushort cel;
            internal uint od;
            internal Rodzaj rodzaj;
            internal readonly List<uint> osoby = new List<uint>(4);
            internal int kiedy;                   // bity: w których z 16 klatek ktoś z grupy robi krok (Szyk.cs)
            internal int czekania, zeSzkoly;       // zeSzkoly: ile dzieci odebranych ze szkoły wraca z tą grupą
#if TEST
            internal Vector3 bylTu; internal uint odTu;
#endif
        }

        static readonly List<Grupa> grupy = new List<Grupa>(81);
        // Wszyscy, którzy teraz idą razem (też prowadzący): nie zaczynają w trakcie drogi nowej grupy.
        static readonly HashSet<uint> wGrupie = new HashSet<uint>();
        internal static bool WGrupie(uint o) => wGrupie.Contains(o);
        internal static int Wyjsc, Powrotow, Szkol, Osob, Domownikow, Autem, Spoznieni;
        internal static int Aktywne => grupy.Count;
        internal static void Wyczysc() { grupy.Clear(); wGrupie.Clear(); RuchTeraz = 0; Wyjsc = Powrotow = Szkol = Osob = Domownikow = Autem = Spoznieni = 0; }

        const float BliskoDomu = 60f;

        // Pieszy, który właśnie dostał trasę i rusza.
        internal static void Wychodzi(uint lider, ref Citizen c, ref CitizenInstance p)
        {
            ushort cel = p.m_targetBuilding;
            if (wGrupie.Contains(lider) || !Gra.DzialaBudynek(cel)) return;
            bool male = Citizen.GetAgeGroup(c.Age) == Citizen.AgeGroup.Child, zDoroslym = false;
            Vector3 tu = p.GetLastFramePosition();
            bool zDomu = Gra.OdlKw(tu, Gra.BM.m_buildings.m_buffer[c.m_homeBuilding].m_position) < BliskoDomu * BliskoDomu;
            if (cel == c.m_homeBuilding)
            {
                if (zDomu) return;
                bool poDziecko = Dzieci.IdziePo(lider);
                if (Ustawienia.RodzinyWl || poDziecko) zDoroslym = Zbierz(lider, ref c, ref p, cel, Rodzaj.Powrot, tu, poDziecko);
                Dzieci.Zakoncz(lider);
            }
            else if (!zDomu) { }
            else if (Ruch.Wez(lider, cel, out var pora, out var towarzysze))
                zDoroslym = ZbierzRuch(lider, ref p, cel, pora, towarzysze, tu);
            else if (cel == c.m_workBuilding)
            {
                if (Ustawienia.SzkolaWl && male && Gra.Usluga(cel) == ItemClass.Service.Education)
                    zDoroslym = Zbierz(lider, ref c, ref p, cel, Rodzaj.DoSzkoly, tu);
            }
            else if ((Ustawienia.RodzinyWl || (male && Ustawienia.DzieciWl)) && cel == c.m_visitBuilding && Rodzinne(Gra.Usluga(cel)))
                zDoroslym = Zbierz(lider, ref c, ref p, cel, Rodzaj.Wyjscie, tu);
            if (male && !zDoroslym) Dzieci.Samo(lider, ref c, ref p, zDomu, tu);
        }

        static bool Rodzinne(ItemClass.Service s) =>
            s == ItemClass.Service.Commercial || s == ItemClass.Service.Beautification || s == ItemClass.Service.Monument
            || s == ItemClass.Service.Museums || s == ItemClass.Service.VarsitySports;

        // Zwraca, czy w grupie idzie ktoś dorosły poza prowadzącym.
        static bool Zbierz(uint lider, ref Citizen c, ref CitizenInstance p, ushort cel, Rodzaj rodzaj, Vector3 tu, bool poDziecko = false)
        {
            var cm = Gra.CM;
            uint dom = Gra.Gospodarstwo(lider, ref c);
            if (dom == 0) return false;
            bool sprawdzona = false, dorosly = false;
            bool male = Citizen.GetAgeGroup(c.Age) == Citizen.AgeGroup.Child;
            Grupa g = null;
            for (int i = 0; i < 5; i++)
            {
                uint o = cm.m_units.m_buffer[dom].GetCitizen(i);
                if (o == 0 || o == lider) continue;
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                if (k.m_homeBuilding != c.m_homeBuilding || wGrupie.Contains(o)) continue;
                bool zeSzkoly = poDziecko && Citizen.GetAgeGroup(k.Age) == Citizen.AgeGroup.Child && Gra.Wolny(ref k, Citizen.Location.Work);
                if (!zeSzkoly && !Gra.Wolny(ref k, rodzaj == Rodzaj.Powrot ? Citizen.Location.Visit : Citizen.Location.Home)) continue;
                ushort skad;
                if (zeSzkoly)
                {
                    skad = k.m_workBuilding;
                    if (skad == 0 || k.m_instance != 0 || Gra.Usluga(skad) != ItemClass.Service.Education || Gra.OdlKw(tu, Gra.BM.m_buildings.m_buffer[skad].m_position) > 150f * 150f) continue;
                }
                else if (rodzaj == Rodzaj.Powrot)
                {
                    skad = k.m_visitBuilding;                     // wraca tylko ten, kto jest w tym samym miejscu
                    if (skad == 0 || !Rodzinne(Gra.Usluga(skad)) || Gra.OdlKw(tu, Gra.BM.m_buildings.m_buffer[skad].m_position) > 150f * 150f) continue;
                    if (p.m_sourceBuilding != 0 && p.m_sourceBuilding != c.m_homeBuilding && p.m_sourceBuilding != skad) continue;
                }
                else
                {
                    if (k.m_instance != 0 || !ZgodnoscRT.MozeWyjsc(o)) continue;
                    skad = c.m_homeBuilding;
                    if (rodzaj == Rodzaj.DoSzkoly)
                    {
                        var wiek = Citizen.GetAgeGroup(k.Age);
                        if (g != null || wiek == Citizen.AgeGroup.Child || wiek == Citizen.AgeGroup.Teen) continue;   // jeden dorosły wystarczy
                    }
                    else if (!(male && !dorosly && Gra.Dorosly(ref k)) && Gra.SM.m_randomizer.Int32(100u) >= Ustawienia.SzansaRodziny) continue;   // z dzieckiem ktoś dorosły idzie zawsze
                }
                if (!sprawdzona) { if (!WspolnaTrasa(ref p, cel)) return false; sprawdzona = true; }
                if (rodzaj == Rodzaj.Wyjscie)
                {
                    k.SetVisitplace(o, cel, 0u);
                    if (k.m_visitBuilding != cel) continue;       // brak wolnego miejsca w budynku
                }
                if (!Dolacz(o, ref k, ref p, skad, cel, tu, i))
                {
                    if (rodzaj == Rodzaj.Wyjscie) k.SetVisitplace(o, 0, 0u);
                    continue;
                }
                if (rodzaj == Rodzaj.Wyjscie) KupTezDla(dom, cel);
                if (rodzaj == Rodzaj.Powrot && !zeSzkoly) k.SetVisitplace(o, 0, 0u);
                                if (Gra.Dorosly(ref k)) dorosly = true;
                if (g == null) g = new Grupa { prowadzacy = lider, cel = cel, rodzaj = rodzaj, od = Gra.SM.m_currentFrameIndex };
                g.osoby.Add(o); wGrupie.Add(o);
                if (Logika.Accompanies((int)rodzaj, male, Gra.Dorosly(ref k))) ModApi.Add(o, lider);
                if (zeSzkoly) { Dzieci.Odebrane(o); g.zeSzkoly++; }
                else if (rodzaj != Rodzaj.DoSzkoly) Domownikow++;
                Osob++;
            }
            if (g == null) return false;
            grupy.Add(g); wGrupie.Add(lider);
            if (rodzaj == Rodzaj.Wyjscie) Wyjsc++; else if (rodzaj == Rodzaj.DoSzkoly) Szkol++; else if (g.zeSzkoly < g.osoby.Count) Powrotow++;
            return dorosly;
        }

        // Dorosły idzie sam po dziecko; pod szkołą zawraca w KrokGrupy.
        internal static void PoDziecko(uint dziecko, uint dorosly, ushort szkola)
        {
            var g = new Grupa { prowadzacy = dziecko, cel = szkola, rodzaj = Rodzaj.PoDziecko, od = Gra.SM.m_currentFrameIndex };
            g.osoby.Add(dorosly);
            grupy.Add(g);
        }

        internal static void DodajTuryste(uint lider, uint o, ushort cel)
        {
            Grupa g = grupy.Count == 0 ? null : grupy[grupy.Count - 1];
            if (g == null || g.prowadzacy != lider || g.rodzaj != Rodzaj.Turysci || g.cel != cel)
            {
                g = new Grupa { prowadzacy = lider, cel = cel, rodzaj = Rodzaj.Turysci, od = Gra.SM.m_currentFrameIndex };
                grupy.Add(g); wGrupie.Add(lider);
            }
            g.osoby.Add(o); wGrupie.Add(o);
        }

        // Sklep sprzedaje każdemu wchodzącemu 100 towaru (CommercialBuildingAI.VisitorEnter), więc tyle samo trafia do domu –
        // rodzina rzadziej musi iść na zakupy, a bilans towarów miasta się zgadza.
        static void KupTezDla(uint dom, ushort cel)
        {
            if (Gra.Usluga(cel) != ItemClass.Service.Commercial) return;
            ref CitizenUnit u = ref Gra.CM.m_units.m_buffer[dom];
            u.m_goods = (ushort)Mathf.Min(60000, u.m_goods + 100);
        }

        // Trasa nadaje się dla grupy, gdy prowadzi pod sam cel (przy parkowaniu TM:PE pierwsza trasa kończy się przy aucie –
        // wtedy rodzina dosiada się w DoAuta) i nie wiedzie rowerem, bo każdy musiałby mieć swój.
        internal static bool WspolnaTrasa(ref CitizenInstance p, ushort cel)
        {
            var pm = Gra.PM.m_pathUnits.m_buffer;
            var seg = Gra.NM.m_segments.m_buffer;
            uint u = p.m_path;
            int straz = 0;
            ushort ostatni = 0;
            while (u != 0 && straz++ < 2000)
            {
                int n = pm[u].m_positionCount;
                for (int i = 0; i < n; i++)
                {
                    if (!pm[u].GetPosition(i, out var poz) || poz.m_segment == 0) continue;
                    var info = seg[poz.m_segment].Info;
                    if ((object)info == null || info.m_lanes == null || poz.m_lane >= info.m_lanes.Length) return false;
                    if (info.m_lanes[poz.m_lane].m_vehicleType == VehicleInfo.VehicleType.Bicycle) return false;
                    ostatni = poz.m_segment;
                }
                u = pm[u].m_nextPathUnit;
            }
            return ostatni != 0 && Gra.OdlKw(seg[ostatni].m_middlePosition, Gra.BM.m_buildings.m_buffer[cel].m_position) < 250f * 250f;
        }

        internal static bool Dolacz(uint o, ref Citizen k, ref CitizenInstance lider, ushort skad, ushort cel, Vector3 tu, int miejsce)
        {
            var cm = Gra.CM;
            ushort id = k.m_instance;
            uint trasa = lider.m_path;
            if (!Gra.PM.AddPathReference(trasa)) return false;
            if (id == 0)
            {
                if (!Gra.NowaPostac(o, skad, cel, out id)) { Gra.PM.ReleasePath(trasa); return false; }
            }
            else
            {
                // Już „kręci się” przy celu (np. w parku) – ta sama postać rusza do domu.
                ref CitizenInstance st = ref cm.m_instances.m_buffer[id];
                if (!Gra.Jest(ref st) || (st.m_flags & (CitizenInstance.Flags.TargetIsNode | CitizenInstance.Flags.WaitingPath)) != 0) { Gra.PM.ReleasePath(trasa); return false; }
                Gra.ZwolnijTrase(ref st);
                Gra.UstawCel(id, ref st, cel);
                k.CurrentLocation = Citizen.Location.Moving;
            }
            ref CitizenInstance p = ref cm.m_instances.m_buffer[id];
            const CitizenInstance.Flags wspolne = CitizenInstance.Flags.CannotUseTaxi | CitizenInstance.Flags.CannotUseTransport | CitizenInstance.Flags.OnPath
                | CitizenInstance.Flags.Underground | CitizenInstance.Flags.InsideBuilding | CitizenInstance.Flags.Transition;
            p.m_flags = (p.m_flags & ~wspolne) | (lider.m_flags & wspolne);
            p.m_path = trasa;
            p.m_pathPositionIndex = lider.m_pathPositionIndex;
            p.m_lastPathOffset = lider.m_lastPathOffset;
            p.m_waitCounter = 0;
            if ((p.m_flags & CitizenInstance.Flags.Character) == 0)
            {
                float kat = miejsce * 2.1f;                       // obok prowadzącego, nie w tym samym punkcie
                Gra.Postaw(ref p, tu + new Vector3(Mathf.Cos(kat), 0f, Mathf.Sin(kat)) * 1.2f);
                p.m_targetPos = lider.m_targetPos;
                p.Spawn(id);
            }
            return true;
        }

        // Każda grupa co 16 klatek: wsiadanie do wspólnego auta, maruderzy, rodzic wracający spod szkoły.
        internal static void Krok(uint klatka)
        {
            int i = 0;
            while (i < grupy.Count)
            {
                var g = grupy[i];
                if (((g.prowadzacy ^ klatka) & 15) != 0 || (KrokGrupy(g) && klatka - g.od < 60000u)) { i++; continue; }
                foreach (uint o in g.osoby) { wGrupie.Remove(o); ModApi.Remove(o); }
                if (g.rodzaj != Rodzaj.PoDziecko) wGrupie.Remove(g.prowadzacy);
                if (g.rodzaj == Rodzaj.Gimnastyka || g.rodzaj == Rodzaj.Spacer) RuchTeraz--;
                grupy[i] = grupy[grupy.Count - 1];
                grupy.RemoveAt(grupy.Count - 1);
            }
        }

        static void Odejdz(Grupa g, int i) { wGrupie.Remove(g.osoby[i]); ModApi.Remove(g.osoby[i]); g.osoby.RemoveAt(i); }

        static bool KrokGrupy(Grupa g)
        {
            var cm = Gra.CM;
            ushort auto = cm.m_citizens.m_buffer[g.prowadzacy].m_vehicle;
            bool prowadzi = auto != 0 && Gra.Prowadzi(g.prowadzacy, auto);
            bool stoi = prowadzi && (Gra.VM.m_vehicles.m_buffer[auto].m_flags & Vehicle.Flags.Stopped) != 0;
            for (int i = g.osoby.Count - 1; i >= 0; i--)
            {
                uint o = g.osoby[i];
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                ushort id = k.m_instance;
                if (id == 0 || k.CurrentLocation != Citizen.Location.Moving) { Odejdz(g, i); continue; }
                ref CitizenInstance p = ref cm.m_instances.m_buffer[id];
                if (!Gra.Jest(ref p) || p.m_targetBuilding != g.cel || (p.m_flags & CitizenInstance.Flags.TargetIsNode) != 0) { Odejdz(g, i); continue; }
                if (k.m_vehicle != 0 || (p.m_flags & CitizenInstance.Flags.WaitingPath) != 0) continue;
                Vector3 tu = p.GetLastFramePosition();
                if ((g.rodzaj == Rodzaj.DoSzkoly || g.rodzaj == Rodzaj.PoDziecko) && Gra.OdlKw(tu, Gra.PunktBudynku(g.cel)) < 30f * 30f)
                {
                    // Rodzic pod szkołą zawraca. (Bez tego gra uznałaby go przy szkole za „w domu” i zniknąłby przy wejściu.)
                    Gra.UstawCel(id, ref p, k.m_homeBuilding);
                    Gra.TrasaPieszo(id, ref p);
                    Odejdz(g, i);
                    continue;
                }
                if (!prowadzi || g.rodzaj == Rodzaj.PoDziecko) continue;
                if (stoi && Gra.OdlKw(tu, Gra.VM.m_vehicles.m_buffer[auto].GetLastFramePosition()) < 40f * 40f && Gra.Wsiadaj(o, auto)) { Autem++; continue; }
                // Auto odjechało bez niego: dalej pieszo albo komunikacją, nie drugim autem.
                Spoznieni++;
                if (g.rodzaj == Rodzaj.Turysci)
                {
                    Gra.ZwolnijTrase(ref p); p.Info.m_citizenAI.SetTarget(id, ref p, g.cel);    // turysta może wziąć własne auto, np. żeby wyjechać
                    if (ChildTourists.IsChildTourist(ref k)) ChildTourists.Check(id, ref p, ref k);   // but not a child
                }
                else Gra.TrasaPieszo(id, ref p);
                Odejdz(g, i);
            }
            if (!prowadzi && g.rodzaj != Rodzaj.PoDziecko) { Razem(g); ZapiszKroki(g); } else g.kiedy = 0;
            return g.osoby.Count > 0;
        }

        const float Blisko = 4f, ZaDaleko = 70f;
        const int MaksCzekan = 400;

        // Każdy idzie własnym tempem, więc grupa by się rozeszła. Kto jest z przodu, przystaje na chwilę flagą, której gra używa
        // przy wstawaniu z ławki (RequireSlowStart: stoi, aż m_waitCounter dojdzie do 8). Limit, żeby nikt nie utknął.
        static void Razem(Grupa g)
        {
            if (g.czekania >= MaksCzekan) return;
            var cm = Gra.CM;
            ushort l = cm.m_citizens.m_buffer[g.prowadzacy].m_instance;
            if (l == 0 || !Idzie(g.prowadzacy, ref cm.m_instances.m_buffer[l])) return;
            ref CitizenInstance a = ref cm.m_instances.m_buffer[l];
            Vector3 pa = a.GetLastFramePosition(), va = a.GetLastFrameData().m_velocity;
            bool stoi = false;
            for (int i = 0; i < g.osoby.Count; i++)
            {
                ushort n = cm.m_citizens.m_buffer[g.osoby[i]].m_instance;
                if (n == 0) continue;
                ref CitizenInstance b = ref cm.m_instances.m_buffer[n];
                if (!Idzie(g.osoby[i], ref b)) continue;
                Vector3 pb = b.GetLastFramePosition();
                float d = Gra.OdlKw(pa, pb);
                if (d < Blisko * Blisko || d > ZaDaleko * ZaDaleko) continue;
                Vector3 doB = pb - pa;
                if (Vector3.Dot(doB, va) < 0f) stoi = true;                                            // ktoś został za prowadzącym
                else if (!stoi && Vector3.Dot(doB, b.GetLastFrameData().m_velocity) > 0f) { Przystan(ref b); g.czekania++; }
            }
            if (stoi) { Przystan(ref a); g.czekania++; }
        }

        // Pieszy na chodniku; nieparzysty indeks trasy to przejście między odcinkami (np. pasy), tam nikt nie staje.
        static bool Idzie(uint o, ref CitizenInstance p) => (p.m_pathPositionIndex & 1) == 0 && Chodzi(o, ref p);

        static bool Chodzi(uint o, ref CitizenInstance p) =>
            Gra.CM.m_citizens.m_buffer[o].m_vehicle == 0 && p.m_path != 0
            && (p.m_flags & (CitizenInstance.Flags.Character | CitizenInstance.Flags.OnPath)) == (CitizenInstance.Flags.Character | CitizenInstance.Flags.OnPath)
            && (p.m_flags & (CitizenInstance.Flags.WaitingTransport | CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.EnteringVehicle | CitizenInstance.Flags.TryingSpawnVehicle
                           | CitizenInstance.Flags.WaitingPath | CitizenInstance.Flags.RidingBicycle | CitizenInstance.Flags.AtTarget | CitizenInstance.Flags.Panicking | CitizenInstance.Flags.Blown)) == 0;

        static void Przystan(ref CitizenInstance p)
        {
            p.m_flags |= CitizenInstance.Flags.RequireSlowStart;
            p.m_waitCounter = 7;                                  // jeden krok postaci (16 klatek)
        }

        // Prowadzący jest już przy aucie pod domem, a rodzina w domu (parkowanie TM:PE): dosiadają się przed odjazdem.
        internal static void DoAuta(uint lider, ref Citizen c, ushort cel, ushort auto)
        {
            if (!Ustawienia.RodzinyWl || cel == c.m_homeBuilding || cel == c.m_workBuilding || cel != c.m_visitBuilding || !Rodzinne(Gra.Usluga(cel))) return;
            foreach (var g in grupy) if (g.prowadzacy == lider) return;
            var cm = Gra.CM;
            uint dom = Gra.Gospodarstwo(lider, ref c);
            if (dom == 0) return;
            bool ktos = false;
            for (int i = 0; i < 5; i++)
            {
                uint o = cm.m_units.m_buffer[dom].GetCitizen(i);
                if (o == 0 || o == lider) continue;
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                if (k.m_instance != 0 || !Gra.Wolny(ref k, Citizen.Location.Home) || !ZgodnoscRT.MozeWyjsc(o) || !Przejazdy.AutoPod(c.m_homeBuilding, auto)
                    || Gra.SM.m_randomizer.Int32(100u) >= Ustawienia.SzansaRodziny) continue;
                k.SetVisitplace(o, cel, 0u);
                if (k.m_visitBuilding != cel) continue;
                if (!Przejazdy.WsiadzPodBudynkiem(o, c.m_homeBuilding, cel, auto)) { k.SetVisitplace(o, 0, 0u); continue; }
                KupTezDla(dom, cel);
                Osob++; Domownikow++; Autem++; ktos = true;
            }
            if (ktos) Wyjsc++;
        }

        // Ilu jest teraz w drodze, do okna statystyk.
        internal static void Policz(out int wyjscia, out int powroty, out int domownicy, out int doSzkoly, out int poDziecko, out int zDzieckiem, out int wycieczki, out int turysci)
        {
            wyjscia = powroty = domownicy = doSzkoly = poDziecko = zDzieckiem = wycieczki = turysci = 0;
            foreach (var g in grupy)
            {
                int n = g.osoby.Count;
                switch (g.rodzaj)
                {
                    case Rodzaj.Wyjscie: wyjscia++; domownicy += n; break;
                    case Rodzaj.DoSzkoly: doSzkoly++; break;
                    case Rodzaj.PoDziecko: poDziecko++; break;
                    case Rodzaj.Turysci: wycieczki++; turysci += n; break;
                    case Rodzaj.Gimnastyka: case Rodzaj.Spacer: break;   // PoliczRuch
                    default:
                        int d = Mathf.Min(g.zeSzkoly, n);
                        zDzieckiem += d; domownicy += n - d;
                        if (d < n) powroty++;
                        break;
                }
            }
        }

        internal static void PoliczRuch(out int gimnastyka, out int spacery)
        {
            gimnastyka = spacery = 0;
            foreach (var g in grupy) if (g.rodzaj == Rodzaj.Gimnastyka) gimnastyka++; else if (g.rodzaj == Rodzaj.Spacer) spacery++;
        }

        // Podgląd do okna statystyk („Pokaż grupę”): kto idzie z kim. Wątek symulacji, raz na sekundę przy otwartym oknie.
        internal static void Widok(List<WidokGrupy> l, int maks, GroupFilter filter, long followed)
        {
            foreach (var g in grupy)
            {
                int n = g.osoby.Count;
                if (n == 0) continue;
                bool fetchesKid = g.rodzaj == Rodzaj.Powrot && g.zeSzkoly > 0;
                uint first = g.rodzaj == Rodzaj.PoDziecko ? g.osoby[0] : g.prowadzacy;
                if (!Logika.KeepInView(Logika.Matches(filter, (int)g.rodzaj, false, fetchesKid), Logika.Klucz((int)g.rodzaj, first), followed, l.Count, maks)) continue;
                WidokGrupy w;
                if (g.rodzaj == Rodzaj.PoDziecko)
                    // Prowadzącym jest tu dziecko czekające w szkole; kamera jedzie za dorosłym.
                    w = new WidokGrupy { osoby = new[] { g.osoby[0], g.prowadzacy }, role = new[] { WidokGrupy.Prowadzi, WidokGrupy.WSzkole } };
                else
                {
                    w = new WidokGrupy { osoby = new uint[n + 1], role = new byte[n + 1] };
                    w.osoby[0] = g.prowadzacy; w.role[0] = WidokGrupy.Prowadzi;
                    for (int i = 0; i < n; i++) { w.osoby[i + 1] = g.osoby[i]; w.role[i + 1] = WidokGrupy.Idzie; }
                }
                w.rodzaj = (int)g.rodzaj;
                w.fetchesKid = fetchesKid;
                l.Add(w);
            }
        }

#if TEST
        // Na co czekają grupy i jak daleko od siebie są ludzie – żeby odróżnić przystanek od zacięcia.
        internal static string Diagnoza()
        {
            var cm = Gra.CM; uint teraz = Gra.SM.m_currentFrameIndex;
            int[,] n = new int[2, 8]; int bezRuchu = 0; string zacieci = ""; int czek = 0, stare = 0, blisko = 0, rozdzieleni = 0;
            foreach (var g in grupy)
            {
                ushort li = cm.m_citizens.m_buffer[g.prowadzacy].m_instance;
                if (li != 0)
                {
                    Vector3 m = cm.m_instances.m_buffer[li].GetLastFramePosition();
                    if (Gra.OdlKw(m, g.bylTu) > 25f || cm.m_citizens.m_buffer[g.prowadzacy].m_vehicle != 0
                        || (cm.m_instances.m_buffer[li].m_flags & CitizenInstance.Flags.WaitingTransport) != 0) { g.bylTu = m; g.odTu = teraz; }
                    else if (teraz - g.odTu > 1500u)
                    {
                        bezRuchu++;
                        if (zacieci.Length < 900) zacieci += " " + g.rodzaj + "@" + (int)m.x + "," + (int)m.z + " czekań " + g.czekania + " " + (cm.m_instances.m_buffer[li].m_flags & ~CitizenInstance.Flags.CustomColor);
                    }
                }
                bool st = teraz - g.od > 12000u; if (st) stare++; czek += g.czekania;
                for (int i = -1; i < g.osoby.Count; i++)
                {
                    uint o = i < 0 ? g.prowadzacy : g.osoby[i];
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
                    if (i >= 0 && s == 7 && li != 0 && cm.m_citizens.m_buffer[g.prowadzacy].m_vehicle == 0)
                        if (Gra.OdlKw(cm.m_instances.m_buffer[id].GetLastFramePosition(), cm.m_instances.m_buffer[li].GetLastFramePosition()) < 400f) blisko++; else rozdzieleni++;
                }
            }
            string[] nazwy = { "u celu", "w pojeździe", "przystanek", "taksówka", "szuka auta", "liczy trasę", "na miejscu", "idzie" };
            string t = "diagnoza: grup " + grupy.Count + ", starszych niż 12000 klatek " + stare + "; idą obok " + blisko + ", rozdzieleni " + rozdzieleni + ", przystanków na resztę " + czek;
            for (int w = 0; w < 2; w++) { t += w == 0 ? "; prowadzący:" : "; towarzysze:"; for (int s = 0; s < 8; s++) if (n[w, s] != 0) t += " " + nazwy[s] + " " + n[w, s]; }
            return t + "; bez ruchu " + bezRuchu + ":" + zacieci;
        }

        // Miejsce n-tej grupy danego rodzaju, która idzie razem pieszo.
        internal static bool Miejsce(string rodzaj, int nr, out Vector3 m)
        {
            m = Vector3.zero; var cm = Gra.CM;
            foreach (var g in grupy)
            {
                if (g.rodzaj.ToString() != rodzaj || g.osoby.Count < (g.rodzaj == Rodzaj.Wyjscie || g.rodzaj == Rodzaj.Turysci ? 2 : 1)) continue;
                ushort a = cm.m_citizens.m_buffer[g.prowadzacy].m_instance, b = cm.m_citizens.m_buffer[g.osoby[0]].m_instance;
                if (g.rodzaj == Rodzaj.PoDziecko) a = b;
                if (a == 0 || b == 0) continue;
                ref CitizenInstance p = ref cm.m_instances.m_buffer[a]; ref CitizenInstance q = ref cm.m_instances.m_buffer[b];
                if ((p.m_flags & q.m_flags & CitizenInstance.Flags.Character) == 0 || (p.m_flags & (CitizenInstance.Flags.Underground | CitizenInstance.Flags.WaitingTransport)) != 0) continue;
                if (Gra.OdlKw(p.GetLastFramePosition(), q.GetLastFramePosition()) > 36f || p.GetLastFrameData().m_velocity.magnitude < 0.3f) continue;
                if (nr-- > 0) continue;
                m = p.GetLastFramePosition(); return true;
            }
            return false;
        }

        internal static string Opis()
        {
            string t = "grupy:";
            for (int i = 0; i < grupy.Count && i < 25; i++)
            {
                ushort id = Gra.CM.m_citizens.m_buffer[grupy[i].prowadzacy].m_instance;
                Vector3 m = id == 0 ? Vector3.zero : Gra.CM.m_instances.m_buffer[id].GetLastFramePosition();
                t += " " + grupy[i].rodzaj + "x" + (grupy[i].osoby.Count + 1) + "@" + (int)m.x + "," + (int)m.z;
            }
            return t;
        }
#endif
    }
}
