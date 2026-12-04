using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Layout;
using HS2SandboxPlugin.AnimBrowserNext.Model.Tags;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Tag filter in the left column (spec §6.6): a fold-out with chips per tag category. Click = must have,
    /// right-click = must not have; the number is how many tiles of the current view there would be.</summary>
    internal sealed class TagFilterSection
    {
        private readonly AnimBrowserWindow _w;
        private bool _open;
        private float _contentH = 120f;
        private readonly HashSet<string> _collapsed = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<float> _widths = new List<float>();
        private readonly List<Box> _flow = new List<Box>();

        public TagFilterSection(AnimBrowserWindow w) => _w = w;

        private AnimController C => _w.C;

        /// <summary>Draws at the top of <paramref name="r"/>; returns the height used (at most <paramref name="maxH"/>).</summary>
        public float Draw(Rect r, float maxH)
        {
            float rowH = Kit.T.RowH;
            var s = C.TagFilter;
            int active = s.Include.Count + s.Exclude.Count + (s.IncludeUntagged ? 1 : 0) + (s.FavoritesOnly ? 1 : 0);
            Rect head = new Rect(r.x, r.y, r.width, rowH);
            Rect clear = new Rect(head.xMax - rowH, head.y, rowH, rowH);
            Rect sugg = new Rect(clear.x - rowH - Kit.S(2), head.y, rowH, rowH);
            Rect title = new Rect(head.x, head.y, sugg.x - head.x - Kit.S(4), rowH);
            bool hover = Kit.Hover(title);
            if (Event.current.type == EventType.Repaint)
            {
                if (hover) Gfx.Rect(title, Kit.CardHover, Kit.S(5));
                Icons.Draw(new Rect(title.x + Kit.S(4), title.center.y - Kit.S(7), Kit.S(14), Kit.S(14)), _open ? "chevron-down" : "chevron-right", Kit.TextDim);
                Icons.Draw(new Rect(title.x + Kit.S(22), title.center.y - Kit.S(8), Kit.S(16), Kit.S(16)), "tags", active > 0 ? Kit.Accent : Kit.TextDim);
                string label = "Tags" + (active > 0 ? " · " + active + " active · " + C.Entries.Count + "/" + C.TagViewTotal : "");
                Gfx.Text(new Rect(title.x + Kit.S(44), title.y, title.width - Kit.S(46), rowH), Kit.Fit(label, Kit.Body, title.width - Kit.S(46)), Kit.Body, Kit.Text);
            }
            if (Widgets.Clicked(title)) _open = !_open;
            if (Widgets.IconButton(sugg, "sparkles", "Suggested tags for this view (review one tag at a time)", _w.MiddleView == AnimBrowserWindow.Middle.Review))
                _w.ToggleReview();
            if (Widgets.IconButton(clear, "circle-x", "Clear the tag filter", enabled: active > 0)) C.ClearTagFilter();
            if (!_open) return rowH + Kit.S(6);

            float avail = Mathf.Max(Kit.S(60), maxH - rowH - Kit.S(10));
            float h = Mathf.Min(_contentH, avail);
            Rect body = new Rect(r.x, head.yMax + Kit.S(4), r.width, h);
            float scroll = VirtualScroll.Begin(body, "ab_tagfilter", _contentH);
            try
            {
                float w = VirtualScroll.ContentWidth(body, _contentH);
                _contentH = DrawChips(w, -scroll, s) + scroll + Kit.S(4);
            }
            finally
            {
                VirtualScroll.End();
            }
            return rowH + Kit.S(4) + h + Kit.S(6);
        }

        private int Count(string tag) => C.TagResult.CountIfToggled.TryGetValue(tag, out int n) ? n : 0;

        private float DrawChips(float w, float y, FilterState s)
        {
            float chipH = Kit.S(22);
            float x = 0;
            {
                var st = s.FavoritesOnly ? ChipState.Include : ChipState.Neutral;
                float cw = Widgets.ChipWidth("★ only", null);
                if (Widgets.Chip(new Rect(x, y, cw, chipH), "★ only", null, st, "Only favourites") == ChipClick.Left)
                {
                    s.FavoritesOnly = !s.FavoritesOnly;
                    C.TagFilterChanged();
                }
                x += cw + Kit.S(4);
                int n = C.TagResult.UntaggedCountIfToggled;
                float uw = Widgets.ChipWidth("Untagged", n);
                var ust = s.IncludeUntagged ? ChipState.Include : n == 0 ? ChipState.Disabled : ChipState.Neutral;
                if (Widgets.Chip(new Rect(x, y, uw, chipH), "Untagged", n, ust, "Also show entries without any tag (OR)") == ChipClick.Left)
                {
                    s.IncludeUntagged = !s.IncludeUntagged;
                    C.TagFilterChanged();
                }
                y += chipH + Kit.S(8);
            }
            var all = C.Tags.AllTags.ToList();
            if (all.Count == 0)
            {
                Gfx.Text(new Rect(0, y, w, Kit.S(40)), "No tags yet. Add tags in the inspector, or try the suggestions (✦).",
                    Kit.Style(Kit.T.FontSizeSmall, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
                return y + Kit.S(40);
            }
            foreach (var cat in C.TagCats.Categories)
            {
                var tags = all.Where(t => C.TagCats.CategoryOf(t) == cat.Id).OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList();
                if (tags.Count == 0) continue;
                bool open = !_collapsed.Contains(cat.Id);
                Rect head = new Rect(0, y, w, Kit.S(18));
                Icons.Draw(new Rect(0, y + Kit.S(3), Kit.S(12), Kit.S(12)), open ? "chevron-down" : "chevron-right", Kit.TextDim);
                int active = tags.Count(t => s.Include.Contains(t) || s.Exclude.Contains(t));
                Widgets.Section(new Rect(Kit.S(16), y, w - Kit.S(16), Kit.S(18)), cat.Name.ToUpperInvariant() + (active > 0 ? "  · " + active : ""));
                if (Widgets.Clicked(head))
                {
                    if (open) _collapsed.Add(cat.Id); else _collapsed.Remove(cat.Id);
                }
                y += Kit.S(22);
                if (!open) continue;
                _widths.Clear();
                foreach (var t in tags) _widths.Add(Mathf.Min(w, Widgets.ChipWidth(t, Count(t))));
                FlowWrap.Layout(_widths, w, chipH, Kit.S(4), _flow, out float fh);
                for (int i = 0; i < tags.Count; i++)
                {
                    string tag = tags[i];
                    int count = Count(tag);
                    var state = s.Include.Contains(tag) ? ChipState.Include : s.Exclude.Contains(tag) ? ChipState.Exclude : count == 0 ? ChipState.Disabled : ChipState.Neutral;
                    var b = _flow[i];
                    var click = Widgets.Chip(new Rect(b.X, y + b.Y, b.W, b.H), tag, count, state, state == ChipState.Exclude ? "Excluded · right-click again to clear" : "Click: must have · right-click: must not have");
                    if (click == ChipClick.Left)
                    {
                        if (!s.Include.Remove(tag)) { s.Include.Add(tag); s.Exclude.Remove(tag); }
                        C.TagFilterChanged();
                    }
                    else if (click == ChipClick.Right)
                    {
                        if (!s.Exclude.Remove(tag)) { s.Exclude.Add(tag); s.Include.Remove(tag); }
                        C.TagFilterChanged();
                    }
                }
                y += fh + Kit.S(8);
            }
            return y;
        }
    }
}
