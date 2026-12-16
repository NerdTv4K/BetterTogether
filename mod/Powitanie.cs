using System.IO;
using ColossalFramework.IO;
using NerdTVWspolne;

namespace Razem
{
    // Wpis tego moda we WSPÓLNYM oknie modów NerdTV (_ModWspolne\WspolnePowitanie.cs).
    internal static class Powitanie
    {
        private static string Plik => Path.Combine(DataLocation.localApplicationData, "Razem_powitanie.txt");
        private static string Zapisana { get { try { return File.Exists(Plik) ? File.ReadAllText(Plik).Trim() : null; } catch { return null; } } }

        // Lista zmian bieżącej wersji – podmieniać przy każdym wydaniu.
        private static string Zmiany => Mod.T("• Grupy naprawdę idą teraz blisko siebie. Wcześniej każdy szedł własnym tempem, więc rodziny i turyści często szli 3–5 m od siebie. Teraz wszyscy trzymają jedno tempo i idą parami, około 1 m od siebie.", "• Groups now really walk close together. Before, each person walked at their own pace, so families and tourists were often 3–5 m apart. Now everyone keeps the same pace and walks in pairs, about 1 m apart.");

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
