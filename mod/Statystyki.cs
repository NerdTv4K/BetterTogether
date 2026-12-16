using System;
using ColossalFramework.UI;
using UnityEngine;

namespace Razem
{
    // Okienko z licznikami (Alt+B albo opcje). Liczby „od wczytania miasta” zbierają same części moda, a „teraz” liczy
    // wątek symulacji raz na sekundę i tylko przy otwartym oknie. Nic nie trafia do zapisu miasta.
    internal static class Statystyki
    {
        internal const int Brak = -1;              // nie ma czego pokazać (w oknie kreska)
        internal static readonly int[] Teraz = new int[Wiersze], Razem = new int[Wiersze];
        internal const int Wiersze = 16;
        static OknoStatystyk okno;
        static bool otwarte;                       // NIE zapisywać w ustawieniach: po wczytaniu miasta okienko ma być zamknięte
        static float nastepne;
        static volatile bool wMiescie, liczy;

        internal static void Start() { wMiescie = true; otwarte = false; liczy = false; nastepne = 0f; }
        internal static void Koniec() { wMiescie = false; otwarte = false; Zamknij(); }
        static void Zamknij() { if (okno != null) UnityEngine.Object.Destroy(okno.gameObject); okno = null; }

        internal static void Ustaw(bool v) { otwarte = v && wMiescie; }
        internal static void Pokaz() => Ustaw(true);

        // Wątek gry, co klatkę obrazu.
        internal static void Klatka()
        {
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr);
            if (alt && Input.GetKeyDown(KeyCode.B)) Ustaw(!otwarte);
            if (!wMiescie || !otwarte) { if (okno != null) Zamknij(); return; }
            if (okno == null)
            {
                var v = UIView.GetAView();
                if (v == null) return;
                okno = (OknoStatystyk)v.AddUIComponent(typeof(OknoStatystyk));
                nastepne = 0f;
            }
            if (Time.unscaledTime < nastepne) return;
            nastepne = Time.unscaledTime + 1f;
            okno.Odswiez();
            if (liczy) return;
            liczy = true;
            Gra.SM.AddAction(() => { try { Policz(); } catch (Exception e) { Debug.LogError("[Razem] statystyki: " + e); } liczy = false; });
        }

        // Kolejność jak w OknoStatystyk.Buduj.
        static void Policz()
        {
            Rodziny.Policz(out int wyjscia, out int powroty, out int domownicy, out int doSzkoly, out int poDziecko, out int zDzieckiem, out int grupy, out int turysci);
            Przejazdy.Policz(out int kierowcy, out int doPracy, out int zPracy, out int czekaja, out int autemDo, out int autemZ);
            int i = 0;
            W(i++, wyjscia, Rodziny.Wyjsc);
            W(i++, powroty, Rodziny.Powrotow);
            W(i++, domownicy, Rodziny.Domownikow);
            W(i++, doSzkoly, Rodziny.Szkol);
            W(i++, autemDo, Przejazdy.DzieciDoSzkoly);
            W(i++, poDziecko, Dzieci.Wyslani);
            W(i++, zDzieckiem, Dzieci.OdebranePieszo);
            W(i++, autemZ, Przejazdy.DzieciZeSzkoly);
            W(i++, Brak, Dzieci.Zatrzymane + Dzieci.Zawrocone);
            W(i++, kierowcy, Przejazdy.Zabrali);
            W(i++, doPracy, Przejazdy.DoPracy);
            W(i++, zPracy, Przejazdy.ZPracyDoDomu);
            W(i++, czekaja, Brak);
            W(i++, Brak, Zakupy.PoPracy);
            W(i++, grupy, Turysci.Wycieczek);
            W(i++, turysci, Turysci.Osob);
        }

        static void W(int i, int teraz, int razem) { Teraz[i] = teraz; Razem[i] = razem; }
    }

    // Wspólny styl okien NerdTV (zielony „miejski”), jak w OknoWatkow.
    public sealed class OknoStatystyk : UIPanel
    {
        const float Szer = 500f, WysNaglowka = 44f, WysStopki = 24f, Margines = 16f, Wiersz = 20f, SzerLiczby = 84f;
        static readonly Color32 KolorSekcji = new Color32(192, 221, 151, 255), KolorOpisu = new Color32(234, 243, 222, 255), TloOkna = new Color32(31, 42, 34, 255),
            TloNaglowka = new Color32(59, 109, 17, 255), TloStopki = new Color32(24, 33, 26, 255), TekstZnaczka = new Color32(39, 80, 10, 255), Zielony = new Color32(151, 196, 89, 255);
        readonly UILabel[] teraz = new UILabel[Statystyki.Wiersze], razem = new UILabel[Statystyki.Wiersze];
        int ile;
        float y;

        public override void Start()
        {
            base.Start();
            name = "Razem_OknoStatystyk";
            backgroundSprite = "GenericPanelWhite";
            color = TloOkna;
            width = Szer;
            canFocus = true;
            isInteractive = true;
            Tlo(0f, WysNaglowka, TloNaglowka);
            var tytul = Napis(Mod.Nazwa, Margines, 13f, Szer - 140f, 1.15f, KolorOpisu, UIHorizontalAlignment.Left);
            tytul.height = 22f;
            var znaczek = Napis("NerdTV", Szer - 112f, 14f, 62f, .75f, TekstZnaczka, UIHorizontalAlignment.Center);
            znaczek.backgroundSprite = "GenericPanelWhite"; znaczek.color = KolorOpisu; znaczek.height = 20f;
            znaczek.verticalAlignment = UIVerticalAlignment.Middle; znaczek.padding = new RectOffset(0, 0, 3, 0);
            var uchwyt = AddUIComponent<UIDragHandle>();
            uchwyt.target = this; uchwyt.relativePosition = Vector3.zero; uchwyt.size = new Vector2(Szer - 44f, WysNaglowka);
            uchwyt.eventMouseUp += (c, e) => { Ustawienia.OknoX.value = relativePosition.x; Ustawienia.OknoY.value = relativePosition.y; };
            var zamknij = AddUIComponent<UIButton>();
            zamknij.normalBgSprite = "buttonclose"; zamknij.hoveredBgSprite = "buttonclosehover"; zamknij.pressedBgSprite = "buttonclosepressed";
            zamknij.size = new Vector2(32f, 32f); zamknij.relativePosition = new Vector3(Szer - 40f, 6f);
            zamknij.eventClick += (c, e) => Statystyki.Ustaw(false);

            y = WysNaglowka + 10f;
            Napis(Mod.T("teraz", "now"), XTeraz, y, SzerLiczby, .72f, KolorSekcji, UIHorizontalAlignment.Right);
            Napis(Mod.T("razem", "total"), XRazem, y, SzerLiczby, .72f, KolorSekcji, UIHorizontalAlignment.Right);
            Buduj();
            y += 8f;
            Tlo(y, WysStopki, TloStopki);
            Napis("Alt+B – " + Mod.T("pokaż/ukryj", "show/hide") + " · " + Mod.T("razem = od wczytania miasta", "total = since the city was loaded"), Margines, y + 5f, Szer - 2 * Margines, .72f, KolorSekcji, UIHorizontalAlignment.Left);
            height = y + WysStopki;
            var v = GetUIView();
            float px = Ustawienia.OknoX.value, py = Ustawienia.OknoY.value;
            if (v != null) { px = Mathf.Clamp(px, 0f, Mathf.Max(0f, v.fixedWidth * 1f - Szer)); py = Mathf.Clamp(py, 0f, Mathf.Max(0f, v.fixedHeight - height)); }
            relativePosition = new Vector3(px, py);
            Odswiez();
        }

        const float XRazem = Szer - Margines - SzerLiczby, XTeraz = XRazem - SzerLiczby;

        // Kolejność jak w Statystyki.Policz.
        void Buduj()
        {
            Sekcja(Mod.T("Rodziny", "Families"));
            Pozycja(Mod.T("Wspólne wyjścia z domu", "Trips out together"));
            Pozycja(Mod.T("Wspólne powroty do domu", "Trips home together"));
            Pozycja(Mod.T("Domownicy, którzy poszli razem", "Family members who came along"));
            Sekcja(Mod.T("Dzieci i szkoła", "Kids and school"));
            Pozycja(Mod.T("Odprowadzone do szkoły", "Walked to school"));
            Pozycja(Mod.T("Podwiezione do szkoły autem", "Driven to school"));
            Pozycja(Mod.T("Dorośli w drodze po dziecko", "Adults going to pick up a kid"));
            Pozycja(Mod.T("Odebrane ze szkoły pieszo", "Picked up from school on foot"));
            Pozycja(Mod.T("Odebrane ze szkoły autem", "Picked up from school by car"));
            Pozycja(Mod.T("Nie poszły same w miasto", "Kept from wandering off alone"));
            Sekcja(Mod.T("Droga do pracy", "Going to work"));
            Pozycja(Mod.T("Kierowcy, którzy kogoś zabrali", "Drivers who gave a ride"));
            Pozycja(Mod.T("Podwiezieni do pracy", "People driven to work"));
            Pozycja(Mod.T("Odwiezieni z pracy", "People driven home from work"));
            Pozycja(Mod.T("Czekają przy drodze na auto", "Waiting by the road for a ride"));
            Pozycja(Mod.T("Zakupy w drodze z pracy", "Shopping on the way home"));
            Sekcja(Mod.T("Turyści", "Tourists"));
            Pozycja(Mod.T("Wspólne wycieczki", "Group trips"));
            Pozycja(Mod.T("Turyści, którzy dołączyli do grupy", "Tourists who joined a group"));
        }

        void Sekcja(string t) { if (ile > 0) y += 8f; Napis(t, Margines, y, XTeraz - Margines, .85f, KolorSekcji, UIHorizontalAlignment.Left); y += Wiersz + 2f; }

        void Pozycja(string t)
        {
            Napis(t, Margines + 8f, y, XTeraz - Margines - 8f, .8f, KolorOpisu, UIHorizontalAlignment.Left);
            teraz[ile] = Napis("", XTeraz, y, SzerLiczby, .8f, Zielony, UIHorizontalAlignment.Right);
            razem[ile++] = Napis("", XRazem, y, SzerLiczby, .8f, KolorOpisu, UIHorizontalAlignment.Right);
            y += Wiersz;
        }

        internal void Odswiez()
        {
            for (int i = 0; i < ile; i++) { teraz[i].text = Liczba(Statystyki.Teraz[i]); razem[i].text = Liczba(Statystyki.Razem[i]); }
        }

        static string Liczba(int n) => n == Statystyki.Brak ? "–" : n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');

        void Tlo(float gora, float wys, Color32 kolor)
        {
            var p = AddUIComponent<UIPanel>();
            p.backgroundSprite = "GenericPanelWhite"; p.color = kolor; p.size = new Vector2(Szer, wys); p.relativePosition = new Vector3(0f, gora);
        }

        UILabel Napis(string t, float x, float gora, float szer, float skala, Color32 kolor, UIHorizontalAlignment wyr)
        {
            var l = AddUIComponent<UILabel>();
            l.autoSize = false; l.size = new Vector2(szer, 18f); l.textScale = skala; l.textColor = kolor; l.textAlignment = wyr;
            l.text = t; l.relativePosition = new Vector3(x, gora);
            return l;
        }
    }
}
