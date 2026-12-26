using System;
using System.Diagnostics;
using ICities;
using Debug = UnityEngine.Debug;

namespace BetterTogether
{
    // Przegląd postaci po trochu: każda raz na 16 klatek. Wyłapuje ludzi, którzy właśnie wychodzą albo wsiedli do auta.
    public sealed class Przeglad : ThreadingExtensionBase
    {
        static uint[] widziane = new uint[0];        // podpis ostatnio obsłużonej podróży danej postaci
        const uint Czeka = 2u;                       // czeka na trasę i został już sprawdzony
        static volatile bool gotowy;
        static bool zepsuty;
        static long czas, klatek, najdluzej;
        static readonly Stopwatch zegar = new Stopwatch();

        internal static void PoWczytaniu()
        {
            widziane = new uint[Gra.CM.m_instances.m_buffer.Length];
            WyczyscWszystko();
            ZgodnoscRT.Sprawdz();
            czas = klatek = najdluzej = 0;
            zepsuty = !Gra.Przygotuj();
            if (zepsuty) { Debug.LogError("[Better Together] brak CitizenAI.StartPathFind – mod nieaktywny"); return; }
            Statystyki.Start();
            Gra.SM.AddAction(() =>
            {
                try { Przejazdy.PoWczytaniu(); gotowy = true; }
                catch (Exception e) { zepsuty = true; Debug.LogError("[Better Together] " + e); }
            });
        }

        internal static void Koniec() { gotowy = false; Statystyki.Koniec(); WyczyscWszystko(); }

        static void WyczyscWszystko() { Rodziny.Wyczysc(); Przejazdy.Wyczysc(); Dzieci.Wyczysc(); Zakupy.Wyczysc(); Turysci.Wyczysc(); Ruch.Wyczysc(); ModApi.Clear(); ChildTourists.Clear(); }

        public override void OnAfterSimulationFrame()
        {
            if (!gotowy || zepsuty) return;
            zegar.Reset(); zegar.Start();
            try
            {
                uint klatka = Gra.SM.m_currentFrameIndex;
                Przejazdy.Krok(klatka); Etap(0);
                ChildTourists.Step(klatka); Rodziny.Krok(klatka); Rodziny.Szyk(klatka); Ruch.Krok(klatka); Etap(1);
                Postacie(klatka); Etap(2);
            }
            catch (Exception e) { zepsuty = true; ModApi.Clear(); Debug.LogError("[Better Together] błąd, mod wyłączony do końca gry: " + e); }
            zegar.Stop();
            czas += zegar.ElapsedTicks; klatek++;
            if (zegar.ElapsedTicks > najdluzej) najdluzej = zegar.ElapsedTicks;
        }

        // Ile czasu bierze która część (tylko wersja testowa): kursy, grupy, przegląd, w tym wyjścia, zakupy i szukanie pasażerów.
        internal static readonly long[] Czesci = new long[6], Szczyt = new long[6];
        internal static void Zeruj() { czas = klatek = najdluzej = 0; Array.Clear(Czesci, 0, 6); Array.Clear(Szczyt, 0, 6); }
        static long start;
        [Conditional("TEST")] static void Etap(int n) { long t = zegar.ElapsedTicks, d = t - (n == 0 ? 0 : start); start = t; Czesci[n] += d; if (d > Szczyt[n]) Szczyt[n] = d; }
        static long wejscie;
        [Conditional("TEST")] static void Wejscie() => wejscie = zegar.ElapsedTicks;
        [Conditional("TEST")] static void Wyjscie(int n) { long d = zegar.ElapsedTicks - wejscie; Czesci[n] += d; if (d > Szczyt[n]) Szczyt[n] = d; }
        internal static string Czasy()
        {
            string[] n = { "kursy", "grupy", "przegląd razem", "– wyjścia", "– zakupy", "– pasażerowie" };
            string t = "czas/klatkę:";
            for (int i = 0; i < 6; i++) t += " " + n[i] + " " + (klatek == 0 ? 0 : Czesci[i] * 1e6 / Stopwatch.Frequency / klatek).ToString("0") + " µs (najw. " + (Szczyt[i] * 1e3 / Stopwatch.Frequency).ToString("0.0") + " ms)";
            return t;
        }

        static void Postacie(uint klatka)
        {
            var cm = Gra.CM;
            var b = cm.m_instances.m_buffer;
            if (widziane.Length < b.Length) Array.Resize(ref widziane, b.Length);
            var w = widziane; var ob = cm.m_citizens.m_buffer;   // lokalnie: pole statyczne w pętli kosztuje w Mono
            const CitizenInstance.Flags zle = CitizenInstance.Flags.Deleted | CitizenInstance.Flags.TargetIsNode | CitizenInstance.Flags.OnTour
                | CitizenInstance.Flags.HangAround | CitizenInstance.Flags.Blown | CitizenInstance.Flags.Floating;
            // Ciągły kawałek tablicy, nie co szesnasta postać: pamięć czyta się wtedy po kolei (wcześniej ok. 0,45 ms na klatkę).
            // Kawałek o jedną klatkę PRZED krokiem gry (CitizenManager idzie tak samo, szesnastkami tablicy): po jej kroku trasa jest
            // zwykle już przydzielona i za późno na zmianę celu (zakupy po drodze).
            int czesc = (b.Length + 15) >> 4, od = (int)((klatka + 1) & 15) * czesc, kon = Math.Min(b.Length, od + czesc);
            for (int i = od; i < kon; i++)
            {
                ref CitizenInstance p = ref b[i];
                if ((p.m_flags & CitizenInstance.Flags.Created) == 0) { if (w[i] != 0) w[i] = 0; continue; }
                if ((p.m_flags & zle) != 0) continue;
                if (w[i] != 0)
                {
                    // Obsłużony: nową podróż zapowiada liczenie trasy, a wsiadanie do auta flaga EnteringVehicle. Resztę sprawdzamy rzadziej,
                    // bo odczyt mieszkańca to za każdym razem skok w inne miejsce pamięci.
                    if ((p.m_flags & CitizenInstance.Flags.WaitingPath) != 0) { if (w[i] == Czeka) continue; w[i] = 0; }
                    else if (w[i] == Czeka) w[i] = 0;
                    else if ((p.m_flags & CitizenInstance.Flags.EnteringVehicle) == 0 && (((klatka >> 4) + (uint)i) & 7u) != 0) continue;
                }
                uint o = p.m_citizen;
                if (o == 0 || p.m_targetBuilding == 0) continue;
                ref Citizen c = ref ob[o];
                bool turysta = (c.m_flags & (Citizen.Flags.Tourist | Citizen.Flags.MovingIn | Citizen.Flags.Evacuating)) == Citizen.Flags.Tourist;
                // Before the tourist option below: a child must not drive whether or not tourists go in groups.
                if ((c.m_flags & Citizen.Flags.Tourist) != 0 && ChildTourists.IsChildTourist(ref c)) ChildTourists.Check((ushort)i, ref p, ref c);
                if (turysta) { if (!Ustawienia.TurysciWl || c.m_vehicle != 0) { w[i] = 1u; continue; } }
                else if (c.m_homeBuilding == 0 || (c.m_flags & (Citizen.Flags.Tourist | Citizen.Flags.DummyTraffic | Citizen.Flags.MovingIn | Citizen.Flags.Evacuating)) != 0) { w[i] = 1u; continue; }   // 1 = nic dla nas, zajrzymy znów za jakiś czas
                uint auto = c.m_vehicle;
                // Inny cel, inne auto albo inny start = nowa podróż.
                uint podpis = unchecked((((o * 31u + p.m_targetBuilding) * 31u + auto) * 31u + p.m_sourceBuilding) | 0x80000000u);
                if (w[i] == podpis) continue;
                if (auto == 0)
                {
                    if ((p.m_flags & CitizenInstance.Flags.WaitingPath) != 0)
                    {
                        // Tylko raz na podróż: gdy tłum wychodzi z pracy naraz (Real Time), na trasę czeka się długo, a szukanie sklepu
                        // przy każdym przejściu zabierało 7 ms na klatkę.
                        w[i] = Czeka;
                        if (turysta) continue;
                        bool zPracy = p.m_targetBuilding == c.m_homeBuilding && p.m_sourceBuilding == c.m_workBuilding && c.m_workBuilding != 0
                                   && (p.m_flags & CitizenInstance.Flags.Character) == 0;
                        if (zPracy && Ustawienia.ZakupyWl)
                        {
                            Wejscie(); bool kupuje = Zakupy.PoDrodze(o, ref c, ref p); Wyjscie(4);
                            if (kupuje) continue;
                        }
                        // Wraca po wspólnym dojeździe: gra liczy mu trasę z autem, którego tu nie ma.
                        if (Przejazdy.BezAuta(o) && p.m_sourceBuilding == c.m_workBuilding && c.m_parkedVehicle == 0 && (p.m_flags & CitizenInstance.Flags.Character) == 0)
                        {
                            Przejazdy.Wrocil(o);
                            Gra.TrasaPieszo(c.m_instance, ref p);
                        }
                        continue;
                    }
                    if (p.m_path == 0 || (p.m_flags & CitizenInstance.Flags.Character) == 0
                        || (p.m_flags & (CitizenInstance.Flags.WaitingTaxi | CitizenInstance.Flags.WaitingTransport | CitizenInstance.Flags.EnteringVehicle)) != 0) continue;
                    w[i] = podpis;
                    if (c.CurrentLocation != Citizen.Location.Moving) continue;
                    Wejscie();
                    if (!turysta) Rodziny.Wychodzi(o, ref c, ref p);
                    else if (!Rodziny.WGrupie(o)) Turysci.Wychodzi(o, ref c, ref p);
                    Wyjscie(3);
                }
                else
                {
                    ref Vehicle v = ref Gra.VM.m_vehicles.m_buffer[c.m_vehicle];
                    if ((v.m_flags & Vehicle.Flags.WaitingPath) != 0) continue;
                    w[i] = podpis;
                    if ((v.m_flags & Vehicle.Flags.Stopped) == 0 || v.m_path == 0 || !Gra.Prowadzi(o, c.m_vehicle)) continue;
                    Wejscie();
                    Przejazdy.Rusza(o, ref c, ref p, c.m_vehicle);
                    Wyjscie(5);
                    Rodziny.DoAuta(o, ref c, p.m_targetBuilding, c.m_vehicle);
                }
            }
        }

        internal static string Raport()
        {
            double us = klatek == 0 ? 0 : czas * 1e6 / Stopwatch.Frequency / klatek;
            return "rodziny: wyjść " + Rodziny.Wyjsc + ", powrotów " + Rodziny.Powrotow + ", pieszo pod szkołę " + Rodziny.Szkol + ", dołączyło osób " + Rodziny.Osob
                 + ", z tego do auta " + Rodziny.Autem + ", spóźnieni " + Rodziny.Spoznieni + ", teraz " + Rodziny.Aktywne
                 + " | dzieci: zostały w domu " + Dzieci.Zatrzymane + ", zawrócone " + Dzieci.Zawrocone + ", dorosłych po dziecko " + Dzieci.Wyslani + ", odebrane pieszo " + Dzieci.OdebranePieszo
                 + " | ruch: gimnastyk " + Ruch.Gimnastyk + ", spacerów " + Ruch.Spacerow + ", dołączyło " + Ruch.Osob + ", bez parku " + Ruch.BezParku + ", teraz " + Rodziny.RuchTeraz + " (+" + Ruch.Planow + " czeka na trasę)"
                 + " | zakupy po pracy " + Zakupy.PoPracy + ", bez sklepu " + Zakupy.BezSklepu + " | turyści: wycieczek " + Turysci.Wycieczek + ", dołączyło " + Turysci.Osob + ", children given a walking route " + ChildTourists.Rerouted + ", no walking route " + ChildTourists.NoWalkingRoute
                 + " | dojazdy: kierowców " + Przejazdy.Kierowcow + ", z pasażerem " + Przejazdy.ZPasazerem + ", z pracy " + Przejazdy.Wspolpracownikow
                 + ", dzieci " + Przejazdy.Dzieci + ", odebrani " + Przejazdy.Odebrani + ", wysadzeni " + Przejazdy.Wysadzeni + ", nie zabrani " + Przejazdy.Przepadlo
                 + ", teraz " + Przejazdy.Aktywne + " | " + us.ToString("0") + " µs/klatkę, najdłużej " + (najdluzej * 1e3 / Stopwatch.Frequency).ToString("0.0") + " ms";
        }

        float odLogu;
#if TEST
        int bylaGodzina = -1;
#endif
        public override void OnUpdate(float realTimeDelta, float simulationTimeDelta)
        {
            Statystyki.Klatka();
#if TEST
            int godz = Gra.SM.m_currentGameTime.Hour;
            if (gotowy && godz != bylaGodzina) { bylaGodzina = godz; Debug.Log("[Better Together] test: godzina " + godz + ", autem do szkoły " + Przejazdy.DzieciDoSzkoly + ", ze szkoły/razem dzieci " + Przejazdy.Dzieci + ", RT " + ZgodnoscRT.Jest + ", zajętych " + ZgodnoscRT.Zajetych + ", inna zmiana " + ZgodnoscRT.InnaZmiana + ", ta sama zmiana " + ZgodnoscRT.Zgodnych + ", poza szkołą " + ZgodnoscRT.PozaSzkola); }
#endif
            if (!gotowy || (odLogu += realTimeDelta) < 60f) return;
            odLogu = 0f;
            Debug.Log("[Better Together] " + Raport());
        }
    }
}
