using System;
using System.Reflection;
using ColossalFramework.Plugins;
using UnityEngine;

namespace BetterTogether
{
    // Real Time sam układa ludziom dzień (zmiany, sen, lekcje). Pytamy go przez RealTime.Integration.RealTimeBridge, zamiast zgadywać.
    // Bez Real Time każda odpowiedź brzmi „tak”. Starszy Real Time (bez tych funkcji): dzieci jadą do szkoły tylko rano, reszta jak dawniej.
    internal static class ZgodnoscRT
    {
        delegate bool Godziny(uint o, out float od, out float doKiedy);
        delegate void Szkola(out float od, out float doKiedy);

        static bool jest;
        static Func<uint, bool> wolny;
        static Godziny godziny;
        static Szkola szkola;
        static Func<bool> weekend;
#if TEST
        internal static bool Jest => jest;
        internal static int Zajetych, InnaZmiana, PozaSzkola, Zgodnych;
#endif

        internal static void Sprawdz()
        {
            jest = false; wolny = null; godziny = null; szkola = null; weekend = null;
            Type most = null;
            foreach (var m in PluginManager.instance.GetPluginsInfo())
            {
                if (!m.isEnabled) continue;
                foreach (var a in m.GetAssemblies())
                    if (a.GetName().Name == "RealTime") { jest = true; most = a.GetType("RealTime.Integration.RealTimeBridge", false); }
            }
            if (!jest) return;
            int wersja = 0;
            try
            {
                var w = most?.GetMethod("GetApiVersion", BindingFlags.Public | BindingFlags.Static);
                if (w != null) wersja = (int)w.Invoke(null, null);
                if (wersja >= 1)
                {
                    szkola = Metoda<Szkola>(most, "GetSchoolOperationHours");
                    weekend = Metoda<Func<bool>>(most, "IsWeekend");
                }
                if (wersja >= 2)
                {
                    wolny = Metoda<Func<uint, bool>>(most, "IsCitizenAvailable");
                    godziny = Metoda<Godziny>(most, "GetCitizenWorkHours");
                }
            }
            catch (Exception e) { Zepsute(e); }
            Debug.Log("[Better Together] Real Time: " + (wolny != null && godziny != null ? "plan dnia, zmiany i lekcje" : szkola != null ? "tylko godziny szkoły" : "bez połączenia") + " (API " + wersja + ")"
                      + (wolny == null ? ", ruch codzienny wyłączony (plan dnia należy do Real Time)" : ""));
        }

        internal static bool Obecny => jest;
        // Ruch codzienny tylko wtedy, gdy Real Time może powiedzieć, kto jest wolny (API v2). Starszy Real Time sam układa dzień,
        // więc nie zabieramy mu ludzi – ma pierwszeństwo.
#if TEST
        internal static bool WymusRuch;    // test: ruch mimo starszego Real Time (bez API v2)
        internal static bool MozeRuch => !jest || wolny != null || WymusRuch;
#else
        internal static bool MozeRuch => !jest || wolny != null;
#endif

        static T Metoda<T>(Type t, string nazwa) where T : class =>
            Delegate.CreateDelegate(typeof(T), t.GetMethod(nazwa, BindingFlags.Public | BindingFlags.Static)) as T;

        static void Zepsute(Exception e)
        {
            wolny = null; godziny = null; szkola = null; weekend = null;
            Debug.LogWarning("[Better Together] Real Time nie odpowiada, dalej bez jego planu dnia: " + e.Message);
        }

        // Ten sam zegar co Real Time; m_currentDayTimeHour stoi na 12, gdy noc jest wyłączona.
        static float Teraz => (float)Gra.SM.m_currentGameTime.TimeOfDay.TotalHours;
        // Ile godzin od a do b, od −12 do 12 (zmiana nocna przechodzi przez północ).
        static float Roznica(float a, float b) => Mathf.Repeat(b - a + 12f, 24f) - 12f;

        // Ktoś siedzi w domu: czy można go zabrać na wspólne wyjście (nie śpi i nic zaraz nie ma w planie).
        internal static bool MozeWyjsc(uint o)
        {
            if (wolny == null) return true;
            try
            {
                if (wolny(o)) return true;
#if TEST
                Zajetych++;
#endif
                return false;
            }
            catch (Exception e) { Zepsute(e); return true; }
        }

        const float Przed = 2f, Spoznienie = 0.5f, Zmiana = 0.75f;

        // Wspólna jazda: ta sama zmiana co kierowca i pora, w której ta osoba i tak by jechała.
        internal static bool TaSamaZmiana(uint kierowca, uint o, bool doPracy)
        {
            if (godziny == null || wolny == null) return true;
            try
            {
                bool zgoda = false;
                if (godziny(kierowca, out float kOd, out float kDo) && godziny(o, out float od, out float doKiedy))
                {
                    if (doPracy)
                    {
                        float za = Roznica(Teraz, od);
                        // Kto za chwilę zaczyna pracę, jest dla Real Time zajęty. „Wolny” o tej porze ma dziś wolne.
                        zgoda = Mathf.Abs(Roznica(kOd, od)) <= Zmiana && za <= Przed && za >= -Spoznienie && !wolny(o);
                    }
                    else
                    {
                        float po = Roznica(doKiedy, Teraz);
                        zgoda = Mathf.Abs(Roznica(kDo, doKiedy)) <= Zmiana && po >= -0.25f && po <= Przed;
                    }
                }
#if TEST
                if (zgoda) Zgodnych++; else InnaZmiana++;
#endif
                return zgoda;
            }
            catch (Exception e) { Zepsute(e); return true; }
        }

        // Czy to dziecko ma teraz jechać do szkoły (albo czy lekcje już się skończyły).
        internal static bool PoraSzkoly(uint dziecko, bool doSzkoly)
        {
            if (!jest) return true;
            try
            {
                bool zgoda;
                float od = 0f, doKiedy = 0f;
                if (godziny != null)
                    zgoda = !(doSzkoly && weekend()) && godziny(dziecko, out od, out doKiedy) && Pora(od, doKiedy, doSzkoly);
                else if (!doSzkoly) zgoda = true;
                else if (szkola != null)
                {
                    zgoda = !weekend();
                    if (zgoda) { GodzinySzkoly(out od, out doKiedy); zgoda = Pora(od, doKiedy, true); }
                }
                else zgoda = Teraz >= 4f && Teraz < 10f;
#if TEST
                if (!zgoda) PozaSzkola++;
#endif
                return zgoda;
            }
            catch (Exception e) { Zepsute(e); return true; }
        }

        static bool Pora(float od, float doKiedy, bool doSzkoly)
        {
            float za = Roznica(Teraz, od);
            return doSzkoly ? za <= 3f && za >= -Spoznienie : Roznica(doKiedy, Teraz) >= -0.25f;
        }

        // GetSchoolOperationHours wpisuje się do logu przy każdym wywołaniu, dlatego pytamy najwyżej raz na ok. minutę.
        static float szkolaOd, szkolaDo; static uint pytane; static bool znane;
        static void GodzinySzkoly(out float od, out float doKiedy)
        {
            uint k = Gra.SM.m_currentFrameIndex;
            if (!znane || k - pytane > 4096u) { szkola(out szkolaOd, out szkolaDo); pytane = k; znane = true; }
            od = szkolaOd; doKiedy = szkolaDo;
        }
    }
}
