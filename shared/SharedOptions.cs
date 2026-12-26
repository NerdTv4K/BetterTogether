using System;
using ColossalFramework.UI;
using ICities;
using UnityEngine;

// SHARED options page of NerdTV mods.
// The same file is compiled into each of our mods; do not edit the copies separately.
//
// The page is built FROM SCRATCH out of our own elements with a manually counted y position (no game templates
// and none of their autoLayout), so nothing overlaps. Usage in OnSettingsUI:
//   var s = new OptionsPage(helper);
//   s.Group("Title"); s.Slider(...); s.Checkbox(...); s.Description("...");
//   s.Finish();
// If anything fails, the constructor/method throws, and the mod then builds the game's plain options.
namespace NerdTVShared
{
    internal sealed class OptionsPage
    {
        // Style A colours, common to all NerdTV mods.
        private static readonly Color32 Background = new Color32(11, 20, 24, 255);             // #0b1418 inset
        private static readonly Color32 Tile = new Color32(38, 61, 70, 255);           // #263d46 tile
        private static readonly Color32 Stroke = new Color32(70, 100, 111, 255);       // #46646f stroke
        private static readonly Color32 LightText = new Color32(239, 245, 253, 255);        // #eff5fd text
        private static readonly Color32 Dark = new Color32(34, 46, 62, 255);           // #222e3e
        private static readonly Color32 Accent = new Color32(244, 183, 64, 255);   // #f4b740 accent
        private static readonly Color32 TextOnAccent = new Color32(35, 25, 8, 255);       // #231908 text on accent
        private static readonly Color32 DescriptionText = new Color32(181, 198, 220, 255);    // #b5c6dc
        private static readonly Color32 HoverText = new Color32(255, 221, 140, 255);    // #ffdd8c
        private static readonly Color32 HoverBackground = new Color32(42, 68, 78, 255);    // #2a444e

        private const string WhiteSprite = "GenericPanelWhite";
        private const float Indent = 26f;      // indent of the checkbox label and the descriptions
        private const float BoxSize = 16f;         // side of the checkbox square
        private const float RowGap = 10f;
        private const float GapAfterDescription = 16f;

        private readonly UIPanel page;
        private readonly float width;
        private float y;

        internal OptionsPage(UIHelperBase helper)
        {
            var container = (helper as UIHelper)?.self as UIComponent;
            if (container == null) throw new InvalidOperationException("no options page");
            page = container.AddUIComponent<UIPanel>();
            page.name = "NerdTV_strona";
            page.autoLayout = false;
            width = Mathf.Max(560f, container.width - 40f);
            page.width = width;
            page.height = 10f;
        }

        // Header bar of a group, as in NerdTV windows.
        internal void Group(string title)
        {
            if (y > 0f) y += 8f;
            var bar = Panel(page, Tile, true);
            bar.relativePosition = new Vector3(0f, y);
            var l = Label(bar, title, 1.05f, LightText);
            bar.size = new Vector2(width, l.height + 12f);
            l.relativePosition = new Vector3(10f, (bar.height - l.height) / 2f);
            y += bar.height + 12f;
        }

        // locked: visible, dimmed, cannot be clicked (for example a limit that is always on in the given mode).
        internal void Checkbox(string text, bool value, Action<bool> onChange, bool locked = false)
        {
            var row = page.AddUIComponent<UIPanel>();
            row.relativePosition = new Vector3(0f, y);
            var l = Label(row, text, 1f, locked ? DescriptionText : LightText);
            if (l.width > width - Indent)
            {
                // A long label: wrapped inside the page instead of running out of the window.
                l.autoSize = false;
                l.wordWrap = true;
                l.width = width - Indent;
                l.autoHeight = true;
                l.text = text;
            }
            float h = Mathf.Max(l.height, BoxSize + 4f);
            row.size = new Vector2(width, h);
            l.relativePosition = new Vector3(Indent, (h - l.height) / 2f);

            // The square at the middle of the label's height (the font has an empty margin under the letters → 1 px higher).
            var frame = Panel(row, Stroke);
            frame.size = new Vector2(BoxSize, BoxSize);
            frame.relativePosition = new Vector3(0f, Mathf.Round((h - BoxSize) / 2f) - 1f);
            var box = Panel(frame, Background);
            box.size = new Vector2(BoxSize - 2f, BoxSize - 2f);
            box.relativePosition = new Vector3(1f, 1f);
            var mark = Panel(box, Accent);
            mark.size = new Vector2(BoxSize - 8f, BoxSize - 8f);
            mark.relativePosition = new Vector3(3f, 3f);
            mark.isVisible = value;

            if (locked)
            {
                frame.opacity = 0.6f;
                y += h + RowGap;
                return;
            }

            bool state = value;
            row.isInteractive = true;
            row.eventClicked += (c, e) =>
            {
                try { state = !state; mark.isVisible = state; onChange(state); }
                catch (Exception ex) { Debug.Log("[NerdTV] options, checkbox: " + ex.Message); }
            };
            row.eventMouseEnter += (c, e) => l.textColor = HoverText;
            row.eventMouseLeave += (c, e) => l.textColor = LightText;
            y += h + RowGap;
        }

        // Title with the value in one line, below it the slider track (6 px track, accent fill, light thumb).
        internal void Slider(string title, float min, float max, float step, float value, Func<float, string> format, Action<float> onChange, bool indented = false)
        {
            float x = indented ? Indent : 0f;
            var l = Label(page, title + ": " + format(value), 1f, LightText);
            l.relativePosition = new Vector3(x, y);
            y += l.height + 6f;

            const float height = 18f, track = 6f, thumbWidth = 12f;
            float length = Mathf.Min(420f, width - x - 20f);
            var s = page.AddUIComponent<UISlider>();
            s.size = new Vector2(length, height);
            s.relativePosition = new Vector3(x, y);
            s.minValue = min; s.maxValue = max; s.stepSize = step;

            var t = Panel(s, Dark);
            t.size = new Vector2(length, track);
            t.relativePosition = new Vector3(0f, (height - track) / 2f);
            var fill = Panel(s, Accent);
            fill.height = track;
            fill.relativePosition = t.relativePosition;
            var thumb = Panel(s, LightText);
            thumb.size = new Vector2(thumbWidth, height);
            s.thumbObject = thumb;

            Action refresh = () =>
            {
                float f = max > min ? Mathf.Clamp01((s.value - min) / (max - min)) : 0f;
                fill.width = Mathf.Max(1f, length * f);
            };
            s.value = value;
            refresh();
            s.eventValueChanged += (c, v) =>
            {
                try { refresh(); l.text = title + ": " + format(v); onChange(v); }
                catch (Exception ex) { Debug.Log("[NerdTV] options, slider: " + ex.Message); }
            };
            y += height + RowGap;
        }

        // Description under an item: smaller, dimmed, wrapped; indented to the checkbox label.
        internal void Description(string text, bool indented = true)
        {
            float x = indented ? Indent : 0f;
            var l = page.AddUIComponent<UILabel>();
            l.autoSize = false; l.wordWrap = true; l.autoHeight = true;
            l.width = width - x - 10f;
            l.textScale = .8f; l.textColor = DescriptionText;
            l.isInteractive = false;
            l.text = text;
            l.relativePosition = new Vector3(x, y - 4f);
            y += l.height - 4f + GapAfterDescription;
        }

        internal void Finish() => page.height = y + 10f;

        // --- Additions (2026-12-06); the methods above are unchanged. ---

        // Plain informational text (light, wrapped, no indent); highlighted = accent colour.
        // Returns the label so that it can be refreshed (for example "City status"); in that case put it at the end of the page.
        internal UILabel Text(string text, bool highlighted = false)
        {
            var l = page.AddUIComponent<UILabel>();
            l.autoSize = false; l.wordWrap = true; l.autoHeight = true;
            l.width = width - 10f;
            l.textScale = .85f;
            l.textColor = highlighted ? HoverText : LightText;
            l.isInteractive = false;
            l.text = text;
            l.relativePosition = new Vector3(0f, y);
            y += l.height + RowGap;
            return l;
        }

        // Button: a rectangle with a light label, highlighted on hover.
        internal void Button(string text, Action onClick)
        {
            var p = Panel(page, Tile, true);
            p.isInteractive = true;
            var l = Label(p, text, .9f, LightText);
            p.size = new Vector2(Mathf.Min(width, l.width + 28f), l.height + 12f);
            l.relativePosition = new Vector3(14f, (p.height - l.height) / 2f);
            p.relativePosition = new Vector3(0f, y);
            p.eventClicked += (c, e) =>
            {
                try { onClick(); }
                catch (Exception ex) { Debug.Log("[NerdTV] options, button: " + ex.Message); }
            };
            p.eventMouseEnter += (c, e) => p.color = HoverBackground;
            p.eventMouseLeave += (c, e) => p.color = Tile;
            y += p.height + RowGap;
        }

        // Choice of one of several options (instead of a drop-down list): the title, below it tiles in rows.
        // The selected tile has the accent colour, the others are dark; a click changes the choice.
        internal void Choice(string title, string[] options, int initial, Action<int> onChange)
        {
            if (!string.IsNullOrEmpty(title))
            {
                var t = Label(page, title, 1f, LightText);
                t.relativePosition = new Vector3(0f, y);
                y += t.height + 6f;
            }
            var tiles = new UIPanel[options.Length];
            var labels = new UILabel[options.Length];
            int selected = initial;
            Action refresh = () =>
            {
                for (int k = 0; k < tiles.Length; k++)
                {
                    tiles[k].color = k == selected ? Accent : Dark;
                    labels[k].textColor = k == selected ? TextOnAccent : DescriptionText;
                }
            };
            float x = 0f, rowHeight = 0f;
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var p = Panel(page, Dark, true);
                p.isInteractive = true;
                var l = Label(p, options[i], .85f, DescriptionText);
                p.size = new Vector2(l.width + 20f, l.height + 10f);
                l.relativePosition = new Vector3(10f, (p.height - l.height) / 2f);
                if (x > 0f && x + p.width > width) { x = 0f; y += rowHeight + 6f; rowHeight = 0f; }
                p.relativePosition = new Vector3(x, y);
                x += p.width + 6f;
                rowHeight = Mathf.Max(rowHeight, p.height);
                tiles[i] = p; labels[i] = l;
                p.eventClicked += (c, e) =>
                {
                    try { if (selected == index) return; selected = index; refresh(); onChange(index); }
                    catch (Exception ex) { Debug.Log("[NerdTV] options, choice: " + ex.Message); }
                };
                p.eventMouseEnter += (c, e) => { if (selected != index) l.textColor = HoverText; };
                p.eventMouseLeave += (c, e) => { if (selected != index) l.textColor = DescriptionText; };
            }
            refresh();
            y += rowHeight + RowGap;
        }

        // --- Addition (2026-12-14), text field; the existing methods are unchanged. ---

        // Title, below it a field for typing text (dark background, light text). Returns the field so that text can be
        // put into it from code (for example after choosing a predefined place).
        internal UITextField TextField(string title, string value, Action<string> onChange)
        {
            if (!string.IsNullOrEmpty(title))
            {
                var t = Label(page, title, 1f, LightText);
                t.relativePosition = new Vector3(0f, y);
                y += t.height + 6f;
            }
            var f = page.AddUIComponent<UITextField>();
            f.size = new Vector2(Mathf.Min(560f, width - 10f), 30f);
            f.relativePosition = new Vector3(0f, y);
            f.normalBgSprite = "TextFieldPanel"; f.hoveredBgSprite = "TextFieldPanelHovered"; f.focusedBgSprite = "TextFieldPanel";
            f.selectionSprite = "EmptySprite";
            f.color = Tile;
            f.textColor = LightText; f.selectionBackgroundColor = Stroke;
            f.textScale = .95f;
            f.padding = new RectOffset(8, 8, 7, 5);
            f.horizontalAlignment = UIHorizontalAlignment.Left;
            f.builtinKeyNavigation = true; f.isInteractive = true; f.readOnly = false; f.selectOnFocus = true;
            f.cursorWidth = 1; f.cursorBlinkTime = .45f; f.maxLength = 300;
            f.text = value ?? "";
            f.eventTextChanged += (c, v) =>
            {
                try { onChange(v); }
                catch (Exception ex) { Debug.Log("[NerdTV] options, field: " + ex.Message); }
            };
            y += f.height + RowGap;
            return f;
        }

        // Square elements: EmptySprite (sharp corners); GenericPanelWhite turns into a circle at a dozen or so px.
        private static UIPanel Panel(UIComponent parent, Color32 color, bool rounded = false)
        {
            var p = parent.AddUIComponent<UIPanel>();
            p.backgroundSprite = rounded ? WhiteSprite : "EmptySprite";
            p.color = color;
            p.isInteractive = false;
            return p;
        }

        private static UILabel Label(UIComponent parent, string text, float scale, Color32 color)
        {
            var l = parent.AddUIComponent<UILabel>();
            l.autoSize = true;
            l.textScale = scale;
            l.textColor = color;
            l.isInteractive = false;
            l.text = text;
            return l;
        }
    }
}
