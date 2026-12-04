using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using HS2SandboxPlugin.AnimBrowserNext.Model.Tags;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Tag suggestions for the current view, one tag at a time (spec §6.6): the entries it would go to as a grid
    /// (all ticked), then "add to the ticked ones" or "skip". Nothing is tagged without a click.</summary>
    internal sealed class TagReviewView
    {
        private readonly AnimBrowserWindow _w;
        private int _index;
        private readonly HashSet<string> _unticked = new HashSet<string>(StringComparer.Ordinal);
        private Dictionary<string, Entry>? _byKey;
        private readonly List<string> _wanted = new List<string>();

        public TagReviewView(AnimBrowserWindow w) => _w = w;

        private AnimController C => _w.C;

        public void Start()
        {
            C.ComputeSuggestions();
            _index = 0;
            _unticked.Clear();
            _byKey = C.Entries.GroupBy(e => e.Key).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        }

        public void Draw(Rect r)
        {
            var t = Kit.T;
            float rowH = t.RowH;
            if (Event.current.type == EventType.Repaint) Gfx.Rect(r, Kit.PanelBg * new Color(1, 1, 1, t.PanelAlpha), t.RadiusPanel);
            Rect inner = new Rect(r.x + Kit.S(8), r.y + Kit.S(8), r.width - Kit.S(16), r.height - Kit.S(16));
            var list = C.Suggestions;
            Rect close = new Rect(inner.xMax - Kit.S(90), inner.y, Kit.S(90), rowH);
            if (Widgets.Button(close, "Close", "x", ButtonKind.Ghost)) { _w.ToggleReview(); return; }
            if (list == null || _byKey == null) { Start(); list = C.Suggestions; }
            if (list == null || list.Count == 0 || _index >= list.Count)
            {
                Gfx.Text(new Rect(inner.x, inner.y, close.x - inner.x, rowH), "Tag suggestions", Kit.Title, Kit.Text);
                Widgets.Empty(new Rect(inner.x, inner.y + rowH, inner.width, inner.height - rowH), "sparkles",
                    list == null || list.Count == 0 ? "No suggestions for the animations shown now.\nOpen another folder and try again." : "That was every suggestion for this view.");
                return;
            }
            var s = list[_index];
            var keys = s.Keys.Where(k => _byKey!.ContainsKey(k)).ToList();
            string title = "Tag \u201C" + s.Tag + "\u201D" + (s.IsNew ? " (new tag)" : "") + " · " + (_index + 1) + " of " + list.Count;
            Gfx.Text(new Rect(inner.x, inner.y, close.x - inner.x - Kit.S(8), rowH), Kit.Fit(title, Kit.Title, close.x - inner.x - Kit.S(8)), Kit.Title, Kit.Text);
            float y = inner.y + rowH;
            Widgets.Label(new Rect(inner.x, y, inner.width, Kit.S(18)), Kit.Fit(s.Reason + " · tick off what does not fit", Kit.Small, inner.width), dim: true, small: true);
            y += Kit.S(22);

            // buttons
            int ticked = keys.Count(k => !_unticked.Contains(k));
            float bw = Kit.S(170);
            Rect add = new Rect(inner.x, inner.yMax - rowH, bw, rowH);
            Rect skip = new Rect(add.xMax + Kit.S(6), add.y, Kit.S(90), rowH);
            Rect back = new Rect(skip.xMax + Kit.S(6), add.y, Kit.S(90), rowH);
            Rect none = new Rect(inner.xMax - Kit.S(110), add.y, Kit.S(110), rowH);
            Rect allR = new Rect(none.x - Kit.S(96), add.y, Kit.S(90), rowH);
            if (Widgets.Button(add, "Add to " + ticked, "check", ButtonKind.Primary, ticked > 0, "Gives the ticked entries the tag \u201C" + s.Tag + "\u201D"))
            {
                var entries = keys.Where(k => !_unticked.Contains(k)).Select(k => _byKey![k]).ToList();
                C.AddTag(entries, s.Tag);
                Next();
                return;
            }
            if (Widgets.Button(skip, "Skip", "chevron-right", ButtonKind.Normal)) { Next(); return; }
            if (Widgets.Button(back, "Back", "chevron-left", ButtonKind.Ghost, _index > 0)) { _index--; _unticked.Clear(); return; }
            if (Widgets.Button(allR, "Tick all", "check-check", ButtonKind.Ghost)) _unticked.Clear();
            if (Widgets.Button(none, "Tick none", "square-dashed", ButtonKind.Ghost)) foreach (var k in keys) _unticked.Add(k);

            // grid
            Rect grid = new Rect(inner.x, y, inner.width, add.y - y - Kit.S(8));
            float cell = Kit.S(120), gap = Kit.S(6);
            float cw = VirtualScroll.ContentWidth(grid, 99999);
            int cols = Mathf.Max(1, (int)((cw + gap) / (cell + gap)));
            int rows = (keys.Count + cols - 1) / cols;
            float scroll = VirtualScroll.Begin(grid, "ab_review", rows * (cell + gap));
            try
            {
                _wanted.Clear();
                for (int i = 0; i < keys.Count; i++)
                {
                    int rr = i / cols, cc = i % cols;
                    Rect tile = new Rect(cc * (cell + gap), rr * (cell + gap) - scroll, cell, cell);
                    if (tile.yMax < 0 || tile.y > grid.height) continue;
                    DrawTile(tile, _byKey![keys[i]]);
                }
                if (Event.current.type == EventType.Repaint) _w.Thumbs.Request(_wanted);
            }
            finally
            {
                VirtualScroll.End();
            }
        }

        private void Next()
        {
            _index++;
            _unticked.Clear();
        }

        private void DrawTile(Rect r, Entry e)
        {
            bool on = !_unticked.Contains(e.Key);
            bool hover = Kit.Hover(r);
            if (hover) _w.Preview.Hover(e);
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(r, hover ? Kit.CardHover : Kit.CardBg, Kit.T.RadiusCard);
                Rect img = new Rect(r.x, r.y, r.width, r.height - Kit.S(20));
                Texture? live = hover && _w.Preview.ShownKey == e.Key ? _w.Preview.Texture : null;
                string? path = ThumbPaths.Find(e);
                if (path != null) _wanted.Add(path);
                var tex = live ?? (path != null ? _w.Thumbs.Get(path) : null);
                if (tex != null) Gfx.Texture(img, tex, Kit.T.RadiusCard, on ? Color.white : new Color(1, 1, 1, 0.35f));
                else Icons.Draw(Kit.Sq(img, Kit.S(28)), "person-standing", Kit.TextDim * new Color(1, 1, 1, 0.5f));
                string name = C.NameOf(e);
                Gfx.Text(new Rect(r.x + Kit.S(4), r.yMax - Kit.S(20), r.width - Kit.S(8), Kit.S(20)), Kit.Fit(name, Kit.Small, r.width - Kit.S(8)), Kit.Small, on ? Kit.Text : Kit.TextDim);
                Rect box = new Rect(r.x + Kit.S(5), r.y + Kit.S(5), Kit.S(18), Kit.S(18));
                Gfx.Rect(box, on ? Kit.Accent : new Color(0, 0, 0, 0.55f), Kit.S(4));
                if (on) Icons.Draw(Kit.Sq(box, Kit.S(14)), "check", Kit.AccentText);
                if (on) Gfx.Outline(r, Kit.Accent * new Color(1, 1, 1, 0.6f), Kit.T.RadiusCard, Kit.S(1.5f));
            }
            if (hover) Tooltip.Set(r, C.NameOf(e) + "\n" + C.PathOf(e.Primary) + "\nClick: tick / untick");
            if (Widgets.Clicked(r))
            {
                if (!_unticked.Remove(e.Key)) _unticked.Add(e.Key);
            }
        }
    }
}
