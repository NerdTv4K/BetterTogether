using System;
using System.Collections;
using ColossalFramework.UI;
using UnityEngine;

// SHARED welcome / update window of NerdTV mods.
// The same file is compiled into each of our mods; do not edit the copies separately.
//
// How it works: every mod that has something to show (first run or a new version) registers an entry
// in a shared registry in the AppDomain (only mscorlib types: Hashtable/ArrayList/Action, which work across DLLs).
// In the main menu the first mod that is ready shows ONE window with all entries; it is drawn by the mod with the newest
// window version (WindowVersion). "Don't show again" stores the marker of every mod in the window, "Remind me later" stores none.
// One entry = full description of the mod; several entries = one window with a section for each mod.
namespace NerdTVShared
{
    internal sealed class WindowTexts
    {
        public string Welcome = "Welcome to {0}!";
        public string UpdatedTo = "{0} – updated to {1}";
        public string WelcomeMany = "Welcome to NerdTV mods!";
        public string UpdatesMany = "NerdTV mods – what's new";
        public string WhatsNew = "What's new:";
        public string New = "New";
        public string RemindLater = "Remind me later";
        public string DontShowAgain = "Don't show again";
    }

    internal static class SharedWelcome
    {
        // Raise with every change of the window's look/behaviour; the newest code always draws it.
        private const int WindowVersion = 3;   // 3: new style (26.12); 2: warning about backing up saves at the top of the window (08.12)
        private const string RegistryKey = "NerdTV.Powitanie.Rejestr.1";
        private const string ShownKey = "NerdTV.Powitanie.Pokazane.1";
        private const string Discord = "https://discord.gg/WgwxpsVKrb";
        private const string BuyMeACoffee = "https://buymeacoffee.com/NerdTV";
        private const string Tipply = "https://tipply.pl/@NerdowniaTV";

        private static WindowTexts texts = new WindowTexts();
        private static Func<WindowTexts> textsSource;
        private static Hashtable mine;
        private static GameObject waiter;

        private static ArrayList Registry
        {
            get
            {
                var r = AppDomain.CurrentDomain.GetData(RegistryKey) as ArrayList;
                if (r == null) { r = new ArrayList(); AppDomain.CurrentDomain.SetData(RegistryKey, r); }
                return r;
            }
        }

        internal static bool IsRegistered => mine != null;

        // Texts are given as functions and evaluated only in the menu, when the game language is already known.
        // paragraphs: description of the mod (the last one is highlighted, for example a keyboard shortcut).
        internal static void Register(string name, string version, bool isUpdate, Func<string> changes, Func<string[]> paragraphs, Action remember, Func<WindowTexts> t)
        {
            if (mine != null) return;
            textsSource = t;
            var w = new Hashtable
            {
                ["nazwa"] = name, ["wersja"] = version, ["akt"] = isUpdate, ["zmiany"] = "", ["akapity"] = new string[0],
                ["zapamietaj"] = remember, ["wersjaOkna"] = WindowVersion, ["zbuduj"] = (Action<ArrayList>)Build, ["usun"] = (Action)Remove,
            };
            w["odswiez"] = (Action)(() =>
            {
                try { w["zmiany"] = changes?.Invoke() ?? ""; } catch { }
                try { w["akapity"] = paragraphs?.Invoke() ?? new string[0]; } catch { }
                try { texts = textsSource?.Invoke() ?? new WindowTexts(); } catch { }
            });
            mine = w;
            Registry.Add(mine);
            waiter = new GameObject("NerdTV_Powitanie_" + name);
            waiter.AddComponent<WaitForMenu>();
            UnityEngine.Object.DontDestroyOnLoad(waiter);
        }

        // Mod disabled: the entry leaves the registry.
        internal static void Remove()
        {
            if (mine != null) { try { Registry.Remove(mine); } catch { } mine = null; }
            if (waiter != null) UnityEngine.Object.Destroy(waiter);
            waiter = null;
        }

        // Main menu = the "MainMenu" scene is loaded, nothing is being loaded and no city/editor is loaded.
        // Note: when the game starts, the menu is loaded ADDITIVELY and "IntroScreen" stays the active scene,
        // so we check whether the menu scene is loaded, not whether it is active.
        private static bool IsInMenu()
        {
            try
            {
                if (!UnityEngine.SceneManagement.SceneManager.GetSceneByName("MainMenu").isLoaded) return false;
                if (!ColossalFramework.Singleton<LoadingManager>.exists) return true;
                var lm = ColossalFramework.Singleton<LoadingManager>.instance;
                return !lm.m_currentlyLoading && !lm.m_loadingComplete;
            }
            catch { return false; }
        }

        private sealed class WaitForMenu : MonoBehaviour
        {
            private float waited;

            private void Update()
            {
                // The window ONLY in the main menu: earlier the game has not loaded its language yet (the texts would be in English)
                // and does not react to clicks for a moment. No fallback timeout: "Resume" in the launcher loads
                // a city without going through the menu; the window then waits until the player returns to the menu.
                if (!IsInMenu()) { waited = 0f; return; }
                waited += Time.unscaledDeltaTime;
                if (waited < 3f || UIView.GetAView() == null) return;
                // Another modal window (for example an old version of some mod's window): wait until it is gone.
                if (UIView.GetModalComponent() != null) { waited = 3f; return; }
                enabled = false;
                if (AppDomain.CurrentDomain.GetData(ShownKey) != null) return; // another mod has already shown the shared window
                AppDomain.CurrentDomain.SetData(ShownKey, true);

                var entries = new ArrayList(Registry);
                if (entries.Count == 0) return;
                foreach (Hashtable w in entries) try { ((Action)w["odswiez"])?.Invoke(); } catch { }
                Hashtable drawer = null;
                foreach (Hashtable w in entries)
                    if (drawer == null || (int)w["wersjaOkna"] > (int)drawer["wersjaOkna"]) drawer = w;
                try { ((Action<ArrayList>)drawer["zbuduj"])(entries); }
                catch (Exception e)
                {
                    Debug.Log("[NerdTV] welcome window: " + e);
                    AppDomain.CurrentDomain.SetData(ShownKey, null);
                }
            }
        }

        private static readonly Color32 WindowBackground = new Color32(20, 35, 42, 255);
        private static readonly Color32 HeaderBackground = new Color32(23, 42, 49, 255);
        private static readonly Color32 FooterBackground = new Color32(16, 28, 34, 255);
        private static readonly Color32 LightText = new Color32(239, 245, 253, 255);
        private static readonly Color32 SectionText = new Color32(255, 221, 140, 255);
        private static readonly Color32 ButtonColor = new Color32(244, 183, 64, 255);
        private static readonly Color32 DarkText = new Color32(15, 10, 2, 255);
        private static readonly Color32 ButtonHover = new Color32(255, 221, 140, 255);
        private static readonly Color32 Violet = new Color32(88, 101, 242, 255);
        private const float WindowWidth = 680f, Margin = 18f, ButtonWidth = 122f;
        private static readonly Color32 WarningText = new Color32(250, 199, 117, 255);

        // Warning in the game language (9 languages of CS1). The text is in this file because it is the same for all mods.
        private static string Warning()
        {
            string j = "en";
            try
            {
                var l = ColossalFramework.Globalization.LocaleManager.instance.language;
                if (!string.IsNullOrEmpty(l)) j = l.Substring(0, Math.Min(2, l.Length)).ToLowerInvariant();
            }
            catch { }
            switch (j)
            {
                case "pl": return "WAŻNE: zanim zaczniesz grać z naszymi modami, zrób kopię zapasową swoich zapisów (plików miast). Usunięcie moda nie psuje gry, ale może zepsuć zapis – niektóre mody (np. Limit Changer) zapisują w mieście dodatkowe dane i takie miasto może się nie wczytać bez moda. Używaj modów rozważnie.";
                case "de": return "WICHTIG: Erstelle vor dem Spielen mit unseren Mods eine Sicherungskopie deiner Spielstände (Stadtdateien). Das Entfernen eines Mods beschädigt nicht das Spiel, kann aber einen Spielstand beschädigen – manche Mods (z. B. Limit Changer) speichern zusätzliche Daten in der Stadt, die dann ohne den Mod eventuell nicht lädt. Nutze Mods mit Bedacht.";
                case "es": return "IMPORTANTE: antes de jugar con nuestros mods, haz una copia de seguridad de tus partidas guardadas (archivos de ciudad). Quitar un mod no rompe el juego, pero puede romper una partida: algunos mods (p. ej. Limit Changer) guardan datos extra en la ciudad y puede que no cargue sin el mod. Usa los mods con prudencia.";
                case "fr": return "IMPORTANT : avant de jouer avec nos mods, faites une copie de sauvegarde de vos parties (fichiers de ville). Retirer un mod ne casse pas le jeu, mais peut casser une sauvegarde – certains mods (ex. Limit Changer) enregistrent des données en plus dans la ville, qui risque de ne plus se charger sans le mod. Utilisez les mods avec prudence.";
                case "ko": return "중요: 저희 모드로 플레이하기 전에 세이브 파일(도시 파일)을 백업하세요. 모드를 제거해도 게임은 망가지지 않지만 세이브는 망가질 수 있습니다 – 일부 모드(예: Limit Changer)는 도시에 추가 데이터를 저장하므로 모드 없이는 도시가 불러와지지 않을 수 있습니다. 모드는 신중하게 사용하세요.";
                case "pt": return "IMPORTANTE: antes de jogar com nossos mods, faça uma cópia de segurança dos seus saves (arquivos de cidade). Remover um mod não estraga o jogo, mas pode estragar um save – alguns mods (ex.: Limit Changer) salvam dados extras na cidade, que pode não carregar sem o mod. Use os mods com cuidado.";
                case "ru": return "ВАЖНО: перед игрой с нашими модами сделайте резервную копию сохранений (файлов городов). Удаление мода не ломает игру, но может испортить сохранение – некоторые моды (например, Limit Changer) записывают в город дополнительные данные, и без мода такой город может не загрузиться. Используйте моды обдуманно.";
                case "zh": return "重要：在使用我们的模组游玩之前，请先备份你的存档（城市文件）。移除模组不会损坏游戏，但可能损坏存档——部分模组（如 Limit Changer）会在城市中保存额外数据，没有该模组时城市可能无法加载。请谨慎使用模组。";
                default: return "IMPORTANT: before playing with our mods, make a backup copy of your saves (city files). Removing a mod won't break the game, but it can break a save – some mods (e.g. Limit Changer) store extra data in the city, and that city may not load without the mod. Use mods with care.";
            }
        }

        private static void Build(ArrayList entries)
        {
            var view = UIView.GetAView();
            var window = view.AddUIComponent(typeof(UIPanel)) as UIPanel;
            window.name = "NerdTV_OknoPowitania";
            window.backgroundSprite = "GenericPanelWhite";
            window.color = WindowBackground;
            window.width = WindowWidth;
            window.zOrder = 10000;

            var header = window.AddUIComponent<UIPanel>();
            header.backgroundSprite = "GenericPanelWhite";
            header.color = HeaderBackground;
            header.size = new Vector2(WindowWidth, 44f);
            header.relativePosition = Vector3.zero;
            var dragHandle = window.AddUIComponent<UIDragHandle>();
            dragHandle.target = window;
            dragHandle.size = new Vector2(WindowWidth, 44f);
            dragHandle.relativePosition = Vector3.zero;

            bool allUpdates = true;
            foreach (Hashtable w in entries) if (!(bool)w["akt"]) allUpdates = false;
            var first = (Hashtable)entries[0];
            var title = window.AddUIComponent<UILabel>();
            title.text = entries.Count == 1
                ? ((bool)first["akt"] ? string.Format(texts.UpdatedTo, first["nazwa"], first["wersja"]) : string.Format(texts.Welcome, first["nazwa"]))
                : (allUpdates ? texts.UpdatesMany : texts.WelcomeMany);
            title.textScale = 1.1f;
            title.textColor = LightText;
            title.relativePosition = new Vector3(Margin, 13f);

            var badge = window.AddUIComponent<UILabel>();
            badge.text = "NerdTV";
            badge.autoSize = false;
            badge.size = new Vector2(62f, 20f);
            badge.textAlignment = UIHorizontalAlignment.Center;
            badge.verticalAlignment = UIVerticalAlignment.Middle;
            badge.padding = new RectOffset(0, 0, 3, 0);
            badge.textScale = .75f;
            badge.backgroundSprite = "GenericPanelWhite";
            badge.color = LightText;
            badge.textColor = new Color32(35, 25, 8, 255);
            badge.relativePosition = new Vector3(WindowWidth - 62f - Margin, 12f);

            // Content in a scrollable panel: with several mods it may not fit on the screen.
            var content = window.AddUIComponent<UIScrollablePanel>();
            content.width = WindowWidth - 2f * Margin;
            content.relativePosition = new Vector3(Margin, 52f);
            content.clipChildren = true;
            content.scrollWheelDirection = UIOrientation.Vertical;
            content.builtinKeyNavigation = true;

            float y = 6f;
            // Warning about backing up saves at the very top of every window.
            y = Paragraph(content, Warning(), WarningText, .85f, y);
            Line(content, y); y += 14f;
            bool many = entries.Count > 1;
            for (int i = 0; i < entries.Count; i++)
            {
                var w = (Hashtable)entries[i];
                bool isUpdate = (bool)w["akt"];
                if (many)
                {
                    if (i > 0) { Line(content, y); y += 14f; }
                    y = Paragraph(content, w["nazwa"] + " " + w["wersja"] + (isUpdate ? "" : "  · " + texts.New), LightText, 1f, y) - 4f;
                }
                if (isUpdate)
                {
                    y = Paragraph(content, texts.WhatsNew, SectionText, .9f, y) - 6f;
                    y = Paragraph(content, (string)w["zmiany"], LightText, .85f, y);
                    if (many) continue;      // with several mods only the changes; the description is known from the first run
                    Line(content, y); y += 14f;
                }
                var paragraphs = (string[])w["akapity"];
                for (int a = 0; a < paragraphs.Length; a++)
                    y = Paragraph(content, paragraphs[a], a == paragraphs.Length - 1 && paragraphs.Length > 1 ? SectionText : LightText, .85f, y);
            }
            float maxHeight = Mathf.Round(view.fixedHeight * .7f);
            content.height = Mathf.Min(y, maxHeight);
            if (y > maxHeight) Scrollbar(window, content);

            float footerY = 52f + content.height + 6f;
            var footer = window.AddUIComponent<UIPanel>();
            footer.backgroundSprite = "GenericPanelWhite";
            footer.color = FooterBackground;
            footer.size = new Vector2(WindowWidth, 54f);
            footer.relativePosition = new Vector3(0f, footerY);

            float gap = (WindowWidth - 2f * Margin - 5f * ButtonWidth) / 4f;
            var discord = FooterButton(footer, "Discord", Violet, new Color32(121, 131, 245, 255));
            discord.relativePosition = new Vector3(Margin, 12f);
            discord.eventClick += (c, e) => Application.OpenURL(Discord);
            var bmc = FooterButton(footer, "Buy Me a Coffee", new Color32(196, 120, 20, 255), new Color32(226, 156, 52, 255));
            bmc.relativePosition = new Vector3(Margin + ButtonWidth + gap, 12f);
            bmc.eventClick += (c, e) => Application.OpenURL(BuyMeACoffee);
            var tipply = FooterButton(footer, "Tipply", new Color32(170, 60, 120, 255), new Color32(205, 92, 155, 255));
            tipply.relativePosition = new Vector3(Margin + 2f * (ButtonWidth + gap), 12f);
            tipply.eventClick += (c, e) => Application.OpenURL(Tipply);
            var later = FooterButton(footer, texts.RemindLater, new Color32(38, 61, 70, 255), new Color32(42, 68, 78, 255));
            later.relativePosition = new Vector3(Margin + 3f * (ButtonWidth + gap), 12f);
            later.eventClick += (c, e) => Close(window, entries, false);
            var ok = FooterButton(footer, texts.DontShowAgain, ButtonColor, ButtonHover);
            ok.relativePosition = new Vector3(WindowWidth - ButtonWidth - Margin, 12f);
            ok.eventClick += (c, e) => Close(window, entries, true);

            window.height = footerY + 54f;
            window.relativePosition = new Vector3(Mathf.Round((view.fixedWidth - WindowWidth) * .5f), Mathf.Round((view.fixedHeight - window.height) * .5f));
            window.BringToFront();
            UIView.PushModal(window);
            window.Focus();
        }

        private static void Close(UIPanel window, ArrayList entries, bool remember)
        {
            foreach (Hashtable w in entries)
            {
                if (remember) try { ((Action)w["zapamietaj"])?.Invoke(); } catch (Exception e) { Debug.Log("[NerdTV] storing the marker: " + e.Message); }
                try { ((Action)w["usun"])?.Invoke(); } catch { }
            }
            try { if (window != null && UIView.GetModalComponent() == window) UIView.PopModal(); } catch { }
            if (window != null) UnityEngine.Object.Destroy(window.gameObject);
        }

        private static void Line(UIComponent parent, float y)
        {
            var l = parent.AddUIComponent<UIPanel>();
            l.backgroundSprite = "EmptySprite";   // GenericPanelWhite cannot be thinner than 14 px
            l.color = new Color32(70, 100, 111, 255);
            l.size = new Vector2(WindowWidth - 2f * Margin, 1f);
            l.relativePosition = new Vector3(0f, y);
        }

        private static float Paragraph(UIComponent parent, string text, Color32 color, float scale, float y)
        {
            if (string.IsNullOrEmpty(text)) return y;
            var l = parent.AddUIComponent<UILabel>();
            l.autoSize = false; l.wordWrap = true; l.autoHeight = true;
            l.width = WindowWidth - 2f * Margin;
            l.textScale = scale;
            l.textColor = color;
            if (y <= 6f) l.padding = new RectOffset(0, 0, 6, 0);   // first line: the panel cuts off what is above the label, and with it the dot of a capital Z
            l.text = text;
            l.relativePosition = new Vector3(0f, y);
            return y + l.height + 12f;
        }

        private static void Scrollbar(UIPanel window, UIScrollablePanel content)
        {
            var p = window.AddUIComponent<UIScrollbar>();
            p.orientation = UIOrientation.Vertical;
            p.size = new Vector2(8f, content.height);
            p.relativePosition = new Vector3(WindowWidth - 10f, content.relativePosition.y);
            p.minValue = 0f; p.incrementAmount = 40f;
            var track = p.AddUIComponent<UISlicedSprite>();
            track.spriteName = "ScrollbarTrack"; track.size = p.size; track.relativePosition = Vector3.zero;
            p.trackObject = track;
            var thumb = track.AddUIComponent<UISlicedSprite>();
            thumb.spriteName = "ScrollbarThumb"; thumb.width = 8f; thumb.relativePosition = Vector3.zero;
            thumb.color = new Color32(244, 183, 64, 255);
            p.thumbObject = thumb;
            content.verticalScrollbar = p;
        }

        private static UIButton FooterButton(UIComponent parent, string text, Color32 color, Color32 hover)
        {
            var b = parent.AddUIComponent<UIButton>();
            b.text = text;
            b.normalBgSprite = b.hoveredBgSprite = b.pressedBgSprite = b.focusedBgSprite = "GenericPanelWhite";
            b.color = color; b.hoveredColor = hover; b.pressedColor = hover; b.focusedColor = color;
            b.textColor = b.hoveredTextColor = b.pressedTextColor = b.focusedTextColor = color.Equals(ButtonColor) ? DarkText : new Color32(255, 255, 255, 255);
            // Dark letters this small look pale in the game (thin edges): drawn twice, half a pixel apart. An outline would blur them.
            if (color.Equals(ButtonColor)) { b.useDropShadow = true; b.dropShadowColor = DarkText; b.dropShadowOffset = new Vector2(.5f, 0f); }
            b.size = new Vector2(ButtonWidth, 30f);
            b.textVerticalAlignment = UIVerticalAlignment.Middle;
            b.textHorizontalAlignment = UIHorizontalAlignment.Center;
            // The game font has an empty margin under the letters; without this the label sits too high.
            b.textPadding = new RectOffset(0, 0, 4, 0);
            // Longer labels (for example French): a smaller font, so that nothing gets cut off.
            b.textScale = text.Length <= 19 ? .68f : Mathf.Max(.5f, .68f * 19f / text.Length);
            return b;
        }
    }
}
