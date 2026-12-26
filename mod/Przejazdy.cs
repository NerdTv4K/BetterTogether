using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether
{
    // Wspólna jazda. Kierowca jedzie SWOJĄ trasą (nic nie liczymy od nowa), a zabieramy i wysadzamy tylko ludzi, których
    // dom, praca albo szkoła stoi przy tej trasie. Zasada jak w taksówce (TaxiAI): pasażer czeka przy krawężniku,
    // auto staje (Vehicle.Stopped), on wsiada (EnteringVehicle), a PassengerCarAI.CanLeave samo czeka, aż wsiądzie.
    internal static class Przejazdy
    {
        enum Stan { Daleko, Czeka, Wsiada, Jedzie, Staje }

        sealed class Pasazer
        {
            internal uint osoba;
            internal ushort skad, dokad;
            internal bool doKonca;            // wysiada razem z kierowcą
            internal bool toSchool, fromSchool;   // a kid on a school run by car
            internal Vector3 punkt, jezdnia;  // krawężnik i miejsce na pasie, gdzie auto staje (po niego albo żeby go wysadzić)
            internal float najblizej = float.MaxValue;
            internal Stan stan;
            internal uint od;
        }

        sealed class Kurs
        {
            internal uint kierowca;
            internal ushort auto, cel;
            internal uint od;
            internal bool zabral;             // ktoś już naprawdę wsiadł
            internal readonly List<Pasazer> ludzie = new List<Pasazer>(3);
        }

        struct Odc { internal int nr; internal uint pas; }

        static readonly List<Kurs> kursy = new List<Kurs>(71);
        // Kto dojechał do pracy cudzym autem: przy powrocie gra wyczarowałaby mu własne.
        static readonly HashSet<uint> bezAuta = new HashSet<uint>();
        // Odcinek trasy kierowcy → kolejność i pas. Jeden bufor, bo wszystko dzieje się na wątku symulacji.
        static readonly Dictionary<uint, Odc> trasa = new Dictionary<uint, Odc>();

        internal static int Kierowcow, ZPasazerem, Wspolpracownikow, Dzieci, Odebrani, Wysadzeni, Przepadlo;
        // Do okna statystyk: ludzie, którzy naprawdę wsiedli.
        internal static int Zabrali, DoPracy, ZPracyDoDomu, DzieciDoSzkoly, DzieciZeSzkoly;
        internal static int Aktywne => kursy.Count;
        internal static void Wyczysc()
        {
            kursy.Clear(); bezAuta.Clear();
            Zabrali = DoPracy = ZPracyDoDomu = DzieciDoSzkoly = DzieciZeSzkoly = 0;
            Kierowcow = ZPasazerem = Wspolpracownikow = Dzieci = Odebrani = Wysadzeni = Przepadlo = 0;
        }

        const int MaksPasazerow = 3, MaksPostojow = 2;
        const float ZasiegPracy = 120f, WyjdzPrzed = 300f, PodSzkole = 200f;

        internal static bool BezAuta(uint o) => bezAuta.Contains(o);
        internal static void Wrocil(uint o) => bezAuta.Remove(o);

        // Kierowca właśnie wsiadł (auto jeszcze stoi): dom → praca albo praca → dom.
        internal static void Rusza(uint kierowca, ref Citizen c, ref CitizenInstance p, ushort auto)
        {
            ushort cel = p.m_targetBuilding, dom = c.m_homeBuilding, praca = c.m_workBuilding;
            if (praca == 0 || dom == 0 || (c.m_flags & Citizen.Flags.Student) != 0) return;
            bool doPracy = cel == praca && p.m_sourceBuilding == dom;
            if (!doPracy && !(cel == dom && p.m_sourceBuilding == praca)) return;
            Kierowcow++;
            if (!ZbierzTrase(ref Gra.VM.m_vehicles.m_buffer[auto])) return;
            var k = new Kurs { kierowca = kierowca, auto = auto, cel = cel, od = Gra.SM.m_currentFrameIndex };
            int postoje = 0;
            if (Ustawienia.SzkolaWl) SzukajDzieci(k, ref c, doPracy, ref postoje);
            if (Ustawienia.DojazdyWl) SzukajZPracy(k, praca, doPracy, ref postoje);
            if (k.ludzie.Count == 0) return;
            ZPasazerem++;
            kursy.Add(k);
        }

        static bool ZbierzTrase(ref Vehicle v)
        {
            trasa.Clear();
            var pm = Gra.PM.m_pathUnits.m_buffer;
            var seg = Gra.NM.m_segments.m_buffer;
            uint u = v.m_path;
            int i = v.m_pathPositionIndex == 255 ? 0 : v.m_pathPositionIndex >> 1, nr = 0, straz = 0;
            while (u != 0 && straz++ < 2000)
            {
                int n = pm[u].m_positionCount;
                for (; i < n; i++)
                {
                    if (!pm[u].GetPosition(i, out var poz) || poz.m_segment == 0) return trasa.Count > 3;
                    var info = seg[poz.m_segment].Info;
                    if ((object)info == null || info.m_lanes == null || poz.m_lane >= info.m_lanes.Length) return trasa.Count > 3;
                    if ((info.m_lanes[poz.m_lane].m_laneType & (NetInfo.LaneType.Vehicle | NetInfo.LaneType.TransportVehicle)) == 0) return trasa.Count > 3;   // dalej już pieszo
                    nr++;
                    uint klucz = poz.m_segment;
                    if (!trasa.ContainsKey(klucz)) trasa[klucz] = new Odc { nr = nr, pas = PathManager.GetLaneID(poz) };
                }
                u = pm[u].m_nextPathUnit; i = 0;
            }
            return trasa.Count > 3;
        }

        // Czy budynek stoi przy trasie tak, że auto może przy nim bezpiecznie stanąć.
        static bool PrzyTrasie(ushort budynek, out Vector3 kraw, out Vector3 jezdnia)
        {
            kraw = jezdnia = default(Vector3);
            if (budynek == 0) return false;
            ushort s = Gra.BM.m_buildings.m_buffer[budynek].m_accessSegment;
            if (s == 0 || !trasa.TryGetValue(s, out var odc)) return false;
            kraw = Gra.PunktBudynku(budynek);
            // Szeroka ulica i dom po drugiej stronie: nikt nie będzie przez nią biegał do auta.
            return MoznaStanac(s, odc, kraw, out jezdnia) && Gra.OdlKw(kraw, jezdnia) < 13f * 13f;
        }

        // Czy auto może stanąć na tym odcinku w miejscu najbliższym punktu: nie autostrada, nie korek, nie skrzyżowanie.
        static bool MoznaStanac(ushort s, Odc odc, Vector3 punkt, out Vector3 jezdnia)
        {
            jezdnia = default(Vector3);
            if (odc.nr < 3 || odc.pas == 0) return false;
            ref NetSegment seg = ref Gra.NM.m_segments.m_buffer[s];
            var info = seg.Info;
            if (!info.m_hasPedestrianLanes || seg.m_trafficDensity > 70) return false;
            var ai = info.m_netAI as RoadBaseAI;
            if (ai == null || ai.m_highwayRules) return false;
            ref NetLane pas = ref Gra.NM.m_lanes.m_buffer[odc.pas];
            pas.GetClosestPosition(punkt, out jezdnia, out float gdzie);
            float dl = pas.m_length;
            return dl >= 40f && gdzie * dl >= 14f && (1f - gdzie) * dl >= 14f;
        }

        // Szkoła rzadko stoi dokładnie przy drodze do pracy: rodzic wysadza dziecko w najbliższym jej miejscu trasy.
        static bool BliskoTrasy(ushort szkola, out Vector3 punkt, out Vector3 jezdnia)
        {
            if (PrzyTrasie(szkola, out punkt, out jezdnia)) return true;
            punkt = Gra.PunktBudynku(szkola);
            float najblizej = PodSzkole * PodSzkole;
            bool jest = false;
            foreach (var o in trasa)
            {
                if (Gra.OdlKw(Gra.NM.m_segments.m_buffer[o.Key].m_middlePosition, punkt) > (PodSzkole + 150f) * (PodSzkole + 150f)) continue;
                if (!MoznaStanac((ushort)o.Key, o.Value, punkt, out var m)) continue;
                float d = Gra.OdlKw(m, punkt);
                if (d < najblizej) { najblizej = d; jezdnia = m; jest = true; }
            }
            return jest;
        }

        static void SzukajDzieci(Kurs k, ref Citizen c, bool doPracy, ref int postoje)
        {
            var cm = Gra.CM;
            uint dom = Gra.Gospodarstwo(k.kierowca, ref c);
            if (dom == 0) return;
            for (int i = 0; i < 5 && k.ludzie.Count < MaksPasazerow; i++)
            {
                uint o = cm.m_units.m_buffer[dom].GetCitizen(i);
                if (o == 0 || o == k.kierowca) continue;
                ref Citizen d = ref cm.m_citizens.m_buffer[o];
                var wiek = Citizen.GetAgeGroup(d.Age);
                if (wiek != Citizen.AgeGroup.Child && wiek != Citizen.AgeGroup.Teen) continue;
                ushort szkola = d.m_workBuilding;
                if (szkola == 0 || d.m_instance != 0 || Gra.Usluga(szkola) != ItemClass.Service.Education) continue;
                if (!Gra.Wolny(ref d, doPracy ? Citizen.Location.Home : Citizen.Location.Work) || Zajety(o) || !ZgodnoscRT.PoraSzkoly(o, doPracy)) continue;
                // Rano wystarczy w pobliżu szkoły. Po szkole dziecko czeka pod jej drzwiami, więc musi stać przy trasie.
                Vector3 kraw, jezdnia;
                if (doPracy ? !BliskoTrasy(szkola, out kraw, out jezdnia) : !PrzyTrasie(szkola, out kraw, out jezdnia)) continue;
                bool ten = TenSamPostoj(k, jezdnia);
                if (!ten && postoje >= MaksPostojow) continue;
                var p = new Pasazer { osoba = o, punkt = kraw, jezdnia = jezdnia };
                if (doPracy)
                {
                    if (!WsiadzPodBudynkiem(o, d.m_homeBuilding, szkola, k.auto)) continue;
                    p.skad = d.m_homeBuilding; p.dokad = szkola; p.toSchool = true; p.stan = Stan.Jedzie; DzieciDoSzkoly++; Zabral(k);
                }
                else { p.skad = szkola; p.dokad = d.m_homeBuilding; p.fromSchool = true; p.doKonca = true; }
                if (!ten) postoje++;
                k.ludzie.Add(p);
                Dzieci++;
            }
        }

        static void Zabral(Kurs k) { if (!k.zabral) { k.zabral = true; Zabrali++; } }

        // Ilu jedzie i czeka w tej chwili, do okna statystyk.
        // Podgląd do okna statystyk („Pokaż grupę”): kierowca i pasażerowie. Daleko = jeszcze w domu/pracy, czeka na sygnał.
        internal static void Widok(List<WidokGrupy> l, int maks, GroupFilter filter, long followed)
        {
            foreach (var k in kursy)
            {
                int n = k.ludzie.Count;
                if (n == 0) continue;
                bool takesKid = false, fetchesKid = false;
                foreach (var p in k.ludzie) { takesKid |= p.toSchool; fetchesKid |= p.fromSchool; }
                if (!Logika.KeepInView(Logika.Matches(filter, Logika.GrDojazd, takesKid, fetchesKid), Logika.Klucz(Logika.GrDojazd, k.kierowca), followed, l.Count, maks)) continue;
                var w = new WidokGrupy { rodzaj = Logika.GrDojazd, osoby = new uint[n + 1], role = new byte[n + 1], takesKid = takesKid, fetchesKid = fetchesKid };
                w.osoby[0] = k.kierowca; w.role[0] = WidokGrupy.Kierowca;
                for (int i = 0; i < n; i++)
                {
                    var p = k.ludzie[i];
                    w.osoby[i + 1] = p.osoba;
                    w.role[i + 1] = p.stan == Stan.Wsiada ? WidokGrupy.Wsiada : p.stan == Stan.Jedzie || p.stan == Stan.Staje ? WidokGrupy.WAucie : WidokGrupy.Czeka;
                }
                l.Add(w);
            }
        }

        internal static void Policz(out int kierowcy, out int doPracy, out int zPracy, out int czekaja, out int doSzkoly, out int zeSzkoly)
        {
            kierowcy = doPracy = zPracy = czekaja = doSzkoly = zeSzkoly = 0;
            var ob = Gra.CM.m_citizens.m_buffer;
            foreach (var k in kursy)
            {
                bool ktos = false;
                foreach (var p in k.ludzie)
                {
                    if (p.stan == Stan.Daleko) continue;
                    if (p.stan == Stan.Czeka || p.stan == Stan.Wsiada) { czekaja++; continue; }
                    ktos = true;
                    bool uczen = Gra.Usluga(ob[p.osoba].m_workBuilding) == ItemClass.Service.Education && Citizen.GetAgeGroup(ob[p.osoba].Age) <= Citizen.AgeGroup.Teen;
                    bool doDomu = p.dokad == ob[p.osoba].m_homeBuilding;
                    if (uczen) { if (doDomu) zeSzkoly++; else doSzkoly++; } else if (doDomu) zPracy++; else doPracy++;
                }
                if (ktos) kierowcy++;
            }
        }

        static bool TenSamPostoj(Kurs k, Vector3 m)
        {
            foreach (var p in k.ludzie) if (Gra.OdlKw(p.jezdnia, m) < 64f) return true;
            return false;
        }

        // Ludzie z tej samej pracy albo z budynku obok, którzy i tak wyciągnęliby własne auto.
        static void SzukajZPracy(Kurs k, ushort praca, bool doPracy, ref int postoje)
        {
            var bm = Gra.BM;
            Vector3 pp = bm.m_buildings.m_buffer[praca].m_position;
            ZPracy(k, praca, doPracy, ref postoje);
            if (!Ustawienia.SasiednieWl) return;
            int res = (int)Mathf.Sqrt(bm.m_buildingGrid.Length);
            int x0 = Komorka(pp.x - ZasiegPracy, res), x1 = Komorka(pp.x + ZasiegPracy, res), z0 = Komorka(pp.z - ZasiegPracy, res), z1 = Komorka(pp.z + ZasiegPracy, res);
            int sprawdzone = 0;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    ushort b = bm.m_buildingGrid[z * res + x];
                    int straz = 0;
                    while (b != 0 && straz++ < 65536)
                    {
                        if (k.ludzie.Count >= MaksPasazerow || sprawdzone >= 40) return;
                        ref Building bb = ref bm.m_buildings.m_buffer[b];
                        if (b != praca && bb.m_citizenUnits != 0 && Gra.OdlKw(bb.m_position, pp) < ZasiegPracy * ZasiegPracy)
                        {
                            var s = Gra.Usluga(b);
                            if (s != ItemClass.Service.Residential && s != ItemClass.Service.Education) { sprawdzone++; ZPracy(k, b, doPracy, ref postoje); }
                        }
                        b = bb.m_nextGridBuilding;
                    }
                }
        }

        internal static int Komorka(float w, int res) => Mathf.Clamp((int)(w / 64f + res * 0.5f), 0, res - 1);

        static void ZPracy(Kurs k, ushort budynek, bool doPracy, ref int postoje)
        {
            var cm = Gra.CM;
            uint u = Gra.BM.m_buildings.m_buffer[budynek].m_citizenUnits;
            int straz = 0;
            while (u != 0 && straz++ < 4000)
            {
                if ((cm.m_units.m_buffer[u].m_flags & CitizenUnit.Flags.Work) != 0)
                    for (int i = 0; i < 5; i++)
                    {
                        if (k.ludzie.Count >= MaksPasazerow) return;
                        uint o = cm.m_units.m_buffer[u].GetCitizen(i);
                        if (o == 0 || o == k.kierowca) continue;
                        ref Citizen d = ref cm.m_citizens.m_buffer[o];
                        if (d.m_instance != 0 || d.m_workBuilding != budynek || (d.m_flags & Citizen.Flags.Student) != 0) continue;
                        if (!Gra.Wolny(ref d, doPracy ? Citizen.Location.Home : Citizen.Location.Work)) continue;
                        if (!doPracy && d.m_parkedVehicle != 0) continue;              // własne auto stoi pod pracą – wróci nim
                        if (!ZgodnoscRT.TaSamaZmiana(k.kierowca, o, doPracy)) continue;
                        if (!Gra.JezdziAutem(o, ref d) || !Gra.Zgoda(o, Ustawienia.SzansaDojazdu)) continue;
                        if (!PrzyTrasie(d.m_homeBuilding, out var kraw, out var jezdnia) || Zajety(o)) continue;
                        bool ten = TenSamPostoj(k, jezdnia);
                        if (!ten && postoje >= MaksPostojow) continue;
                        var p = new Pasazer { osoba = o, punkt = kraw, jezdnia = jezdnia };
                        if (doPracy) { p.skad = d.m_homeBuilding; p.dokad = budynek; p.doKonca = true; }
                        else
                        {
                            if (!WsiadzPodBudynkiem(o, budynek, d.m_homeBuilding, k.auto)) continue;
                            p.skad = budynek; p.dokad = d.m_homeBuilding; p.stan = Stan.Jedzie; ZPracyDoDomu++; Zabral(k);
                            bezAuta.Remove(o);
                        }
                        if (!ten) postoje++;
                        k.ludzie.Add(p);
                        Wspolpracownikow++;
                    }
                u = cm.m_units.m_buffer[u].m_nextUnit;
            }
        }

        static bool Zajety(uint o)
        {
            foreach (var k in kursy) foreach (var p in k.ludzie) if (p.osoba == o) return true;
            return false;
        }

        internal static bool AutoPod(ushort budynek, ushort auto)
        {
            ref Vehicle v = ref Gra.VM.m_vehicles.m_buffer[auto];
            return (v.m_flags & Vehicle.Flags.Stopped) != 0 && Gra.WolneMiejsca(auto) != 0
                && Gra.OdlKw(v.GetLastFramePosition(), Gra.PunktBudynku(budynek)) < 40f * 40f;
        }

        // Wychodzi z budynku i od razu idzie do auta, które stoi pod drzwiami.
        internal static bool WsiadzPodBudynkiem(uint o, ushort skad, ushort dokad, ushort auto)
        {
            if (!AutoPod(skad, auto) || !Gra.NowaPostac(o, skad, dokad, out ushort id)) return false;
            ref CitizenInstance p = ref Gra.CM.m_instances.m_buffer[id];
            p.Spawn(id);
            if (Gra.Wsiadaj(o, auto)) return true;
            Gra.TrasaPieszo(id, ref p);
            return false;
        }

        // Każdy kurs co 4 klatki.
        internal static void Krok(uint klatka)
        {
            int i = 0;
            while (i < kursy.Count)
            {
                var k = kursy[i];
                if (((k.kierowca ^ klatka) & 3) != 0 || KrokKursu(k, klatka)) { i++; continue; }
                kursy[i] = kursy[kursy.Count - 1];
                kursy.RemoveAt(kursy.Count - 1);
            }
        }

        static bool KrokKursu(Kurs k, uint klatka)
        {
            bool jedzie = Gra.CM.m_citizens.m_buffer[k.kierowca].m_vehicle == k.auto && Gra.Prowadzi(k.kierowca, k.auto) && klatka - k.od < 60000u;
            if (!jedzie)
            {
                foreach (var p in k.ludzie) PoKursie(p, k);
                return false;
            }
            ref Vehicle v = ref Gra.VM.m_vehicles.m_buffer[k.auto];
            Vector3 pa = v.GetLastFramePosition();
            float predkosc = v.GetLastFrameVelocity().magnitude;
            float hamowanie = Mathf.Max(0.05f, v.Info.m_braking);
            float droga = 0.5f * predkosc * (predkosc / hamowanie + 1f) + predkosc + 2f;   // droga hamowania + jeden krok auta
            for (int i = k.ludzie.Count - 1; i >= 0; i--)
                if (!KrokPasazera(k, k.ludzie[i], ref v, pa, predkosc, droga, klatka)) k.ludzie.RemoveAt(i);
            return k.ludzie.Count > 0;
        }

        static bool KrokPasazera(Kurs k, Pasazer p, ref Vehicle v, Vector3 pa, float predkosc, float droga, uint klatka)
        {
            var cm = Gra.CM;
            ref Citizen c = ref cm.m_citizens.m_buffer[p.osoba];
            ushort id = c.m_instance;
            float d = Mathf.Sqrt(Gra.OdlKw(pa, p.jezdnia));
            if (d < p.najblizej) p.najblizej = d;
            bool minal = p.najblizej < 60f && d > p.najblizej + 25f;

            if (p.stan == Stan.Daleko)
            {
                if (minal) return false;
                if (d > WyjdzPrzed) return true;
                // Dopiero teraz wychodzi: nie stoi długo na ulicy, a do tej chwili mógł sam zmienić plany.
                var gdzie = p.dokad == c.m_homeBuilding ? Citizen.Location.Work : Citizen.Location.Home;
                if (id != 0 || !Gra.Wolny(ref c, gdzie) || Gra.WolneMiejsca(k.auto) == 0 || !Gra.DzialaBudynek(p.dokad)) return false;
                if (!Gra.NowaPostac(p.osoba, p.skad, p.dokad, out id)) return false;
                ref CitizenInstance n = ref cm.m_instances.m_buffer[id];
                n.Spawn(id);
                c.SetVehicle(p.osoba, k.auto, 0u);
                if (c.m_vehicle != k.auto) { Gra.TrasaPieszo(id, ref n); return false; }
                // Czeka jak na taksówkę; miejsce w aucie już ma, więc gra nie zamawia mu taksówki (HumanAI.SimulationStep).
                n.m_flags |= CitizenInstance.Flags.WaitingTaxi;
                n.m_targetPos = new Vector4(p.punkt.x, p.punkt.y, p.punkt.z, 1f);
                p.stan = Stan.Czeka; p.od = klatka;
                return true;
            }

            if (id == 0 || c.m_vehicle != k.auto) return false;      // zniknął albo gra sama go wysadziła
            ref CitizenInstance x = ref cm.m_instances.m_buffer[id];
            if (x.m_targetBuilding != p.dokad)                       // gra zmieniła mu plany
            {
                if (p.stan == Stan.Czeka) { c.SetVehicle(p.osoba, 0, 0u); Gra.TrasaPieszo(id, ref x); }
                return false;
            }
            switch (p.stan)
            {
                case Stan.Czeka:
                    bool naMiejscu = (x.m_flags & CitizenInstance.Flags.Character) != 0 && Gra.OdlKw(x.GetLastFramePosition(), p.punkt) < 64f;
                    if (d <= droga && naMiejscu)
                    {
                        v.m_flags |= Vehicle.Flags.Stopped;
                        v.m_waitCounter = 0;
                        Gra.Wsiadaj(p.osoba, k.auto);
                        p.stan = Stan.Wsiada; p.od = klatka;
                        return true;
                    }
                    if (!minal && klatka - p.od < 6000u) return true;
                    SamDalej(p.osoba, p.dokad);
                    return false;

                case Stan.Wsiada:
                    if ((x.m_flags & CitizenInstance.Flags.EnteringVehicle) == 0)
                    {
                        Odebrani++; Zabral(k);
                        if (p.dokad == c.m_workBuilding) { bezAuta.Add(p.osoba); DoPracy++; } else DzieciZeSzkoly++;   // po pracy dorośli wsiadają pod budynkiem, więc tu wraca tylko dziecko
                        p.stan = Stan.Jedzie;
                        return true;
                    }
                    if (klatka - p.od < 900u) return true;
                    SamDalej(p.osoba, p.dokad);                      // nie może dojść do drzwi – auto nie będzie blokować ulicy
                    return false;

                case Stan.Jedzie:
                    if (p.doKonca || minal || d > droga) return true;   // minął miejsce: wysiądzie z kierowcą i dojdzie
                    if ((x.m_flags & CitizenInstance.Flags.EnteringVehicle) != 0) return true;
                    v.m_flags |= Vehicle.Flags.Stopped;
                    v.m_waitCounter = 0;
                    p.stan = Stan.Staje; p.od = klatka;
                    return true;

                default:                                             // Staje
                    if (predkosc > 0.2f && klatka - p.od < 300u) { v.m_flags |= Vehicle.Flags.Stopped; v.m_waitCounter = 0; return true; }
                    Gra.Wysadz(p.osoba, v.GetClosestDoorPosition(p.punkt, VehicleInfo.DoorType.Exit));
                    Wysadzeni++;
                    return false;
            }
        }

        // Kierowca go nie zabrał: jedzie po swojemu jak w zwykłej grze (SetTarget wolno dać mu własne auto).
        static void SamDalej(uint osoba, ushort dokad)
        {
            Przepadlo++;
            ref Citizen c = ref Gra.CM.m_citizens.m_buffer[osoba];
            ushort i = c.m_instance;
            c.SetVehicle(osoba, 0, 0u);
            if (i == 0) return;
            ref CitizenInstance x = ref Gra.CM.m_instances.m_buffer[i];
            x.m_flags &= ~(CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.EnteringVehicle | CitizenInstance.Flags.BoredOfWaiting);
            x.m_waitCounter = 0;
            Vector3 tu = x.GetLastFramePosition();
            x.m_targetPos = new Vector4(tu.x, tu.y, tu.z, 1f);
            x.Info.m_citizenAI.SetTarget(i, ref x, dokad);
        }

        // Kierowca dojechał albo auto zniknęło.
        static void PoKursie(Pasazer p, Kurs k)
        {
            ref Citizen c = ref Gra.CM.m_citizens.m_buffer[p.osoba];
            ushort i = c.m_instance;
            if (i == 0 || p.stan == Stan.Daleko) return;
            ref CitizenInstance x = ref Gra.CM.m_instances.m_buffer[i];
            if (!Gra.Jest(ref x) || x.m_targetBuilding != p.dokad) return;
            if ((x.m_flags & CitizenInstance.Flags.WaitingTaxi) != 0) { SamDalej(p.osoba, p.dokad); return; }
            // Gra dała mu dalszą trasę kierowcy (do budynku kierowcy). Gdy idzie gdzie indziej, potrzebuje własnej.
            if (c.m_vehicle == 0 && p.dokad != k.cel) Gra.TrasaPieszo(i, ref x);
        }

        // Po wczytaniu: ktoś mógł zostać w zapisie w trakcie czekania na auto (kursów nie zapisujemy w mieście).
        internal static void PoWczytaniu()
        {
            var cm = Gra.CM;
            var b = cm.m_instances.m_buffer;
            for (int i = 1; i < b.Length; i++)
            {
                if (!Gra.Jest(ref b[i]) || (b[i].m_flags & CitizenInstance.Flags.WaitingTaxi) == 0) continue;
                uint o = b[i].m_citizen;
                if (o == 0) continue;
                ushort auto = cm.m_citizens.m_buffer[o].m_vehicle;
                if (auto == 0 || !(Gra.VM.m_vehicles.m_buffer[auto].Info?.m_vehicleAI is PassengerCarAI)) continue;
                SamDalej(o, b[i].m_targetBuilding);
            }
            Przepadlo = 0;
        }

#if TEST
        internal static bool Miejsce(string stan, int nr, out Vector3 m)
        {
            m = Vector3.zero;
            foreach (var k in kursy) foreach (var p in k.ludzie)
                if (p.stan.ToString() == stan && nr-- == 0) { m = stan == "Czeka" ? p.punkt : Gra.VM.m_vehicles.m_buffer[k.auto].GetLastFramePosition(); return true; }
            return false;
        }

        internal static string Opis()
        {
            string t = " kursy:";
            for (int i = 0; i < kursy.Count && i < 25; i++)
            {
                Vector3 m = Gra.VM.m_vehicles.m_buffer[kursy[i].auto].GetLastFramePosition();
                t += " auto" + kursy[i].auto + "@" + (int)m.x + "," + (int)m.z;
                foreach (var p in kursy[i].ludzie) t += "/" + p.stan + "@" + (int)p.punkt.x + "," + (int)p.punkt.z;
            }
            return t;
        }
#endif
    }
}
