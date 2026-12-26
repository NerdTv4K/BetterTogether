using System;
using ColossalFramework;
using ColossalFramework.Globalization;
using ICities;
using UnityEngine;

namespace BetterTogether
{
    // Wspólne wyjścia rodzin, odwożenie dzieci i wspólne dojazdy do pracy. Projekt i uzasadnienie: ..\NOTATKI.md.
    public sealed class Mod : IUserMod
    {
        internal const string Nazwa = "Better Together";       // nazwa zatwierdzona przez użytkownika 16.12
        internal const string Wersja = "1.0.5";
        public string Name => Nazwa + " " + Wersja;
        public string Description => T("Rodziny wychodzą razem, rodzice odwożą dzieci do szkoły, a ludzie z jednej pracy jeżdżą jednym autem.",
                                       "Families go out together, parents take their kids to school and co-workers share a car.");

        static string Jezyk
        {
            get
            {
                try
                {
                    var j = LocaleManager.instance.language;
                    return string.IsNullOrEmpty(j) ? "en" : j.Substring(0, Math.Min(2, j.Length)).ToLowerInvariant();
                }
                catch { return "en"; }
            }
        }
        // PL i EN w kodzie; pozostałe języki gry z Tlumaczenia.cs (klucz = tekst angielski), brak → angielski.
        internal static string T(string pl, string en) { var j = Jezyk; return j == "pl" ? pl : j == "en" ? en : Tlumaczenia.Daj(en, j); }

        public Mod() { Ustawienia.Przygotuj(); }

        public void OnEnabled()
        {
            Ustawienia.Przygotuj();
#if TEST
            Test.Utworz();
#endif
            try { Powitanie.PokazWMenu(); } catch (Exception e) { Debug.LogError("[Better Together] powitanie: " + e); }
        }

        public void OnDisabled() { try { Powitanie.Usun(); } catch { } }

        public void OnSettingsUI(UIHelperBase helper)
        {
            try { OpcjeNerdTV(helper); return; }
            catch (Exception e) { Debug.LogError("[Better Together] opcje NerdTV – zwykłe opcje gry: " + e); }
            try { OpcjeGry(helper); } catch (Exception e) { Debug.LogError("[Better Together] opcje: " + e); }
        }

        static string NRodziny => T("Rodziny wychodzą razem", "Families go out together");
        static string NSzkola => T("Rodzice zabierają dzieci do szkoły", "Parents take kids to school");
        static string NDzieci => T("Małe dzieci nie chodzą same", "Small kids don't go out alone");
        static string NTurysci => T("Turyści zwiedzają w grupach", "Tourists go sightseeing in groups");
        static string NZakupy => T("Zakupy w drodze z pracy", "Shopping on the way home");
        static string NDojazdy => T("Wspólne dojazdy do pracy", "Share a car to work");
        static string NSasiednie => T("Także ludzie z budynków obok", "Include people from buildings next door");
        static void ZRodziny(bool v) { Ustawienia.RodzinyWl = v; Ustawienia.Rodziny.value = v; }
        static void ZSzkola(bool v) { Ustawienia.SzkolaWl = v; Ustawienia.Szkola.value = v; }
        static void ZDzieci(bool v) { Ustawienia.DzieciWl = v; Ustawienia.Dzieci.value = v; }
        static void ZTurysci(bool v) { Ustawienia.TurysciWl = v; Ustawienia.Turysci.value = v; }
        static void ZZakupy(bool v) { Ustawienia.ZakupyWl = v; Ustawienia.Zakupy.value = v; }
        static void ZDojazdy(bool v) { Ustawienia.DojazdyWl = v; Ustawienia.Dojazdy.value = v; }
        static void ZSasiednie(bool v) { Ustawienia.SasiednieWl = v; Ustawienia.Sasiednie.value = v; }
        static void ZRuch(bool v) { Ustawienia.RuchWl = v; Ustawienia.Ruch.value = v; }
        static string NRuch => T("Poranna gimnastyka i wieczorne spacery", "Morning exercise and evening walks");

        static string NOkno => T("Pokaż okienko statystyk (Alt+B)", "Show the statistics window (Alt+B)");

        static void OpcjeNerdTV(UIHelperBase helper)
        {
            var s = new NerdTVWspolne.StronaOpcji(helper);
            s.Grupa(T("Rodziny", "Families"));
            s.Checkbox(NRodziny, Ustawienia.RodzinyWl, ZRodziny);
            s.Opis(T("Gdy ktoś idzie do sklepu albo parku, domownicy idą z nim i razem wracają.",
                     "When someone goes to a shop or a park, their household goes along and they come back together."));
            s.Suwak(T("Szansa, że domownik pójdzie razem", "Chance that a family member comes along"), 10f, 100f, 10f, Ustawienia.SzansaRodziny, Procent,
                    v => { int i = Mathf.RoundToInt(v); Ustawienia.SzansaRodziny = i; Ustawienia.PRodziny.value = i; });
            s.Checkbox(NSzkola, Ustawienia.SzkolaWl, ZSzkola);
            s.Opis(T("Rodzic odprowadza dziecko pieszo albo wysadza je przy szkole w drodze do pracy. Po lekcjach ktoś dorosły po nie przychodzi.",
                     "A parent walks the child to school or drops them off on the way to work. After school an adult comes to pick them up."));
            s.Checkbox(NDzieci, Ustawienia.DzieciWl, ZDzieci);
            s.Opis(T("Same chodzą tylko blisko domu i do szkoły. Dalej idą tylko z kimś dorosłym.",
                     "They only go alone close to home and to school. Anywhere else an adult goes with them."));
            s.Grupa(T("Dojazdy do pracy", "Commuting"));
            s.Checkbox(NDojazdy, Ustawienia.DojazdyWl, ZDojazdy);
            s.Opis(T("Kierowca zabiera po drodze ludzi z tej samej pracy, jeśli mieszkają przy jego trasie, i odwozi ich po pracy. Mniej aut na drogach.",
                     "A driver picks up co-workers who live along the route and takes them back after work. Fewer cars on the road."));
            s.Suwak(T("Szansa, że ktoś zgodzi się na wspólną jazdę", "Chance that someone agrees to share a ride"), 10f, 100f, 10f, Ustawienia.SzansaDojazdu, Procent,
                    v => { int i = Mathf.RoundToInt(v); Ustawienia.SzansaDojazdu = i; Ustawienia.PDojazdy.value = i; });
            s.Checkbox(NSasiednie, Ustawienia.SasiednieWl, ZSasiednie);
            s.Opis(T("Zabiera też tych, którzy pracują w budynku obok.", "Also picks up people who work in a building next door."));
            s.Checkbox(NZakupy, Ustawienia.ZakupyWl, ZZakupy);
            s.Opis(T("Gdy w domu kończy się towar, wracający z pracy wstępuje do sklepu przy domu. Mniej osobnych wyjazdów.",
                     "When the household is running low, someone coming back from work stops at a shop near home. Fewer separate trips."));
            s.Grupa(T("Turyści", "Tourists"));
            s.Checkbox(NTurysci, Ustawienia.TurysciWl, ZTurysci);
            s.Opis(T("Grupki od 2 do 4 osób chodzą razem i razem wyjeżdżają z miasta.", "Groups of 2 to 4 walk around together and leave the city together."));
            s.Suwak(T("Szansa, że turysta dołączy do grupy", "Chance that a tourist joins a group"), 10f, 100f, 10f, Ustawienia.SzansaTurystow, Procent,
                    v => { int i = Mathf.RoundToInt(v); Ustawienia.SzansaTurystow = i; Ustawienia.PTurysci.value = i; });
            s.Grupa(T("Ruch codzienny", "Daily exercise"));
            s.Checkbox(NRuch, Ustawienia.RuchWl, ZRuch);
            s.Opis(T("Rano część dorosłych idzie na gimnastykę do pobliskiego parku, wieczorem na spacer – w parach albo małych grupkach. Pora według zegara gry; z Real Time pierwszeństwo ma jego plan dnia.",
                     "In the morning some adults go to a nearby park to exercise, in the evening for a walk – in pairs or small groups. Times follow the game clock; with Real Time its daily schedule comes first."));
            s.Grupa(T("Statystyki", "Statistics"));
            s.Przycisk(NOkno, Statystyki.Pokaz);
            s.Opis(T("Ile osób wychodzi i jeździ razem, ile dzieci odprowadzono i odebrano ze szkoły. Okienko otwiera się w mieście.",
                     "How many people go out and ride together, how many kids are taken to school and picked up. The window opens in your city."));
            s.Opis(T("Przycisk „Pokaż grupę” w okienku przenosi kamerę do ludzi, którzy idą albo jadą razem, i podąża za nimi.",
                     "The “Show group” button in the window takes the camera to people walking or riding together and follows them."));
            s.Zakoncz();
        }

        static string Procent(float v) => Mathf.RoundToInt(v) + "%";

        static void OpcjeGry(UIHelperBase helper)
        {
            var g = helper.AddGroup(Nazwa);
            g.AddCheckbox(NRodziny, Ustawienia.RodzinyWl, ZRodziny);
            g.AddCheckbox(NSzkola, Ustawienia.SzkolaWl, ZSzkola);
            g.AddCheckbox(NDzieci, Ustawienia.DzieciWl, ZDzieci);
            g.AddCheckbox(NDojazdy, Ustawienia.DojazdyWl, ZDojazdy);
            g.AddCheckbox(NSasiednie, Ustawienia.SasiednieWl, ZSasiednie);
            g.AddCheckbox(NZakupy, Ustawienia.ZakupyWl, ZZakupy);
            g.AddCheckbox(NTurysci, Ustawienia.TurysciWl, ZTurysci);
            g.AddCheckbox(NRuch, Ustawienia.RuchWl, ZRuch);
            g.AddButton(NOkno, Statystyki.Pokaz);
        }
    }

    internal static class Ustawienia
    {
        const string Plik = "NerdTVBetterTogether", OldFile = "NerdTVRazem";
        internal static SavedBool Rodziny, Szkola, Dojazdy, Sasiednie, Dzieci, Zakupy, Turysci, Ruch;
        internal static SavedFloat OknoX, OknoY;
        internal static SavedInt PRodziny, PDojazdy, PTurysci;        // szanse w procentach
        // Kopie czytane na wątku symulacji.
        internal static volatile bool RodzinyWl = true, SzkolaWl = true, DojazdyWl = true, SasiednieWl = true, DzieciWl = true, ZakupyWl = true, TurysciWl = true, RuchWl = true;
        internal static volatile int SzansaRodziny = 60, SzansaDojazdu = 60, SzansaTurystow = 60;

        internal static void Przygotuj()
        {
            if (Rodziny != null) return;
            try { NerdTVWspolne.LegacyFiles.MigrateSettingsFile(Plik, OldFile); if (GameSettings.FindSettingsFileByName(Plik) == null) GameSettings.AddSettingsFile(new SettingsFile { fileName = Plik }); }
            catch (Exception e) { Debug.LogError("[Better Together] plik ustawień: " + e); }
            Rodziny = new SavedBool("rodziny", Plik, true, true); Szkola = new SavedBool("szkola", Plik, true, true);
            Dojazdy = new SavedBool("dojazdy", Plik, true, true); Sasiednie = new SavedBool("sasiednie", Plik, true, true);
            Dzieci = new SavedBool("dzieci", Plik, true, true); Zakupy = new SavedBool("zakupy", Plik, true, true); Turysci = new SavedBool("turysci", Plik, true, true);
            Ruch = new SavedBool("ruch", Plik, true, true);
            PRodziny = new SavedInt("szansaRodziny", Plik, 60, true); PDojazdy = new SavedInt("szansaDojazdu", Plik, 60, true); PTurysci = new SavedInt("szansaTurystow", Plik, 60, true);
            SzansaRodziny = Mathf.Clamp(PRodziny.value, 10, 100); SzansaDojazdu = Mathf.Clamp(PDojazdy.value, 10, 100); SzansaTurystow = Mathf.Clamp(PTurysci.value, 10, 100);
            OknoX = new SavedFloat("oknoX", Plik, 40f, true); OknoY = new SavedFloat("oknoY", Plik, 110f, true);
            DzieciWl = Dzieci.value; ZakupyWl = Zakupy.value; TurysciWl = Turysci.value; RuchWl = Ruch.value;
            RodzinyWl = Rodziny.value; SzkolaWl = Szkola.value; DojazdyWl = Dojazdy.value; SasiednieWl = Sasiednie.value;
        }
    }

    public sealed class Wczytanie : LoadingExtensionBase
    {
        public override void OnLevelLoaded(LoadMode mode)
        {
            if (mode != LoadMode.LoadGame && mode != LoadMode.NewGame && mode != LoadMode.NewGameFromScenario && mode != LoadMode.LoadScenario) return;
            Przeglad.PoWczytaniu();
            Debug.Log("[Better Together] " + Mod.Nazwa + " " + Mod.Wersja + " aktywny, miejsc na postacie " + Gra.CM.m_instances.m_size);
        }
        public override void OnLevelUnloading() => Przeglad.Koniec();
    }
}
