using System.IO;
using ColossalFramework.IO;
using NerdTVShared;

namespace BetterTogether
{
    // This mod's entry in the SHARED window of NerdTV mods (SharedWelcome.cs).
    internal static class Welcome
    {
        private static string FileName => NerdTVShared.LegacyFiles.MigrateInData("NerdTVBetterTogether_welcome.txt", "Razem_powitanie.txt");
        private static string SavedVersion { get { try { return File.Exists(FileName) ? File.ReadAllText(FileName).Trim() : null; } catch { return null; } } }

        // List of changes in the current version; replace it with every release.
        private static string Changes => Mod.T("• Dla innych modów: mogą teraz sprawdzić, czy dorosły tylko towarzyszy dziecku w drodze (np. na plac zabaw).\n• Dzieci turystów nie wsiadają już za kierownicę na trasach po mieście: idą pieszo lub jadą komunikacją (wjazd autostradą i miejsca bez dojścia pieszo bez zmian).", "• For other mods: they can now ask whether an adult is only going along with a child (for example to the playground).\n• Tourist children no longer drive on trips around the city: they walk or use public transport (highway connections and places you can't walk to are unchanged).");

        internal static void ShowInMenu()
        {
            var saved = SavedVersion;
            if (saved == Mod.Version) return;
            SharedWelcome.Register(Mod.ModName, Mod.Version, saved != null, () => Changes, () => new[]
            {
                Mod.T("W grze każdy chodzi i jeździ sam, nawet małe dzieci. Z tym modem rodziny wychodzą razem, rodzice zabierają dzieci do szkoły i je odbierają, ludzie z jednej pracy jadą jednym autem, a turyści zwiedzają w grupach.",
                      "In the game everyone walks and drives alone, even small kids. With this mod families go out together, parents take their kids to school and pick them up, co-workers share a car and tourists go sightseeing in groups."),
                Mod.T("• Dzieci chodzą do szkoły tylko wtedy, gdy w mieście jest podstawówka.\n• Opcje → Better Together – każdą część można włączyć i wyłączyć.",
                      "• Kids only go to school if your city has an elementary school.\n• Options → Better Together – turn each part on or off.")
                + "\n• Alt+B – " + Mod.T("okienko statystyk: kto idzie i jedzie razem.", "statistics window: who walks and rides together."),
            }, () => File.WriteAllText(FileName, Mod.Version), Texts);
        }

        internal static void Remove() => SharedWelcome.Remove();

        internal static WindowTexts Texts() => new WindowTexts
        {
            Welcome = Mod.T("Witaj w {0}!", "Welcome to {0}!"),
            UpdatedTo = Mod.T("{0} – zaktualizowano do {1}", "{0} – updated to {1}"),
            WelcomeMany = Mod.T("Witaj w modach NerdTV!", "Welcome to NerdTV mods!"),
            UpdatesMany = Mod.T("Mody NerdTV – co nowego", "NerdTV mods – what's new"),
            WhatsNew = Mod.T("Co nowego:", "What's new:"),
            New = Mod.T("nowy", "New"),
            RemindLater = Mod.T("Przypomnij później", "Remind me later"),
            DontShowAgain = Mod.T("Nie pokazuj więcej", "Don't show again"),
        };
    }
}
