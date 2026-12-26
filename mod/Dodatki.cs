using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether
{
    // Małe dzieci nie chodzą same po mieście, a ktoś dorosły z domu idzie po nie do szkoły.
    internal static class Dzieci
    {
        struct Odbior { internal uint dorosly, od; }
        static readonly Dictionary<uint, Odbior> odbiory = new Dictionary<uint, Odbior>();   // dziecko → kto po nie idzie
        static readonly HashSet<uint> idaPo = new HashSet<uint>();                           // dorośli w drodze po dziecko

        internal static int Zatrzymane, Zawrocone, Wyslani, OdebranePieszo;
        internal static void Wyczysc() { odbiory.Clear(); idaPo.Clear(); Zatrzymane = Zawrocone = Wyslani = OdebranePieszo = 0; }

        internal const float Podworko = 150f;
        const float NajdalejPieszo = 1500f;
        const uint Cierpliwosc = 30000u;

        internal static bool IdziePo(uint dorosly) => idaPo.Contains(dorosly);
        internal static void Zakoncz(uint dorosly) => idaPo.Remove(dorosly);

        // Dziecko wyszło i nikt dorosły z nim nie idzie.
        internal static void Samo(uint o, ref Citizen c, ref CitizenInstance p, bool zDomu, Vector3 tu)
        {
            ushort cel = p.m_targetBuilding, dom = c.m_homeBuilding, szkola = c.m_workBuilding;
            if (cel == szkola) return;                            // do szkoły iść musi, nawet gdy w domu nikogo nie ma
            if (cel == dom)
            {
                if (Ustawienia.SzkolaWl && szkola != 0 && Gra.Usluga(szkola) == ItemClass.Service.Education
                    && Gra.OdlKw(tu, Gra.BM.m_buildings.m_buffer[szkola].m_position) < 150f * 150f) Odbierz(o, ref c, szkola);
                return;
            }
            if (!Ustawienia.DzieciWl || Gra.Usluga(cel) == ItemClass.Service.HealthCare) return;
            Vector3 d = Gra.BM.m_buildings.m_buffer[dom].m_position;
            if (Gra.OdlKw(d, Gra.BM.m_buildings.m_buffer[cel].m_position) < Podworko * Podworko) return;
            if (zDomu)
            {
                // Zostaje w domu. Gra dopisała już zakupy przy wyjściu (ResidentAI.StartTransfer) – cofamy, bo ich nie będzie.
                if (Gra.Usluga(cel) == ItemClass.Service.Commercial)
                {
                    uint g = Gra.Gospodarstwo(o, ref c);
                    if (g != 0) { ref CitizenUnit u = ref Gra.CM.m_units.m_buffer[g]; u.m_goods = (ushort)Mathf.Max(0, u.m_goods - 100); }
                }
                c.SetVisitplace(o, 0, 0u);
                Wroc(ref c, Citizen.Location.Home);
                Zatrzymane++;
                return;
            }
            // Jest w szkole albo w parku i chce iść dalej w miasto: wraca do domu.
            ushort id = c.m_instance;
            c.SetVisitplace(o, 0, 0u);
            Gra.UstawCel(id, ref p, dom);
            Gra.TrasaPieszo(id, ref p);
            Zawrocone++;
        }

        static void Wroc(ref Citizen c, Citizen.Location gdzie)
        {
            ushort id = c.m_instance;
            c.CurrentLocation = gdzie;
            Gra.CM.ReleaseCitizenInstance(id);
        }

        // Dziecko czeka w szkole, a dorosły z domu po nie wychodzi. Razem wracają przez Rodziny (Rodzaj.Powrot).
        static void Odbierz(uint o, ref Citizen c, ushort szkola)
        {
            var cm = Gra.CM;
            uint klatka = Gra.SM.m_currentFrameIndex;
            // Stary wpis (np. dziecko zabrało wtedy auto) nie blokuje dzisiejszego odbioru.
            if (odbiory.TryGetValue(o, out var juz) && klatka - juz.od < 2 * Cierpliwosc)
            {
                ushort i = cm.m_citizens.m_buffer[juz.dorosly].m_instance;
                if (klatka - juz.od < Cierpliwosc && idaPo.Contains(juz.dorosly) && i != 0 && cm.m_instances.m_buffer[i].m_targetBuilding == szkola)
                {
                    Wroc(ref c, Citizen.Location.Work);
                    return;
                }
                odbiory.Remove(o);
                idaPo.Remove(juz.dorosly);
                return;                                           // nikt nie dotarł – idzie samo
            }
            Vector3 d = Gra.BM.m_buildings.m_buffer[c.m_homeBuilding].m_position, s = Gra.BM.m_buildings.m_buffer[szkola].m_position;
            float odl = Gra.OdlKw(d, s);
            if (odl < 100f * 100f || odl > NajdalejPieszo * NajdalejPieszo || !Gra.DzialaBudynek(szkola)) return;
            uint dom = Gra.Gospodarstwo(o, ref c);
            if (dom == 0) return;
            for (int i = 0; i < 5; i++)
            {
                uint a = cm.m_units.m_buffer[dom].GetCitizen(i);
                if (a == 0 || a == o) continue;
                ref Citizen k = ref cm.m_citizens.m_buffer[a];
                if (k.m_instance != 0 || k.m_homeBuilding != c.m_homeBuilding || !Gra.Dorosly(ref k) || !Gra.Wolny(ref k, Citizen.Location.Home) || !ZgodnoscRT.MozeWyjsc(a)) continue;
                if (!Gra.NowaPostac(a, k.m_homeBuilding, szkola, out ushort id)) return;
                if (!Gra.TrasaPieszo(id, ref cm.m_instances.m_buffer[id])) return;
                odbiory[o] = new Odbior { dorosly = a, od = klatka };
                idaPo.Add(a);
                Rodziny.PoDziecko(o, a, szkola);
                Wroc(ref c, Citizen.Location.Work);
                Wyslani++;
                return;
            }
        }

        internal static void Odebrane(uint dziecko) { odbiory.Remove(dziecko); OdebranePieszo++; }
    }

    // Wracając z pracy, wstępuje do sklepu przy domu, zanim w domu zabraknie towaru i ktoś musiałby jechać osobno.
    internal static class Zakupy
    {
        internal static int PoPracy, BezSklepu;
        internal static void Wyczysc() { PoPracy = BezSklepu = 0; }

        // Gra wysyła kogoś na zakupy poniżej 200 (ResidentAI.SimulationStep); my trochę wcześniej.
        const int Malo = 300;
        const float PrzyDomu = 320f;

        // Trasa do domu dopiero się liczy, więc zmiana celu jest niewidoczna i zastępuje tamtą trasę.
        internal static bool PoDrodze(uint o, ref Citizen c, ref CitizenInstance p)
        {
            if (!Gra.Dorosly(ref c) || (c.m_flags & Citizen.Flags.Student) != 0 || c.CurrentLocation != Citizen.Location.Moving) return false;
            uint dom = Gra.Gospodarstwo(o, ref c);
            if (dom == 0 || Gra.CM.m_units.m_buffer[dom].m_goods >= Malo) return false;
            ushort sklep = Znajdz(c.m_workBuilding, c.m_homeBuilding);
            if (sklep == 0) { BezSklepu++; return false; }
            c.SetVisitplace(o, sklep, 0u);
            if (c.m_visitBuilding != sklep) { c.SetVisitplace(o, 0, 0u); return false; }
            ref CitizenUnit u = ref Gra.CM.m_units.m_buffer[dom];
            u.m_goods += 100;                                     // tyle samo, ile dopisuje gra przy wyjściu do sklepu
            for (int i = 0; i < 5; i++)
            {
                uint k = u.GetCitizen(i);
                if (k != 0) Gra.CM.m_citizens.m_buffer[k].m_flags &= ~Citizen.Flags.NeedGoods;
            }
            ushort id = c.m_instance;
            if (Przejazdy.BezAuta(o))
            {
                Przejazdy.Wrocil(o);
                Gra.UstawCel(id, ref p, sklep);
                Gra.TrasaPieszo(id, ref p);
            }
            else
            {
                Gra.ZwolnijTrase(ref p);
                p.Info.m_citizenAI.SetTarget(id, ref p, sklep);
            }
            PoPracy++;
            return true;
        }

        static ushort Znajdz(ushort praca, ushort dom)
        {
            var bm = Gra.BM;
            Vector3 a = bm.m_buildings.m_buffer[praca].m_position, b = bm.m_buildings.m_buffer[dom].m_position;
            float prosto = Mathf.Sqrt(Gra.OdlKw(a, b)), najmniej = prosto * 0.2f + 100f;   // tyle drogi może nadłożyć
            int res = (int)Mathf.Sqrt(bm.m_buildingGrid.Length);
            int x0 = Przejazdy.Komorka(b.x - PrzyDomu, res), x1 = Przejazdy.Komorka(b.x + PrzyDomu, res);
            int z0 = Przejazdy.Komorka(b.z - PrzyDomu, res), z1 = Przejazdy.Komorka(b.z + PrzyDomu, res);
            ushort wynik = 0;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    ushort s = bm.m_buildingGrid[z * res + x];
                    int straz = 0;
                    while (s != 0 && straz++ < 65536)
                    {
                        ref Building bb = ref bm.m_buildings.m_buffer[s];
                        if (bb.m_citizenUnits != 0 && Gra.Usluga(s) == ItemClass.Service.Commercial && Gra.DzialaBudynek(s))
                        {
                            float nadklada = Mathf.Sqrt(Gra.OdlKw(a, bb.m_position)) + Mathf.Sqrt(Gra.OdlKw(bb.m_position, b)) - prosto;
                            if (nadklada < najmniej)
                            {
                                bb.Info.m_buildingAI.GetMaterialAmount(s, ref bb, TransferManager.TransferReason.Shopping, out int jest, out _);
                                if (jest >= 500) { najmniej = nadklada; wynik = s; }
                            }
                        }
                        s = bb.m_nextGridBuilding;
                    }
                }
            return wynik;
        }
    }

    // Turyści, którzy są w tym samym miejscu, łączą się w grupki 2–4 osób i dalej zwiedzają razem, także wyjeżdżają razem.
    internal static class Turysci
    {
        static readonly Dictionary<uint, uint> grupa = new Dictionary<uint, uint>();   // turysta → numer grupy
        static readonly List<uint> chetni = new List<uint>(4);
        internal static int Wycieczek, Osob;
        internal static void Wyczysc() { grupa.Clear(); Wycieczek = Osob = 0; }

        internal static void Wychodzi(uint lider, ref Citizen c, ref CitizenInstance p)
        {
            ushort cel = p.m_targetBuilding;
            bool wyjazd = (c.m_flags & Citizen.Flags.DummyTraffic) != 0;
            uint nr;
            bool ma = grupa.TryGetValue(lider, out nr);
            if (wyjazd) { if (!ma) return; }
            else if (cel != c.m_visitBuilding || !Gra.DzialaBudynek(cel) || (!ma && !Gra.Zgoda(lider, Ustawienia.SzansaTurystow))) return;

            Vector3 tu = p.GetLastFramePosition();
            var bm = Gra.BM;
            ushort skad = p.m_sourceBuilding;                     // przy dalszym zwiedzaniu bywa stary
            if (skad == 0 || Gra.OdlKw(tu, bm.m_buildings.m_buffer[skad].m_position) > 150f * 150f)
                skad = bm.FindBuilding(tu, 100f, ItemClass.Service.None, ItemClass.SubService.None, Building.Flags.Created | Building.Flags.Active, Building.Flags.Deleted);
            if (skad == 0 || skad == cel) return;

            var cm = Gra.CM;
            int brak = ma ? 3 : 1 + (int)(lider % 3u);            // nowa grupa ma 2–4 osoby, istniejąca idzie w komplecie
            chetni.Clear();
            uint u = bm.m_buildings.m_buffer[skad].m_citizenUnits;
            int straz = 0;
            while (u != 0 && straz++ < 2000 && chetni.Count < brak)
            {
                if ((cm.m_units.m_buffer[u].m_flags & CitizenUnit.Flags.Visit) != 0)
                    for (int i = 0; i < 5 && chetni.Count < brak; i++)
                    {
                        uint o = cm.m_units.m_buffer[u].GetCitizen(i);
                        if (o == 0 || o == lider || !Wolny(ref cm.m_citizens.m_buffer[o], skad) || Rodziny.WGrupie(o)) continue;
                        bool inny = grupa.TryGetValue(o, out uint jego);
                        if (ma ? !inny || jego != nr
                               : inny || cm.m_citizens.m_buffer[o].WealthLevel != c.WealthLevel || !Gra.Zgoda(o, Ustawienia.SzansaTurystow)) continue;
                        chetni.Add(o);
                    }
                u = cm.m_units.m_buffer[u].m_nextUnit;
            }
            if (wyjazd) grupa.Remove(lider);
            else if (ma && chetni.Count == 0) grupa.Remove(lider);   // został sam – przy następnym wyjściu może dołączyć do innych
            if (chetni.Count == 0 || !Rodziny.WspolnaTrasa(ref p, cel)) return;
            bool car = ChildTourists.HasCarLane(p.m_path, p.m_pathPositionIndex);
            if (!Logika.MayShareRoute(Citizen.GetAgeGroup(c.Age) == Citizen.AgeGroup.Child, car)) return;   // the child leader gets a walking route first
            if (!ma) nr = lider;

            int n = 0;
            for (int i = 0; i < chetni.Count; i++)
            {
                uint o = chetni[i];
                ref Citizen k = ref cm.m_citizens.m_buffer[o];
                if (!Logika.MayShareRoute(Citizen.GetAgeGroup(k.Age) == Citizen.AgeGroup.Child, car)) continue;
                if (!wyjazd)
                {
                    k.SetVisitplace(o, cel, 0u);
                    if (k.m_visitBuilding != cel) { k.SetVisitplace(o, skad, 0u); continue; }
                }
                if (!Rodziny.Dolacz(o, ref k, ref p, skad, cel, tu, i + 1))
                {
                    if (!wyjazd) k.SetVisitplace(o, skad, 0u);
                    continue;
                }
                if (wyjazd)
                {
                    k.m_flags |= Citizen.Flags.DummyTraffic;      // jak TouristAI.StartTransfer przy LeaveCity
                    k.SetVisitplace(o, 0, 0u);
                    k.SetHotel(o, 0, 0u);
                    grupa.Remove(o);
                }
                else grupa[o] = nr;
                Rodziny.DodajTuryste(lider, o, cel);
                n++;
            }
            if (n == 0) return;
            if (!wyjazd) grupa[lider] = nr;
            Wycieczek++; Osob += n;
        }

        static bool Wolny(ref Citizen k, ushort gdzie)
        {
            const Citizen.Flags zle = Citizen.Flags.DummyTraffic | Citizen.Flags.MovingIn | Citizen.Flags.Evacuating;
            return (k.m_flags & (Citizen.Flags.Created | Citizen.Flags.Tourist)) == (Citizen.Flags.Created | Citizen.Flags.Tourist) && (k.m_flags & zle) == 0
                && k.CurrentLocation == Citizen.Location.Visit && k.m_visitBuilding == gdzie && k.m_vehicle == 0
                && !k.Dead && !k.Sick && !k.Arrested && !k.Collapsed;
        }
    }
}
