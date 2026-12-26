using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace BetterTogether
{
    // Jedna grupa w podglądzie: kogo pokazać kamerą (osoby[0]) i kto idzie z nim. Tworzona na wątku symulacji, czytana w UI.
    internal sealed class WidokGrupy
    {
        internal const byte Prowadzi = 0, Idzie = 1, Kierowca = 2, Czeka = 3, Wsiada = 4, WAucie = 5, WSzkole = 6;
        internal int rodzaj;                 // Logika.Gr*
        internal uint[] osoby;               // osoby[0] = prowadzący (za nim jedzie kamera)
        internal bool takesKid, fetchesKid;  // school run that is not a walking group of its own (see Logika.Matches)
        internal byte[] role;
        internal long Klucz => Logika.Klucz(rodzaj, osoby[0]);
    }

    // Okienko z licznikami (Alt+B albo opcje). Liczby „od wczytania miasta” zbierają same części moda, a „teraz” liczy
    // wątek symulacji raz na sekundę i tylko przy otwartym oknie. Nic nie trafia do zapisu miasta.
    internal static class Statystyki
    {
        internal const int Brak = -1;              // nie ma czego pokazać (w oknie kreska)
        internal static readonly int[] Teraz = new int[Wiersze], Razem = new int[Wiersze];
        internal const int Wiersze = 18;
        const int MaksGrup = 300;
        static OknoStatystyk okno;
        static bool otwarte;                       // NIE zapisywać w ustawieniach: po wczytaniu miasta okienko ma być zamknięte
        static float nastepne;
        static volatile bool wMiescie, liczy;
        // Podgląd grup: nowa lista co sekundę (wątek symulacji), UI tylko czyta referencję.
        static volatile List<WidokGrupy> grupy = new List<WidokGrupy>();
        static readonly List<long> klucze = new List<long>();
        internal static long Wybrany = -1;         // klucz grupy, za którą jedzie kamera (−1 = żadna)
        internal static WidokGrupy Ostatnia;       // ostatnio widziana wersja wybranej grupy (po dotarciu znika z listy)
        internal static bool Dotarla;
        // Which groups "Show group" and "Next group" look for. Session only, never saved.
        internal static volatile GroupFilter Filter;

        internal static void Start() { wMiescie = true; otwarte = false; liczy = false; nastepne = 0f; Wyzeruj(); }
        internal static void Koniec() { wMiescie = false; otwarte = false; Zamknij(); Wyzeruj(); }
        static void Wyzeruj() { grupy = new List<WidokGrupy>(); Filter = GroupFilter.All; Wybrany = -1; Ostatnia = null; Dotarla = false; }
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
            Odswiez();
            if (liczy) return;
            liczy = true;
            Gra.SM.AddAction(() => { try { Policz(); } catch (Exception e) { Debug.LogError("[Better Together] statystyki: " + e); } liczy = false; });
        }

        static void Odswiez()
        {
            var l = grupy;
            WidokGrupy w = null;
            if (Wybrany != -1) foreach (var g in l) if (g.Klucz == Wybrany) { w = g; break; }
            if (w != null) { Ostatnia = w; Dotarla = false; } else if (Ostatnia != null) Dotarla = true;
            if (okno != null) okno.Odswiez();
        }

        // Kolejność jak w OknoStatystyk.Buduj.
        static void Policz()
        {
            Rodziny.Policz(out int wyjscia, out int powroty, out int domownicy, out int doSzkoly, out int poDziecko, out int zDzieckiem, out int grupy, out int turysci);
            Przejazdy.Policz(out int kierowcy, out int doPracy, out int zPracy, out int czekaja, out int autemDo, out int autemZ);
            Rodziny.PoliczRuch(out int gimnastyka, out int spacery);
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
            W(i++, gimnastyka, Ruch.Gimnastyk);
            W(i++, spacery, Ruch.Spacerow);

            var l = new List<WidokGrupy>();
            var filter = Filter;
            long followed = Wybrany;
            Rodziny.Widok(l, MaksGrup, filter, followed);
            Przejazdy.Widok(l, MaksGrup, filter, followed);
            Statystyki.grupy = l;
        }

        static void W(int i, int teraz, int razem) { Teraz[i] = teraz; Razem[i] = razem; }

        // „Pokaż grupę” (nastepna = false) i „Następna grupa” (true). Wątek gry (kliknięcie).
        internal static void Wybierz(bool nastepna)
        {
            // The list may still hold the followed group, or be a second old after a filter change.
            var l = grupy.FindAll(g => Logika.Matches(Filter, g.rodzaj, g.takesKid, g.fetchesKid));
            klucze.Clear();
            foreach (var g in l) klucze.Add(g.Klucz);
            int i = nastepna ? Logika.Nastepna(klucze, Wybrany) : Logika.Biezaca(klucze, Wybrany);
            if (i < 0) { Wybrany = -1; Ostatnia = null; Dotarla = false; if (okno != null) okno.Odswiez(); return; }
            var w = l[i];
            Wybrany = w.Klucz; Ostatnia = w; Dotarla = false;
            Sledz(w.osoby[0]);
            if (okno != null) okno.Odswiez();
        }

        // A filter button (UI thread): drop the current choice and ask for a fresh list right away.
        internal static void SetFilter(GroupFilter filter)
        {
            Filter = filter;
            grupy = new List<WidokGrupy>(); Wybrany = -1; Ostatnia = null; Dotarla = false;
            nastepne = 0f;
            if (okno != null) okno.Odswiez();
        }

        // Kamera jedzie za mieszkańcem: pieszo za postacią, w aucie za autem, w budynku zostaje przy budynku (CameraController.FollowTarget).
        static void Sledz(uint obywatel)
        {
            var kamera = ToolsModifierControl.cameraController;
            if ((object)kamera == null || obywatel == 0) return;
            var id = new InstanceID { Citizen = obywatel };
            if (!InstanceManager.IsValid(id)) return;
            Vector3 gdzie = kamera.m_targetPosition;
            if (InstanceManager.GetPosition(InstanceManager.GetLocation(id), out Vector3 p, out Quaternion _, out Vector3 _)) gdzie = p;
            if (kamera.HasTarget(id)) kamera.ClearTarget();      // ponowny klik: znowu podjedź (SetTarget pomija ten sam cel)
            kamera.SetTarget(id, gdzie, true);
        }

        internal static string Nazwa(uint o)
        {
            try { return Singleton<CitizenManager>.instance.GetCitizenName(o) ?? "?"; } catch { return "?"; }
        }
    }

    // Wspólny styl okien NerdTV (zielony „miejski”), jak w OknoWatkow.
    public sealed class OknoStatystyk : UIPanel
    {
        const float Szer = 500f, WysNaglowka = 44f, WysStopki = 24f, Margines = 16f, Wiersz = 20f, SzerLiczby = 84f, WysPrzycisku = 26f;
        const int LinieGrupy = 5;
        static readonly Color32 KolorSekcji = new Color32(192, 221, 151, 255), KolorOpisu = new Color32(234, 243, 222, 255), TloOkna = new Color32(31, 42, 34, 255),
            TloNaglowka = new Color32(59, 109, 17, 255), TloStopki = new Color32(24, 33, 26, 255), TekstZnaczka = new Color32(39, 80, 10, 255), Zielony = new Color32(151, 196, 89, 255),
            TloPrzycisku = new Color32(59, 109, 17, 255), TloPrzyciskuNad = new Color32(84, 140, 33, 255);
        readonly UILabel[] teraz = new UILabel[Statystyki.Wiersze], razem = new UILabel[Statystyki.Wiersze];
        readonly UILabel[] linie = new UILabel[LinieGrupy];
        UILabel opisGrupy;
        readonly UIPanel[] filterButtons = new UIPanel[9];
        readonly UILabel[] filterLabels = new UILabel[9];
        int ile;
        float y;

        public override void Start()
        {
            base.Start();
            name = "BetterTogether_StatsWindow";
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
            BudujGrupe();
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
            Sekcja(Mod.T("Ruch codzienny", "Daily exercise"));
            Pozycja(Mod.T("Poranna gimnastyka w parku", "Morning exercise in the park"));
            Pozycja(Mod.T("Wieczorne spacery", "Evening walks"));
        }

        // „Pokaż grupę”: filtr, dwa przyciski, opis grupy i kto w niej idzie.
        void BudujGrupe()
        {
            Sekcja(Mod.T("Grupy w drodze", "Groups on the move"));
            BuildFilter();
            float szer = (Szer - 2 * Margines - 10f) / 2f;
            Przycisk(Mod.T("Pokaż grupę", "Show group"), Margines, y, szer, () => Statystyki.Wybierz(false));
            Przycisk(Mod.T("Następna grupa", "Next group"), Margines + szer + 10f, y, szer, () => Statystyki.Wybierz(true));
            y += WysPrzycisku + 8f;
            opisGrupy = Napis("", Margines, y, Szer - 2 * Margines, .8f, KolorSekcji, UIHorizontalAlignment.Left);
            y += Wiersz;
            for (int i = 0; i < LinieGrupy; i++) { linie[i] = Napis("", Margines + 8f, y, Szer - 2 * Margines - 8f, .78f, KolorOpisu, UIHorizontalAlignment.Left); y += Wiersz - 2f; }
        }

        // Nine choices in a 3 × 3 grid, in GroupFilter order: everything visible, one click to pick.
        void BuildFilter()
        {
            string[] names =
            {
                Mod.T("Wszystkie", "All groups"), Mod.T("Rodziny", "Families out"), Mod.T("Powroty", "Going home"),
                Mod.T("Do szkoły", "School drop-off"), Mod.T("Po dzieci", "School pickup"), Mod.T("Turyści", "Tourists"),
                Mod.T("Gimnastyka", "Exercise"), Mod.T("Spacery", "Walks"), Mod.T("Wspólne auto", "Car sharing"),
            };
            const float gap = 4f, rowHeight = 22f;
            float width = (Szer - 2 * Margines - 2 * gap) / 3f;
            for (int i = 0; i < names.Length; i++)
            {
                var filter = (GroupFilter)i;
                var p = AddUIComponent<UIPanel>();
                p.name = "BetterTogether_Filter" + filter;
                p.backgroundSprite = "GenericPanelWhite"; p.size = new Vector2(width, rowHeight); p.isInteractive = true;
                p.relativePosition = new Vector3(Margines + (i % 3) * (width + gap), y + (i / 3) * (rowHeight + gap));
                var l = p.AddUIComponent<UILabel>();
                l.autoSize = false; l.size = new Vector2(width - 4f, 16f); l.textScale = .75f; l.textAlignment = UIHorizontalAlignment.Center;
                l.text = names[i]; l.relativePosition = new Vector3(2f, (rowHeight - 16f) / 2f + 2f); l.isInteractive = false;
                p.eventClicked += (c, e) =>
                {
                    kliknieto = false;
                    try { Statystyki.SetFilter(filter); } catch (Exception ex) { Debug.LogError("[Better Together] group filter: " + ex); }
                };
                p.eventMouseEnter += (c, e) => { if (Statystyki.Filter != filter) p.color = TloPrzyciskuNad; };
                p.eventMouseLeave += (c, e) => PaintFilter();
                filterButtons[i] = p; filterLabels[i] = l;
            }
            y += 3 * rowHeight + 2 * gap + 8f;
            PaintFilter();
        }

        // The selected choice is light with dark text, like the NerdTV badge in the header.
        void PaintFilter()
        {
            for (int i = 0; i < filterButtons.Length; i++)
            {
                if (filterButtons[i] == null) continue;
                bool selected = (int)Statystyki.Filter == i;
                filterButtons[i].color = selected ? KolorOpisu : TloStopki;
                filterLabels[i].textColor = selected ? TekstZnaczka : KolorOpisu;
            }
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
            if (opisGrupy == null) return;
            PaintFilter();
            var w = Statystyki.Ostatnia;
            if (w == null)
            {
                opisGrupy.text = Statystyki.Wybrany == -1 && Statystyki.Ostatnia == null && kliknieto
                    ? Statystyki.Filter == GroupFilter.All
                        ? Mod.T("Nikt teraz nie idzie razem. Spróbuj za chwilę.", "No group on the move right now. Try again in a moment.")
                        : Mod.T("Takiej grupy teraz nie ma. Spróbuj za chwilę.", "No group of this kind right now. Try again in a moment.")
                    : Mod.T("Kamera pojedzie za grupą i pokaże, kto w niej idzie.", "The camera follows a group and shows who is in it.");
                for (int i = 0; i < LinieGrupy; i++) linie[i].text = "";
                return;
            }
            string opis = NazwaRodzaju(w.rodzaj) + " · " + string.Format(Mod.T("osób: {0}", "people: {0}"), w.osoby.Length);
            if (Statystyki.Dotarla) opis += " · " + Mod.T("dotarli na miejsce", "arrived");
            opisGrupy.text = opis;
            for (int i = 0; i < LinieGrupy; i++)
            {
                if (i >= w.osoby.Length) { linie[i].text = ""; continue; }
                if (i == LinieGrupy - 1 && w.osoby.Length > LinieGrupy) { linie[i].text = string.Format(Mod.T("i jeszcze {0}", "and {0} more"), w.osoby.Length - i); continue; }
                linie[i].text = Statystyki.Nazwa(w.osoby[i]) + " – " + Rola(w.osoby[i], w.role[i]);
            }
        }

        bool kliknieto;

        static string NazwaRodzaju(int r)
        {
            switch (r)
            {
                case Logika.GrWyjscie: return Mod.T("Rodzina wychodzi razem", "Family out together");
                case Logika.GrPowrot: return Mod.T("Wracają razem do domu", "Going home together");
                case Logika.GrDoSzkoly: return Mod.T("Rodzic odprowadza dziecko do szkoły", "Walking a kid to school");
                case Logika.GrPoDziecko: return Mod.T("Dorosły idzie po dziecko do szkoły", "Going to pick up a kid from school");
                case Logika.GrTurysci: return Mod.T("Turyści zwiedzają razem", "Tourists sightseeing together");
                case Logika.GrGimnastyka: return Mod.T("Poranna gimnastyka w parku", "Morning exercise in the park");
                case Logika.GrSpacer: return Mod.T("Wieczorny spacer", "Evening walk");
                default: return Mod.T("Wspólny dojazd", "Shared ride");
            }
        }

        static string Rola(uint o, byte rola)
        {
            switch (rola)
            {
                case WidokGrupy.Prowadzi: return Mod.T("prowadzi", "leads");
                case WidokGrupy.Kierowca: return Mod.T("kierowca", "driver");
                case WidokGrupy.Czeka: return Mod.T("czeka na podwózkę", "waiting for the ride");
                case WidokGrupy.Wsiada: return Mod.T("wsiada", "getting in");
                case WidokGrupy.WAucie: return Mod.T("w aucie", "in the car");
                case WidokGrupy.WSzkole: return Mod.T("czeka w szkole", "waiting at school");
            }
            var c = Singleton<CitizenManager>.instance.m_citizens.m_buffer[o];
            if ((c.m_flags & Citizen.Flags.Tourist) != 0) return Mod.T("turysta", "tourist");
            switch (Citizen.GetAgeGroup(c.Age))
            {
                case Citizen.AgeGroup.Child: return Mod.T("dziecko", "child");
                case Citizen.AgeGroup.Teen: return Mod.T("nastolatek", "teenager");
                case Citizen.AgeGroup.Senior: return Mod.T("senior", "senior");
                default: return Mod.T("dorosły", "adult");
            }
        }

        static string Liczba(int n) => n == Statystyki.Brak ? "–" : n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');

        void Przycisk(string tekst, float x, float gora, float szer, Action klik)
        {
            var p = AddUIComponent<UIPanel>();
            p.backgroundSprite = "GenericPanelWhite"; p.color = TloPrzycisku; p.size = new Vector2(szer, WysPrzycisku); p.relativePosition = new Vector3(x, gora);
            p.isInteractive = true;
            var l = p.AddUIComponent<UILabel>();
            l.autoSize = false; l.size = new Vector2(szer - 8f, 18f); l.textScale = .85f; l.textColor = KolorOpisu; l.textAlignment = UIHorizontalAlignment.Center;
            l.text = tekst; l.relativePosition = new Vector3(4f, (WysPrzycisku - 18f) / 2f + 2f); l.isInteractive = false;
            p.eventClicked += (c, e) =>
            {
                kliknieto = true;
                try { klik(); } catch (Exception ex) { Debug.LogError("[Better Together] pokaż grupę: " + ex); }
            };
            p.eventMouseEnter += (c, e) => p.color = TloPrzyciskuNad;
            p.eventMouseLeave += (c, e) => p.color = TloPrzycisku;
        }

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
