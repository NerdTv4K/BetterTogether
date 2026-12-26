using System;
using UnityEngine;

namespace BetterTogether
{
    // Grupa idzie blisko siebie: jedno tempo i pary obok siebie. Gra prowadzi każdego osobno (własna szybkość i losowe miejsce na
    // chodniku), więc zaraz po kroku postaci poprawiamy jej prędkość i punkt, do którego idzie. Nowa klatka ruchu nie jest
    // jeszcze narysowana, dlatego nic nie przeskakuje.
    internal static partial class Rodziny
    {
        const float Bok = 0.5f, Rzad = 1.5f;                       // od środka chodnika; między parami
        const float Zasieg = 700f;                                 // dalej od kamery postaci nie widać – tam zostaje samo czekanie (Razem)
#if TEST
        internal static bool SzykWl = true;
        struct Slad { public int kod; public uint kiedy; public float brak, tempo; }
        static readonly Slad[] slad = new Slad[262144];
#endif

        // CitizenManager.SimulationStepImpl robi co klatkę 1/16 tablicy postaci: 4096 w zwykłej grze, 16384 z podniesionym limitem
        // (Limit Changer). Rozmiar bierzemy z gry – na sztywno wpisane 4096 pomijało tam większość ludzi (test 19).
        static uint porcja = 4096u;
        static int Krok16(ushort id) => (int)((uint)id / porcja);

        internal static void Szyk(uint klatka)
        {
#if TEST
            if (!SzykWl) return;
#endif
            int teraz = (int)(klatka & 15u);
            porcja = (uint)Gra.CM.m_instances.m_buffer.Length / 16u;
            var ob = Gra.CM.m_citizens.m_buffer;
            for (int i = 0; i < grupy.Count; i++)
            {
                var g = grupy[i];
                if ((g.kiedy >> teraz & 1) == 0) continue;         // w tej klatce nikt z grupy nie robił kroku
                ushort l = ob[g.prowadzacy].m_instance;
                if (l == 0) continue;
                if (Krok16(l) == teraz) Popraw(g, -1, l, l, klatka);
                for (int k = 0; k < g.osoby.Count; k++)
                {
                    ushort n = ob[g.osoby[k]].m_instance;
                    if (n != 0 && Krok16(n) == teraz) Popraw(g, k, n, l, klatka);
                }
            }
        }

        static void ZapiszKroki(Grupa g)
        {
            g.kiedy = 0;
            if (g.rodzaj == Rodzaj.PoDziecko) return;
            var ob = Gra.CM.m_citizens.m_buffer;
            ushort n = ob[g.prowadzacy].m_instance;
            if (n == 0 || Gra.OdlKw(Gra.SM.m_simulationView.m_position, Gra.CM.m_instances.m_buffer[n].GetLastFramePosition()) > Zasieg * Zasieg) return;
            g.kiedy |= 1 << Krok16(n);
            foreach (uint o in g.osoby) { n = ob[o].m_instance; if (n != 0) g.kiedy |= 1 << Krok16(n); }
        }

        // Każdy robi krok w innej klatce, więc porównujemy miejsca przeliczone na tę samą chwilę.
        static Vector3 Teraz(ushort id, ref CitizenInstance p, uint klatka)
        {
            var f = p.GetLastFrameData();
            return f.m_position + f.m_velocity * (((klatka - (uint)Krok16(id)) & 15u) * 0.0625f);
        }

        static void Popraw(Grupa g, int nr, ushort id, ushort lider, uint klatka)
        {
            var b = Gra.CM.m_instances.m_buffer;
            uint kto = nr < 0 ? g.prowadzacy : g.osoby[nr];
            ref CitizenInstance p = ref b[id];
            ref CitizenInstance a = ref b[lider];
#if TEST
            slad[id].kod = 1; slad[id].kiedy = klatka;
#endif
            if (!Chodzi(kto, ref p) || p.m_lastFrame != (byte)((klatka >> 4) & 3u) || !Chodzi(g.prowadzacy, ref a)) return;
            var f = p.GetLastFrameData();
            Vector3 v = f.m_velocity;
#if TEST
            slad[id].kod = 3; slad[id].kiedy = klatka;
#endif
            if (v.x * v.x + v.z * v.z < 0.01f) return;
#if TEST
            slad[id].kod = 4; slad[id].kiedy = klatka;
#endif
            Vector3 kier = a.GetLastFrameData().m_velocity; kier.y = 0f;
            if (kier.sqrMagnitude < 0.04f) { kier = a.GetLastFrameData().m_rotation * Vector3.forward; kier.y = 0f; }
            kier.Normalize();
            Vector3 pl = Teraz(lider, ref a, klatka);
            bool przejscie = (p.m_pathPositionIndex & 1) != 0;     // na przejściu nikt nie zwalnia
            // Razem na krok znikają ok. 2/3 różnicy. Siła liczona w metrach, nie w procentach prędkości: przy szybkim marszu procenty
            // przestrzeliwały i ludzie na zmianę wyprzedzali się i zostawali (test 16).
            float szybkosc = Mathf.Sqrt(v.x * v.x + v.z * v.z), tempo;
            if (nr < 0)
            {
                float brak = 0f; bool ktos = false;
                for (int i = 0; i < g.osoby.Count; i++)
                {
                    ushort n = Gra.CM.m_citizens.m_buffer[g.osoby[i]].m_instance;
                    if (n == 0 || !Chodzi(g.osoby[i], ref b[n])) continue;
                    Vector3 d = pl - Teraz(n, ref b[n], klatka);
                    if (d.x * d.x + d.z * d.z > ZaDaleko * ZaDaleko) continue;
                    ktos = true;
                    brak = Mathf.Max(brak, d.x * kier.x + d.z * kier.z - RzadOsoby(i) * Rzad);
                }
                if (!ktos) return;
                tempo = przejscie ? 1f : Mathf.Clamp(1f - 0.33f * (brak - 0.2f) / szybkosc, 0.3f, 1f);
            }
            else
            {
                Vector3 d = pl - Teraz(id, ref p, klatka);
                if (d.x * d.x + d.z * d.z > ZaDaleko * ZaDaleko) return;
                float brak = d.x * kier.x + d.z * kier.z - RzadOsoby(nr) * Rzad;
                tempo = Mathf.Clamp(1f + 0.33f * brak / szybkosc, przejscie ? 1f : 0.3f, 1.35f);
            }

            Vector3 nowa = v * tempo;
#if TEST
            slad[id].kod = 9; slad[id].tempo = tempo; slad[id].brak = nr < 0 ? -99f : (pl.x - f.m_position.x) * kier.x + (pl.z - f.m_position.z) * kier.z;
#endif
            if (!przejscie)
            {
                Miejsce(id, nr, ref p);
                if (g.osoby.Count > 1)
                {
                    // Gra odpycha w bok każdego, kto idzie tuż za kimś. Od trzech osób w górę grupa by się przez to rozłaziła.
                    Vector3 c = (Vector3)p.m_targetPos - f.m_position; c.y = 0f;
                    float dl = c.magnitude;
                    if (dl > 0.5f)
                    {
                        c /= dl;
                        float wzdluz = nowa.x * c.x + nowa.z * c.z;
                        if (wzdluz > 0f) { nowa.x = c.x * wzdluz; nowa.z = c.z * wzdluz; }
                    }
                }
            }
            Zapisz(id, ref p, f, nowa);
        }

        static void Zapisz(ushort id, ref CitizenInstance p, CitizenInstance.Frame f, Vector3 nowa)
        {
            Vector3 stare = f.m_position;
            f.m_position += (nowa - f.m_velocity) * 0.5f;          // krok gry dodał już pół prędkości
            f.m_velocity = nowa;
            int x0 = Kratka(stare.x), z0 = Kratka(stare.z), x1 = Kratka(f.m_position.x), z1 = Kratka(f.m_position.z);
            if (x0 != x1 || z0 != z1)
            {
                Gra.CM.RemoveFromGrid(id, ref p, x0, z0);
                Gra.CM.AddToGrid(id, ref p, x1, z1);
            }
            p.SetLastFrameData(f);
        }

        static int Kratka(float x) => Mathf.Clamp((int)(x / 8f + 1080f), 0, 2159);   // jak w CitizenAI.SimulationStep

        // Prowadzący z pierwszą osobą, potem kolejne pary za nimi.
        static int RzadOsoby(int nr) => (nr + 1) >> 1;

        // Gra losuje każdemu miejsce na szerokość chodnika (CitizenAI.GetPathTargetPosition). Jeśli punkt jest dokładnie tam,
        // gdzie postawiła go gra, przesuwamy go na miejsce w parze; każdy inny punkt zostaje bez zmian.
        static void Miejsce(ushort id, int nr, ref CitizenInstance p)
        {
            if (p.m_path == 0 || (p.m_pathPositionIndex & 1) != 0) return;
            if (!Gra.PM.m_pathUnits.m_buffer[p.m_path].GetPosition(p.m_pathPositionIndex >> 1, out var poz) || poz.m_segment == 0) return;
            var info = Gra.NM.m_segments.m_buffer[poz.m_segment].Info;
            if ((object)info == null || info.m_lanes == null || poz.m_lane >= info.m_lanes.Length) return;
            float szer = Mathf.Max(0f, info.m_lanes[poz.m_lane].m_width - 1f);
            uint pas = PathManager.GetLaneID(poz);
            if (pas == 0) return;
            Gra.NM.m_lanes.m_buffer[pas].CalculatePositionAndDirection(p.m_lastPathOffset * (1f / 255f), out Vector3 sr, out Vector3 dir);
            float losowe = new ColossalFramework.Math.Randomizer(id).Int32(-500, 500) * 0.001f * szer;
            Vector3 bok = Vector3.Cross(Vector3.up, dir).normalized;
            float dx = p.m_targetPos.x - sr.x, dz = p.m_targetPos.z - sr.z;
            float jest = dx * bok.x + dz * bok.z;
            if (Mathf.Abs(dx * dx + dz * dz - jest * jest) > 0.01f || Mathf.Abs(Mathf.Abs(jest) - Mathf.Abs(losowe)) > 0.02f) return;
            // Idzie w stronę większego offsetu → „w prawo” to +bok, w przeciwną → −bok.
            float strona = poz.m_offset >= p.m_lastPathOffset ? 1f : -1f;
            if (poz.m_offset == p.m_lastPathOffset && Mathf.Abs(losowe) > 0.02f) strona = jest * losowe >= 0f ? 1f : -1f;
            float ma = (szer < 0.4f ? 0.35f : Bok) * ((nr & 1) != 0 ? 1f : -1f) * strona;
            p.m_targetPos.x = sr.x + bok.x * ma;
            p.m_targetPos.z = sr.z + bok.z * ma;
        }

#if TEST
        // Jak daleko od prowadzącego idą ludzie z tej samej grupy (tylko ci, którzy idą chodnikiem).
        static string Opis(ushort id, uint klatka, ref CitizenInstance p)
        {
            var f = p.GetLastFrameData(); var s = slad[id];
            return id + "[kod " + s.kod + " sprzed " + (klatka - s.kiedy) + " tempo " + s.tempo.ToString("0.00") + " v " + f.m_velocity.magnitude.ToString("0.00") + " ind " + p.m_pathPositionIndex + " off " + p.m_lastPathOffset + " cel " + ((Vector3)p.m_targetPos - f.m_position).magnitude.ToString("0.0") + " czek " + p.m_waitCounter + " fl " + p.m_flags + "]";
        }
        internal static string Szczegoly()
        {
            var w = new System.Text.StringBuilder("ślad:"); uint klatka = Gra.SM.m_currentFrameIndex; var b = Gra.CM.m_instances.m_buffer; var ob = Gra.CM.m_citizens.m_buffer; int ile = 0;
            foreach (var g in grupy)
            {
                ushort a = ob[g.prowadzacy].m_instance;
                if (g.rodzaj == Rodzaj.PoDziecko || klatka - g.od < 600u || a == 0 || !Chodzi(g.prowadzacy, ref b[a]) || g.osoby.Count == 0) continue;
                Vector3 pa = Teraz(a, ref b[a], klatka); ushort i = ob[g.osoby[0]].m_instance;
                if (Gra.OdlKw(pa, Gra.SM.m_simulationView.m_position) > Zasieg * Zasieg || i == 0 || !Chodzi(g.osoby[0], ref b[i])) continue;
                Vector3 d = pa - Teraz(i, ref b[i], klatka), k = b[a].GetLastFrameData().m_rotation * Vector3.forward;
                float wz = d.x * k.x + d.z * k.z, wb = d.x * k.z - d.z * k.x;
                w.Append("\n  ").Append(g.rodzaj).Append(" osób ").Append(g.osoby.Count + 1).Append(" wzdłuż ").Append(wz.ToString("0.0")).Append(" w bok ").Append(wb.ToString("0.0")).Append(" wysokość ").Append(d.y.ToString("0.0")).Append(" czekań ").Append(g.czekania).Append(" kiedy ").Append(g.kiedy.ToString("X")).Append(" P ").Append(Opis(a, klatka, ref b[a])).Append(" O ").Append(Opis(i, klatka, ref b[i]));
                if (++ile >= 45) break;
            }
            return w.ToString();
        }

        internal static string Odstepy()
        {
            var l = new System.Collections.Generic.List<float>(); var blisko = new System.Collections.Generic.List<float>();
            uint klatka = Gra.SM.m_currentFrameIndex; var b = Gra.CM.m_instances.m_buffer; var ob = Gra.CM.m_citizens.m_buffer; int male = 0, par = 0, wSobie = 0; var widac = new System.Collections.Generic.List<float>(); var kat = new System.Collections.Generic.List<float>[4]; for (int q = 0; q < 4; q++) kat[q] = new System.Collections.Generic.List<float>(); float predk = 0f; var wid = Gra.SM.m_simulationView.m_position; var tu = new System.Collections.Generic.List<Vector3>();
            foreach (var g in grupy)
            {
                ushort a = ob[g.prowadzacy].m_instance;
                if (g.rodzaj == Rodzaj.PoDziecko || klatka - g.od < 600u || a == 0 || !Chodzi(g.prowadzacy, ref b[a])) continue;
                Vector3 pa = Teraz(a, ref b[a], klatka); float max = 0f; int n = 0; tu.Clear(); tu.Add(pa);
                foreach (uint o in g.osoby)
                {
                    ushort i = ob[o].m_instance; if (i == 0 || !Chodzi(o, ref b[i])) continue;
                    float d = Mathf.Sqrt(Gra.OdlKw(pa, Teraz(i, ref b[i], klatka)));
                    var pi = Teraz(i, ref b[i], klatka); if (Gra.OdlKw(pa, wid) < Zasieg * Zasieg) foreach (var q in tu) { par++; if (Gra.OdlKw(q, pi) < 0.6f * 0.6f) wSobie++; } tu.Add(pi);
                    l.Add(d); predk += b[i].GetLastFrameData().m_velocity.magnitude; if (Gra.OdlKw(pa, wid) < Zasieg * Zasieg) { widac.Add(d); bool stoja = b[a].GetLastFrameData().m_velocity.sqrMagnitude < 0.01f || b[i].GetLastFrameData().m_velocity.sqrMagnitude < 0.01f; kat[((b[a].m_pathPositionIndex | b[i].m_pathPositionIndex) & 1) != 0 ? 1 : stoja ? 2 : 3].Add(d); } max = Mathf.Max(max, d); n++;
                }
                if (n > 0) { blisko.Add(max); if (n == 1) male++; }
            }
            return "szyk " + (SzykWl ? 1 : 0) + ": osoba–prowadzący " + Rozklad(l) + " | przy kamerze " + Rozklad(widac) + " | na przejściu " + Rozklad(kat[1]) + " | ktoś stoi " + Rozklad(kat[2]) + " | IDĄ " + Rozklad(kat[3]) + " | średnia prędkość " + (l.Count == 0 ? 0f : predk / l.Count).ToString("0.00") + " m/krok | najdalszy w grupie " + Rozklad(blisko) + ", grup dwuosobowych " + male + ", wchodzi w siebie (do 0,6 m) par " + wSobie + " z " + par;
        }
        static string Rozklad(System.Collections.Generic.List<float> l)
        {
            if (l.Count == 0) return "brak"; l.Sort(); int a = 0, c = 0, d = 0, e = 0;
            foreach (float x in l) { if (x <= 2f) a++; if (x <= 3.5f) c++; if (x > 5f) d++; if (x > 20f) e++; }
            return l.Count + " szt., mediana " + l[l.Count / 2].ToString("0.0") + " m, 90% do " + l[l.Count * 9 / 10].ToString("0.0") + " m, do 2 m " + a * 100 / l.Count + "%, do 3,5 m " + c * 100 / l.Count + "%, ponad 5 m " + d * 100 / l.Count + "%, ponad 20 m " + e * 100 / l.Count + "%";
        }
#endif
    }
}
