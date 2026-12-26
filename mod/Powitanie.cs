using System.IO;
using ColossalFramework.IO;
using NerdTVWspolne;

namespace BetterTogether
{
    // Wpis tego moda we WSPÓLNYM oknie modów NerdTV (_ModWspolne\WspolnePowitanie.cs).
    internal static class Powitanie
    {
        private static string Plik => NerdTVWspolne.LegacyFiles.MigrateInData("NerdTVBetterTogether_welcome.txt", "Razem_powitanie.txt");
        private static string Zapisana { get { try { return File.Exists(Plik) ? File.ReadAllText(Plik).Trim() : null; } catch { return null; } } }

        // Lista zmian bieżącej wersji – podmieniać przy każdym wydaniu.
        private static string Zmiany => Mod.T("• Dla innych modów: mogą teraz sprawdzić, czy dorosły tylko towarzyszy dziecku w drodze (np. na plac zabaw).\n• Dzieci turystów nie wsiadają już za kierownicę na trasach po mieście: idą pieszo lub jadą komunikacją (wjazd autostradą i miejsca bez dojścia pieszo bez zmian).", "• For other mods: they can now ask whether an adult is only going along with a child (for example to the playground).\n• Tourist children no longer drive on trips around the city: they walk or use public transport (highway connections and places you can't walk to are unchanged).");

        internal static void PokazWMenu()
        {
            var zapisana = Zapisana;
            if (zapisana == Mod.Wersja) return;
            WspolnePowitanie.Zglos(Mod.Nazwa, Mod.Wersja, zapisana != null, () => Zmiany, () => new[]
            {
                Mod.T("W grze każdy chodzi i jeździ sam, nawet małe dzieci. Z tym modem rodziny wychodzą razem, rodzice zabierają dzieci do szkoły i je odbierają, ludzie z jednej pracy jadą jednym autem, a turyści zwiedzają w grupach.",
                      "In the game everyone walks and drives alone, even small kids. With this mod families go out together, parents take their kids to school and pick them up, co-workers share a car and tourists go sightseeing in groups."),
                Mod.T("• Dzieci chodzą do szkoły tylko wtedy, gdy w mieście jest podstawówka.\n• Opcje → Better Together – każdą część można włączyć i wyłączyć.",
                      "• Kids only go to school if your city has an elementary school.\n• Options → Better Together – turn each part on or off.")
                + "\n• Alt+B – " + Mod.T("okienko statystyk: kto idzie i jedzie razem.", "statistics window: who walks and rides together."),
            }, () => File.WriteAllText(Plik, Mod.Wersja), Teksty);
        }

        internal static void Usun() => WspolnePowitanie.Usun();

        internal static TekstyOkna Teksty() => new TekstyOkna
        {
            Witaj = Mod.T("Witaj w {0}!", "Welcome to {0}!"),
            Zaktualizowano = Mod.T("{0} – zaktualizowano do {1}", "{0} – updated to {1}"),
            WitajWiele = Mod.T("Witaj w modach NerdTV!", "Welcome to NerdTV mods!"),
            AktualizacjeWiele = Mod.T("Mody NerdTV – co nowego", "NerdTV mods – what's new"),
            CoNowego = Mod.T("Co nowego:", "What's new:"),
            Nowy = Mod.T("nowy", "New"),
            Pozniej = Mod.T("Przypomnij później", "Remind me later"),
            NiePokazuj = Mod.T("Nie pokazuj więcej", "Don't show again"),
        };
    }
}
