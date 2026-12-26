using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace BetterTogether
{
    // One group in the view: whom the camera follows (members[0]) and who goes along. Created on the simulation thread, read by the UI.
    internal sealed class GroupView
    {
        internal const byte Leads = 0, Walks = 1, Driver = 2, Waiting = 3, GettingIn = 4, InCar = 5, AtSchool = 6;
        internal int kind;                 // Logic.Group*
        internal uint[] members;               // members[0] = the leader (followed by the camera)
        internal bool takesKid, fetchesKid;  // school run that is not a walking group of its own (see Logic.Matches)
        internal byte[] role;
        internal long Key => Logic.Key(kind, members[0]);
    }

    // Window with counters (Alt+B or options). The parts of the mod collect the numbers since the city was loaded; the "now" numbers are counted
    // by the simulation thread once a second and only while the window is open. Nothing goes into the saved city.
    internal static class Statistics
    {
        internal const int NoValue = -1;              // nothing to show (a dash in the window)
        internal static readonly int[] Now = new int[RowCount], Total = new int[RowCount];
        internal const int RowCount = 18;
        const int MaxGroups = 300;
        static StatsWindow window;
        static bool isOpen;                       // Do NOT keep it in the settings: after a city is loaded the window has to be closed
        static float nextTime;
        static volatile bool inCity, counting;
        // View of groups: a new list every second (simulation thread); the UI only reads the reference.
        static volatile List<GroupView> groups = new List<GroupView>();
        static readonly List<long> keys = new List<long>();
        internal static long Selected = -1;         // key of the group followed by the camera (−1 = none)
        internal static GroupView LastSeen;       // last seen version of the selected group (it leaves the list when it arrives)
        internal static bool Arrived;
        // Which groups "Show group" and "Next group" look for. Session only, never saved.
        internal static volatile GroupFilter Filter;

        internal static void Start() { inCity = true; isOpen = false; counting = false; nextTime = 0f; Reset(); }
        internal static void Stop() { inCity = false; isOpen = false; Close(); Reset(); }
        static void Reset() { groups = new List<GroupView>(); Filter = GroupFilter.All; Selected = -1; LastSeen = null; Arrived = false; }
        static void Close() { if (window != null) UnityEngine.Object.Destroy(window.gameObject); window = null; }

        internal static void SetOpen(bool v) { isOpen = v && inCity; }
        internal static void Show() => SetOpen(true);

        // Main thread, every rendered frame.
        internal static void OnFrame()
        {
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr);
            if (alt && Input.GetKeyDown(KeyCode.B)) SetOpen(!isOpen);
            if (!inCity || !isOpen) { if (window != null) Close(); return; }
            if (window == null)
            {
                var v = UIView.GetAView();
                if (v == null) return;
                window = (StatsWindow)v.AddUIComponent(typeof(StatsWindow));
                nextTime = 0f;
            }
            if (Time.unscaledTime < nextTime) return;
            nextTime = Time.unscaledTime + 1f;
            Refresh();
            if (counting) return;
            counting = true;
            Game.SM.AddAction(() => { try { Count(); } catch (Exception e) { Debug.LogError("[Better Together] statistics: " + e); } counting = false; });
        }

        static void Refresh()
        {
            var l = groups;
            GroupView w = null;
            if (Selected != -1) foreach (var g in l) if (g.Key == Selected) { w = g; break; }
            if (w != null) { LastSeen = w; Arrived = false; } else if (LastSeen != null) Arrived = true;
            if (window != null) window.Refresh();
        }

        // Same order as in StatsWindow.BuildRows.
        static void Count()
        {
            Families.Count(out int outings, out int returns, out int householdMembers, out int toSchool, out int fetchingChild, out int withChild, out int touristGroups, out int tourists);
            SharedRides.Count(out int drivers, out int toWork, out int fromWork, out int waitingCount, out int drivenToSchool, out int drivenFromSchool);
            Families.CountWalks(out int exerciseGroups, out int walkGroups);
            int i = 0;
            SetRow(i++, outings, Families.Outings);
            SetRow(i++, returns, Families.Returns);
            SetRow(i++, householdMembers, Families.HouseholdMembersJoined);
            SetRow(i++, toSchool, Families.WalkedToSchool);
            SetRow(i++, drivenToSchool, SharedRides.ChildrenDrivenToSchool);
            SetRow(i++, fetchingChild, Children.AdultsSent);
            SetRow(i++, withChild, Children.FetchedOnFoot);
            SetRow(i++, drivenFromSchool, SharedRides.ChildrenDrivenFromSchool);
            SetRow(i++, NoValue, Children.KeptHome + Children.TurnedBack);
            SetRow(i++, drivers, SharedRides.DriversWithRiders);
            SetRow(i++, toWork, SharedRides.DrivenToWork);
            SetRow(i++, fromWork, SharedRides.DrivenHome);
            SetRow(i++, waitingCount, NoValue);
            SetRow(i++, NoValue, Shopping.AfterWork);
            SetRow(i++, touristGroups, Tourists.Trips);
            SetRow(i++, tourists, Tourists.Joined);
            SetRow(i++, exerciseGroups, DailyWalks.ExerciseGroups);
            SetRow(i++, walkGroups, DailyWalks.WalkGroups);

            var l = new List<GroupView>();
            var filter = Filter;
            long followed = Selected;
            Families.CollectView(l, MaxGroups, filter, followed);
            SharedRides.CollectView(l, MaxGroups, filter, followed);
            Statistics.groups = l;
        }

        static void SetRow(int i, int now, int total) { Now[i] = now; Total[i] = total; }

        // "Show group" (next = false) and "Next group" (true). Main thread (a click).
        internal static void Select(bool next)
        {
            // The list may still hold the followed group, or be a second old after a filter change.
            var l = groups.FindAll(g => Logic.Matches(Filter, g.kind, g.takesKid, g.fetchesKid));
            keys.Clear();
            foreach (var g in l) keys.Add(g.Key);
            int i = next ? Logic.NextIndex(keys, Selected) : Logic.CurrentIndex(keys, Selected);
            if (i < 0) { Selected = -1; LastSeen = null; Arrived = false; if (window != null) window.Refresh(); return; }
            var w = l[i];
            Selected = w.Key; LastSeen = w; Arrived = false;
            Follow(w.members[0]);
            if (window != null) window.Refresh();
        }

        // A filter button (UI thread): drop the current choice and ask for a fresh list right away.
        internal static void SetFilter(GroupFilter filter)
        {
            Filter = filter;
            groups = new List<GroupView>(); Selected = -1; LastSeen = null; Arrived = false;
            nextTime = 0f;
            if (window != null) window.Refresh();
        }

        // The camera follows the citizen: on foot the citizen, in a car the car, in a building it stays at the building (CameraController.FollowTarget).
        static void Follow(uint citizen)
        {
            var camera = ToolsModifierControl.cameraController;
            if ((object)camera == null || citizen == 0) return;
            var id = new InstanceID { Citizen = citizen };
            if (!InstanceManager.IsValid(id)) return;
            Vector3 where = camera.m_targetPosition;
            if (InstanceManager.GetPosition(InstanceManager.GetLocation(id), out Vector3 p, out Quaternion _, out Vector3 _)) where = p;
            if (camera.HasTarget(id)) camera.ClearTarget();      // clicked again: move there again (SetTarget ignores the same target)
            camera.SetTarget(id, where, true);
        }

        internal static string CitizenName(uint o)
        {
            try { return Singleton<CitizenManager>.instance.GetCitizenName(o) ?? "?"; } catch { return "?"; }
        }
    }

    // Shared style of NerdTV windows.
    public sealed class StatsWindow : UIPanel
    {
        const float WindowWidth = 500f, HeaderHeight = 44f, FooterHeight = 24f, Margin = 16f, RowHeight = 20f, NumberWidth = 84f, ButtonHeight = 26f;
        const int GroupLines = 5;
        static readonly Color32 SectionColor = new Color32(255, 221, 140, 255), TextColor = new Color32(239, 245, 253, 255), WindowBackground = new Color32(20, 35, 42, 255),
            HeaderBackground = new Color32(23, 42, 49, 255), FooterBackground = new Color32(16, 28, 34, 255), BadgeText = new Color32(35, 25, 8, 255), Accent = new Color32(244, 183, 64, 255),
            ButtonBackground = new Color32(38, 61, 70, 255), ButtonHover = new Color32(42, 68, 78, 255);
        readonly UILabel[] now = new UILabel[Statistics.RowCount], total = new UILabel[Statistics.RowCount];
        readonly UILabel[] lines = new UILabel[GroupLines];
        UILabel groupTitle;
        readonly UIPanel[] filterButtons = new UIPanel[9];
        readonly UILabel[] filterLabels = new UILabel[9];
        int rowCount;
        float y;

        public override void Start()
        {
            base.Start();
            name = "BetterTogether_StatsWindow";
            backgroundSprite = "GenericPanelWhite";
            color = WindowBackground;
            width = WindowWidth;
            canFocus = true;
            isInteractive = true;
            Background(0f, HeaderHeight, HeaderBackground);
            var title = Label(Mod.ModName, Margin, 13f, WindowWidth - 140f, 1.15f, TextColor, UIHorizontalAlignment.Left);
            title.height = 22f;
            var badge = Label("NerdTV", WindowWidth - 112f, 14f, 62f, .75f, BadgeText, UIHorizontalAlignment.Center);
            badge.backgroundSprite = "GenericPanelWhite"; badge.color = TextColor; badge.height = 20f;
            badge.verticalAlignment = UIVerticalAlignment.Middle; badge.padding = new RectOffset(0, 0, 3, 0);
            var dragHandle = AddUIComponent<UIDragHandle>();
            dragHandle.target = this; dragHandle.relativePosition = Vector3.zero; dragHandle.size = new Vector2(WindowWidth - 44f, HeaderHeight);
            dragHandle.eventMouseUp += (c, e) => { Settings.WindowX.value = relativePosition.x; Settings.WindowY.value = relativePosition.y; };
            var close = AddUIComponent<UIButton>();
            close.normalBgSprite = "buttonclose"; close.hoveredBgSprite = "buttonclosehover"; close.pressedBgSprite = "buttonclosepressed";
            close.size = new Vector2(32f, 32f); close.relativePosition = new Vector3(WindowWidth - 40f, 6f);
            close.eventClick += (c, e) => Statistics.SetOpen(false);

            y = HeaderHeight + 10f;
            Label(Mod.T("teraz", "now"), NowX, y, NumberWidth, .72f, SectionColor, UIHorizontalAlignment.Right);
            Label(Mod.T("razem", "total"), TotalX, y, NumberWidth, .72f, SectionColor, UIHorizontalAlignment.Right);
            BuildRows();
            BuildGroupSection();
            y += 8f;
            Background(y, FooterHeight, FooterBackground);
            Label("Alt+B – " + Mod.T("pokaż/ukryj", "show/hide") + " · " + Mod.T("razem = od wczytania miasta", "total = since the city was loaded"), Margin, y + 5f, WindowWidth - 2 * Margin, .72f, SectionColor, UIHorizontalAlignment.Left);
            height = y + FooterHeight;
            var v = GetUIView();
            float px = Settings.WindowX.value, py = Settings.WindowY.value;
            if (v != null) { px = Mathf.Clamp(px, 0f, Mathf.Max(0f, v.fixedWidth * 1f - WindowWidth)); py = Mathf.Clamp(py, 0f, Mathf.Max(0f, v.fixedHeight - height)); }
            relativePosition = new Vector3(px, py);
            Refresh();
        }

        const float TotalX = WindowWidth - Margin - NumberWidth, NowX = TotalX - NumberWidth;

        // Same order as in Statistics.Count.
        void BuildRows()
        {
            Section(Mod.T("Rodziny", "Families"));
            Row(Mod.T("Wspólne wyjścia z domu", "Trips out together"));
            Row(Mod.T("Wspólne powroty do domu", "Trips home together"));
            Row(Mod.T("Domownicy, którzy poszli razem", "Family members who came along"));
            Section(Mod.T("Dzieci i szkoła", "Kids and school"));
            Row(Mod.T("Odprowadzone do szkoły", "Walked to school"));
            Row(Mod.T("Podwiezione do szkoły autem", "Driven to school"));
            Row(Mod.T("Dorośli w drodze po dziecko", "Adults going to pick up a kid"));
            Row(Mod.T("Odebrane ze szkoły pieszo", "Picked up from school on foot"));
            Row(Mod.T("Odebrane ze szkoły autem", "Picked up from school by car"));
            Row(Mod.T("Nie poszły same w miasto", "Kept from wandering off alone"));
            Section(Mod.T("Droga do pracy", "Going to work"));
            Row(Mod.T("Kierowcy, którzy kogoś zabrali", "Drivers who gave a ride"));
            Row(Mod.T("Podwiezieni do pracy", "People driven to work"));
            Row(Mod.T("Odwiezieni z pracy", "People driven home from work"));
            Row(Mod.T("Czekają przy drodze na auto", "Waiting by the road for a ride"));
            Row(Mod.T("Zakupy w drodze z pracy", "Shopping on the way home"));
            Section(Mod.T("Turyści", "Tourists"));
            Row(Mod.T("Wspólne wycieczki", "Group trips"));
            Row(Mod.T("Turyści, którzy dołączyli do grupy", "Tourists who joined a group"));
            Section(Mod.T("Ruch codzienny", "Daily exercise"));
            Row(Mod.T("Poranna gimnastyka w parku", "Morning exercise in the park"));
            Row(Mod.T("Wieczorne spacery", "Evening walks"));
        }

        // "Show group": the filter, two buttons, the group's description and who is in it.
        void BuildGroupSection()
        {
            Section(Mod.T("Grupy w drodze", "Groups on the move"));
            BuildFilter();
            float width = (WindowWidth - 2 * Margin - 10f) / 2f;
            Button(Mod.T("Pokaż grupę", "Show group"), Margin, y, width, () => Statistics.Select(false));
            Button(Mod.T("Następna grupa", "Next group"), Margin + width + 10f, y, width, () => Statistics.Select(true));
            y += ButtonHeight + 8f;
            groupTitle = Label("", Margin, y, WindowWidth - 2 * Margin, .8f, SectionColor, UIHorizontalAlignment.Left);
            y += RowHeight;
            for (int i = 0; i < GroupLines; i++) { lines[i] = Label("", Margin + 8f, y, WindowWidth - 2 * Margin - 8f, .78f, TextColor, UIHorizontalAlignment.Left); y += RowHeight - 2f; }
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
            float width = (WindowWidth - 2 * Margin - 2 * gap) / 3f;
            for (int i = 0; i < names.Length; i++)
            {
                var filter = (GroupFilter)i;
                var p = AddUIComponent<UIPanel>();
                p.name = "BetterTogether_Filter" + filter;
                p.backgroundSprite = "GenericPanelWhite"; p.size = new Vector2(width, rowHeight); p.isInteractive = true;
                p.relativePosition = new Vector3(Margin + (i % 3) * (width + gap), y + (i / 3) * (rowHeight + gap));
                var l = p.AddUIComponent<UILabel>();
                l.autoSize = false; l.size = new Vector2(width - 4f, 16f); l.textScale = .75f; l.textAlignment = UIHorizontalAlignment.Center;
                l.text = names[i]; l.relativePosition = new Vector3(2f, (rowHeight - 16f) / 2f + 2f); l.isInteractive = false;
                p.eventClicked += (c, e) =>
                {
                    clicked = false;
                    try { Statistics.SetFilter(filter); } catch (Exception ex) { Debug.LogError("[Better Together] group filter: " + ex); }
                };
                p.eventMouseEnter += (c, e) => { if (Statistics.Filter != filter) p.color = ButtonHover; };
                p.eventMouseLeave += (c, e) => PaintFilter();
                filterButtons[i] = p; filterLabels[i] = l;
            }
            y += 3 * rowHeight + 2 * gap + 8f;
            PaintFilter();
        }

        // The selected choice is amber with dark text (style A).
        void PaintFilter()
        {
            for (int i = 0; i < filterButtons.Length; i++)
            {
                if (filterButtons[i] == null) continue;
                bool selected = (int)Statistics.Filter == i;
                filterButtons[i].color = selected ? Accent : ButtonBackground;
                filterLabels[i].textColor = selected ? BadgeText : TextColor;
            }
        }

        void Section(string t) { if (rowCount > 0) y += 8f; Label(t, Margin, y, NowX - Margin, .85f, SectionColor, UIHorizontalAlignment.Left); y += RowHeight + 2f; }

        void Row(string t)
        {
            Label(t, Margin + 8f, y, NowX - Margin - 8f, .8f, TextColor, UIHorizontalAlignment.Left);
            now[rowCount] = Label("", NowX, y, NumberWidth, .8f, Accent, UIHorizontalAlignment.Right);
            total[rowCount++] = Label("", TotalX, y, NumberWidth, .8f, TextColor, UIHorizontalAlignment.Right);
            y += RowHeight;
        }

        internal void Refresh()
        {
            for (int i = 0; i < rowCount; i++) { now[i].text = FormatNumber(Statistics.Now[i]); total[i].text = FormatNumber(Statistics.Total[i]); }
            if (groupTitle == null) return;
            PaintFilter();
            var w = Statistics.LastSeen;
            if (w == null)
            {
                groupTitle.text = Statistics.Selected == -1 && Statistics.LastSeen == null && clicked
                    ? Statistics.Filter == GroupFilter.All
                        ? Mod.T("Nikt teraz nie idzie razem. Spróbuj za chwilę.", "No group on the move right now. Try again in a moment.")
                        : Mod.T("Takiej grupy teraz nie ma. Spróbuj za chwilę.", "No group of this kind right now. Try again in a moment.")
                    : Mod.T("Kamera pojedzie za grupą i pokaże, kto w niej idzie.", "The camera follows a group and shows who is in it.");
                for (int i = 0; i < GroupLines; i++) lines[i].text = "";
                return;
            }
            string description = KindName(w.kind) + " · " + string.Format(Mod.T("osób: {0}", "people: {0}"), w.members.Length);
            if (Statistics.Arrived) description += " · " + Mod.T("dotarli na miejsce", "arrived");
            groupTitle.text = description;
            for (int i = 0; i < GroupLines; i++)
            {
                if (i >= w.members.Length) { lines[i].text = ""; continue; }
                if (i == GroupLines - 1 && w.members.Length > GroupLines) { lines[i].text = string.Format(Mod.T("i jeszcze {0}", "and {0} more"), w.members.Length - i); continue; }
                lines[i].text = Statistics.CitizenName(w.members[i]) + " – " + RoleName(w.members[i], w.role[i]);
            }
        }

        bool clicked;

        static string KindName(int r)
        {
            switch (r)
            {
                case Logic.GroupOuting: return Mod.T("Rodzina wychodzi razem", "Family out together");
                case Logic.GroupReturn: return Mod.T("Wracają razem do domu", "Going home together");
                case Logic.GroupToSchool: return Mod.T("Rodzic odprowadza dziecko do szkoły", "Walking a kid to school");
                case Logic.GroupFetchChild: return Mod.T("Dorosły idzie po dziecko do szkoły", "Going to pick up a kid from school");
                case Logic.GroupTourists: return Mod.T("Turyści zwiedzają razem", "Tourists sightseeing together");
                case Logic.GroupExercise: return Mod.T("Poranna gimnastyka w parku", "Morning exercise in the park");
                case Logic.GroupWalk: return Mod.T("Wieczorny spacer", "Evening walk");
                default: return Mod.T("Wspólny dojazd", "Shared ride");
            }
        }

        static string RoleName(uint o, byte role)
        {
            switch (role)
            {
                case GroupView.Leads: return Mod.T("prowadzi", "leads");
                case GroupView.Driver: return Mod.T("kierowca", "driver");
                case GroupView.Waiting: return Mod.T("czeka na podwózkę", "waiting for the ride");
                case GroupView.GettingIn: return Mod.T("wsiada", "getting in");
                case GroupView.InCar: return Mod.T("w aucie", "in the car");
                case GroupView.AtSchool: return Mod.T("czeka w szkole", "waiting at school");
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

        static string FormatNumber(int n) => n == Statistics.NoValue ? "–" : n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');

        void Button(string text, float x, float top, float width, Action onClick)
        {
            var p = AddUIComponent<UIPanel>();
            p.backgroundSprite = "GenericPanelWhite"; p.color = ButtonBackground; p.size = new Vector2(width, ButtonHeight); p.relativePosition = new Vector3(x, top);
            p.isInteractive = true;
            var l = p.AddUIComponent<UILabel>();
            l.autoSize = false; l.size = new Vector2(width - 8f, 18f); l.textScale = .85f; l.textColor = TextColor; l.textAlignment = UIHorizontalAlignment.Center;
            l.text = text; l.relativePosition = new Vector3(4f, (ButtonHeight - 18f) / 2f + 2f); l.isInteractive = false;
            p.eventClicked += (c, e) =>
            {
                clicked = true;
                try { onClick(); } catch (Exception ex) { Debug.LogError("[Better Together] show group: " + ex); }
            };
            p.eventMouseEnter += (c, e) => p.color = ButtonHover;
            p.eventMouseLeave += (c, e) => p.color = ButtonBackground;
        }

        void Background(float top, float height, Color32 color)
        {
            var p = AddUIComponent<UIPanel>();
            p.backgroundSprite = "GenericPanelWhite"; p.color = color; p.size = new Vector2(WindowWidth, height); p.relativePosition = new Vector3(0f, top);
        }

        UILabel Label(string t, float x, float top, float width, float scale, Color32 color, UIHorizontalAlignment alignment)
        {
            var l = AddUIComponent<UILabel>();
            l.autoSize = false; l.size = new Vector2(width, 18f); l.textScale = scale; l.textColor = color; l.textAlignment = alignment;
            l.text = t; l.relativePosition = new Vector3(x, top);
            return l;
        }
    }
}
