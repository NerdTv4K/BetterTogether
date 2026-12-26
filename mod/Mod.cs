using System;
using ColossalFramework;
using ColossalFramework.Globalization;
using ICities;
using UnityEngine;

namespace BetterTogether
{
    // Families going out together, taking children to school and sharing cars to work.
    public sealed class Mod : IUserMod
    {
        internal const string ModName = "Better Together";       // name approved by the author
        internal const string Version = "1.0.5";
        public string Name => ModName + " " + Version;
        public string Description => T("Rodziny wychodzą razem, rodzice odwożą dzieci do szkoły, a ludzie z jednej pracy jeżdżą jednym autem.",
                                       "Families go out together, parents take their kids to school and co-workers share a car.");

        static string Language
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
        // PL and EN are in the code; the game's other languages come from Translations.cs (key = the English text), missing → English.
        internal static string T(string pl, string en) { var j = Language; return j == "pl" ? pl : j == "en" ? en : Translations.Get(en, j); }

        public Mod() { Settings.Prepare(); }

        public void OnEnabled()
        {
            Settings.Prepare();
#if TEST
            Test.Create();
#endif
            try { Welcome.ShowInMenu(); } catch (Exception e) { Debug.LogError("[Better Together] welcome window: " + e); }
        }

        public void OnDisabled() { try { Welcome.Remove(); } catch { } }

        public void OnSettingsUI(UIHelperBase helper)
        {
            try { NerdTVOptions(helper); return; }
            catch (Exception e) { Debug.LogError("[Better Together] NerdTV options page, falling back to the game's plain options: " + e); }
            try { PlainOptions(helper); } catch (Exception e) { Debug.LogError("[Better Together] options: " + e); }
        }

        static string FamiliesLabel => T("Rodziny wychodzą razem", "Families go out together");
        static string SchoolLabel => T("Rodzice zabierają dzieci do szkoły", "Parents take kids to school");
        static string ChildrenLabel => T("Małe dzieci nie chodzą same", "Small kids don't go out alone");
        static string TouristsLabel => T("Turyści zwiedzają w grupach", "Tourists go sightseeing in groups");
        static string ShoppingLabel => T("Zakupy w drodze z pracy", "Shopping on the way home");
        static string CommutingLabel => T("Wspólne dojazdy do pracy", "Share a car to work");
        static string NeighboursLabel => T("Także ludzie z budynków obok", "Include people from buildings next door");
        static void SetFamilies(bool v) { Settings.FamiliesOn = v; Settings.Families.value = v; }
        static void SetSchool(bool v) { Settings.SchoolOn = v; Settings.School.value = v; }
        static void SetChildren(bool v) { Settings.ChildrenOn = v; Settings.Children.value = v; }
        static void SetTourists(bool v) { Settings.TouristsOn = v; Settings.Tourists.value = v; }
        static void SetShopping(bool v) { Settings.ShoppingOn = v; Settings.Shopping.value = v; }
        static void SetCommuting(bool v) { Settings.CommutingOn = v; Settings.Commuting.value = v; }
        static void SetNeighbours(bool v) { Settings.NeighboursOn = v; Settings.Neighbours.value = v; }
        static void SetDailyWalks(bool v) { Settings.DailyWalksOn = v; Settings.DailyWalks.value = v; }
        static string DailyWalksLabel => T("Poranna gimnastyka i wieczorne spacery", "Morning exercise and evening walks");

        static string WindowLabel => T("Pokaż okienko statystyk (Alt+B)", "Show the statistics window (Alt+B)");

        static void NerdTVOptions(UIHelperBase helper)
        {
            var s = new NerdTVShared.OptionsPage(helper);
            s.Group(T("Rodziny", "Families"));
            s.Checkbox(FamiliesLabel, Settings.FamiliesOn, SetFamilies);
            s.Description(T("Gdy ktoś idzie do sklepu albo parku, domownicy idą z nim i razem wracają.",
                     "When someone goes to a shop or a park, their household goes along and they come back together."));
            s.Slider(T("Szansa, że domownik pójdzie razem", "Chance that a family member comes along"), 10f, 100f, 10f, Settings.FamilyChance, Percent,
                    v => { int i = Mathf.RoundToInt(v); Settings.FamilyChance = i; Settings.FamilyChanceSaved.value = i; });
            s.Checkbox(SchoolLabel, Settings.SchoolOn, SetSchool);
            s.Description(T("Rodzic odprowadza dziecko pieszo albo wysadza je przy szkole w drodze do pracy. Po lekcjach ktoś dorosły po nie przychodzi.",
                     "A parent walks the child to school or drops them off on the way to work. After school an adult comes to pick them up."));
            s.Checkbox(ChildrenLabel, Settings.ChildrenOn, SetChildren);
            s.Description(T("Same chodzą tylko blisko domu i do szkoły. Dalej idą tylko z kimś dorosłym.",
                     "They only go alone close to home and to school. Anywhere else an adult goes with them."));
            s.Group(T("Dojazdy do pracy", "Commuting"));
            s.Checkbox(CommutingLabel, Settings.CommutingOn, SetCommuting);
            s.Description(T("Kierowca zabiera po drodze ludzi z tej samej pracy, jeśli mieszkają przy jego trasie, i odwozi ich po pracy. Mniej aut na drogach.",
                     "A driver picks up co-workers who live along the route and takes them back after work. Fewer cars on the road."));
            s.Slider(T("Szansa, że ktoś zgodzi się na wspólną jazdę", "Chance that someone agrees to share a ride"), 10f, 100f, 10f, Settings.CommutingChance, Percent,
                    v => { int i = Mathf.RoundToInt(v); Settings.CommutingChance = i; Settings.CommutingChanceSaved.value = i; });
            s.Checkbox(NeighboursLabel, Settings.NeighboursOn, SetNeighbours);
            s.Description(T("Zabiera też tych, którzy pracują w budynku obok.", "Also picks up people who work in a building next door."));
            s.Checkbox(ShoppingLabel, Settings.ShoppingOn, SetShopping);
            s.Description(T("Gdy w domu kończy się towar, wracający z pracy wstępuje do sklepu przy domu. Mniej osobnych wyjazdów.",
                     "When the household is running low, someone coming back from work stops at a shop near home. Fewer separate trips."));
            s.Group(T("Turyści", "Tourists"));
            s.Checkbox(TouristsLabel, Settings.TouristsOn, SetTourists);
            s.Description(T("Grupki od 2 do 4 osób chodzą razem i razem wyjeżdżają z miasta.", "Groups of 2 to 4 walk around together and leave the city together."));
            s.Slider(T("Szansa, że turysta dołączy do grupy", "Chance that a tourist joins a group"), 10f, 100f, 10f, Settings.TouristChance, Percent,
                    v => { int i = Mathf.RoundToInt(v); Settings.TouristChance = i; Settings.TouristChanceSaved.value = i; });
            s.Group(T("Ruch codzienny", "Daily exercise"));
            s.Checkbox(DailyWalksLabel, Settings.DailyWalksOn, SetDailyWalks);
            s.Description(T("Rano część dorosłych idzie na gimnastykę do pobliskiego parku, wieczorem na spacer – w parach albo małych grupkach. Pora według zegara gry; z Real Time pierwszeństwo ma jego plan dnia.",
                     "In the morning some adults go to a nearby park to exercise, in the evening for a walk – in pairs or small groups. Times follow the game clock; with Real Time its daily schedule comes first."));
            s.Group(T("Statystyki", "Statistics"));
            s.Button(WindowLabel, Statistics.Show);
            s.Description(T("Ile osób wychodzi i jeździ razem, ile dzieci odprowadzono i odebrano ze szkoły. Okienko otwiera się w mieście.",
                     "How many people go out and ride together, how many kids are taken to school and picked up. The window opens in your city."));
            s.Description(T("Przycisk „Pokaż grupę” w okienku przenosi kamerę do ludzi, którzy idą albo jadą razem, i podąża za nimi.",
                     "The “Show group” button in the window takes the camera to people walking or riding together and follows them."));
            s.Finish();
        }

        static string Percent(float v) => Mathf.RoundToInt(v) + "%";

        static void PlainOptions(UIHelperBase helper)
        {
            var g = helper.AddGroup(ModName);
            g.AddCheckbox(FamiliesLabel, Settings.FamiliesOn, SetFamilies);
            g.AddCheckbox(SchoolLabel, Settings.SchoolOn, SetSchool);
            g.AddCheckbox(ChildrenLabel, Settings.ChildrenOn, SetChildren);
            g.AddCheckbox(CommutingLabel, Settings.CommutingOn, SetCommuting);
            g.AddCheckbox(NeighboursLabel, Settings.NeighboursOn, SetNeighbours);
            g.AddCheckbox(ShoppingLabel, Settings.ShoppingOn, SetShopping);
            g.AddCheckbox(TouristsLabel, Settings.TouristsOn, SetTourists);
            g.AddCheckbox(DailyWalksLabel, Settings.DailyWalksOn, SetDailyWalks);
            g.AddButton(WindowLabel, Statistics.Show);
        }
    }

    internal static class Settings
    {
        const string FileName = "NerdTVBetterTogether", OldFile = "NerdTVRazem";
        internal static SavedBool Families, School, Commuting, Neighbours, Children, Shopping, Tourists, DailyWalks;
        internal static SavedFloat WindowX, WindowY;
        internal static SavedInt FamilyChanceSaved, CommutingChanceSaved, TouristChanceSaved;        // chances in percent
        // Copies read on the simulation thread.
        internal static volatile bool FamiliesOn = true, SchoolOn = true, CommutingOn = true, NeighboursOn = true, ChildrenOn = true, ShoppingOn = true, TouristsOn = true, DailyWalksOn = true;
        internal static volatile int FamilyChance = 60, CommutingChance = 60, TouristChance = 60;

        internal static void Prepare()
        {
            if (Families != null) return;
            try { NerdTVShared.LegacyFiles.MigrateSettingsFile(FileName, OldFile); if (GameSettings.FindSettingsFileByName(FileName) == null) GameSettings.AddSettingsFile(new SettingsFile { fileName = FileName }); }
            catch (Exception e) { Debug.LogError("[Better Together] settings file: " + e); }
            Families = new SavedBool("rodziny", FileName, true, true); School = new SavedBool("szkola", FileName, true, true);
            Commuting = new SavedBool("dojazdy", FileName, true, true); Neighbours = new SavedBool("sasiednie", FileName, true, true);
            Children = new SavedBool("dzieci", FileName, true, true); Shopping = new SavedBool("zakupy", FileName, true, true); Tourists = new SavedBool("turysci", FileName, true, true);
            DailyWalks = new SavedBool("ruch", FileName, true, true);
            FamilyChanceSaved = new SavedInt("szansaRodziny", FileName, 60, true); CommutingChanceSaved = new SavedInt("szansaDojazdu", FileName, 60, true); TouristChanceSaved = new SavedInt("szansaTurystow", FileName, 60, true);
            FamilyChance = Mathf.Clamp(FamilyChanceSaved.value, 10, 100); CommutingChance = Mathf.Clamp(CommutingChanceSaved.value, 10, 100); TouristChance = Mathf.Clamp(TouristChanceSaved.value, 10, 100);
            WindowX = new SavedFloat("oknoX", FileName, 40f, true); WindowY = new SavedFloat("oknoY", FileName, 110f, true);
            ChildrenOn = Children.value; ShoppingOn = Shopping.value; TouristsOn = Tourists.value; DailyWalksOn = DailyWalks.value;
            FamiliesOn = Families.value; SchoolOn = School.value; CommutingOn = Commuting.value; NeighboursOn = Neighbours.value;
        }
    }

    public sealed class Loading : LoadingExtensionBase
    {
        public override void OnLevelLoaded(LoadMode mode)
        {
            if (mode != LoadMode.LoadGame && mode != LoadMode.NewGame && mode != LoadMode.NewGameFromScenario && mode != LoadMode.LoadScenario) return;
            Scanner.AfterLoad();
            Debug.Log("[Better Together] " + Mod.ModName + " " + Mod.Version + " active, room for citizens " + Game.CM.m_instances.m_size);
        }
        public override void OnLevelUnloading() => Scanner.Stop();
    }
}
