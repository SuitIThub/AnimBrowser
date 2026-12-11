using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Layout;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Gallery of the current view (spec §5.2): justified rows, virtualised, budgeted thumbnails. A click applies
    /// (cards by roles), Ctrl/Shift/checkbox select, the phase chips of a card apply that phase.</summary>
    internal sealed class GalleryView
    {
        private const string ScrollId = "ab_gallery";
        private static readonly string[] SortLabels = { "Mod order", "Name", "Recent" };
        private readonly AnimBrowserWindow _w;
        private readonly List<GalleryTile> _tiles = new List<GalleryTile>();
        private GalleryLayout? _layout;
        private int _builtVersion = -1;
        private float _builtWidth = -1f, _builtRowH = -1f;
        private readonly List<string> _wanted = new List<string>();
        private readonly Dictionary<string, string?> _thumbOf = new Dictionary<string, string?>(StringComparer.Ordinal);
        // real aspect ratios of the pictures (read from the PNG header once), as in the Pose Browser's justified gallery
        private static readonly Dictionary<string, float> AspectOf = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private float _saveZoomAt = -1f;
        private readonly System.Random _random = new System.Random();

        public GalleryView(AnimBrowserWindow w) => _w = w;

        private AnimController C => _w.C;

        public void Invalidate() => _builtVersion = -1;

        /// <summary>Forget cached thumbnail paths (after a capture or a rescan).</summary>
        public void ForgetThumbs()
        {
            _thumbOf.Clear();
            AspectOf.Clear();
            _w.Sheets.ForgetAll();
            Invalidate();
        }

        public void Draw(Rect r)
        {
            float barH = Kit.T.RowH;
            Rect bar = new Rect(r.x, r.y, r.width, barH);
            Rect view = new Rect(r.x, r.y + barH + Kit.S(6), r.width, r.height - barH - Kit.S(6));
            DrawBar(bar);
            HandleZoom(view);

            if (C.Loading)
            {
                Widgets.Empty(view, "refresh-cw", C.LoadingText);
                return;
            }
            if (C.Entries.Count == 0)
            {
                string text = C.SearchHits != null ? "Nothing here matches “" + C.Query + "”." :
                    C.View == ViewKind.Favorites ? "No favourites yet. Star an animation in the inspector or with a right-click." :
                    C.View == ViewKind.Recent ? "Nothing applied yet." : "No animations in this folder.";
                Widgets.Empty(view, C.SearchHits != null ? "search" : "film", text);
                return;
            }

            float contentW = VirtualScroll.ContentWidth(view, _layout?.TotalHeight ?? view.height + 1);
            EnsureLayout(contentW);
            var layout = _layout!;
            float scroll = VirtualScroll.Begin(view, ScrollId, layout.TotalHeight);
            try
            {
                var (first, last) = layout.VisibleRows(scroll, view.height, 1);
                RequestThumbs(layout, scroll, view.height);
                for (int ri = first; ri <= last && ri >= 0; ri++)
                {
                    var row = layout.Rows[ri];
                    for (int k = row.Start; k < row.Start + row.Count; k++)
                    {
                        var t = layout.Tiles[k];
                        if (t.Key < 0 || t.Key >= C.Entries.Count) continue;
                        DrawTile(new Rect(t.Rect.X, t.Rect.Y - scroll, t.Rect.W, t.Rect.H), t.Key);
                    }
                }
            }
            finally
            {
                VirtualScroll.End();
            }
            if (_saveZoomAt > 0 && Time.realtimeSinceStartup > _saveZoomAt)
            {
                _saveZoomAt = -1f;
                C.SaveOptions();
            }
        }

        private void DrawBar(Rect r)
        {
            float s = r.height;
            Rect zin = new Rect(r.xMax - s, r.y, s, s);
            Rect slider = new Rect(zin.x - Kit.S(76), r.y, Kit.S(72), s);
            Rect zout = new Rect(slider.x - s - Kit.S(2), r.y, s, s);
            var o = C.Options;
            if (Widgets.IconButton(zout, "zoom-out", "Smaller tiles")) SetZoom(o.RowHeight - 30);
            float nv = Widgets.Slider(slider, o.RowHeight, 60, 400);
            if (!Mathf.Approximately(nv, o.RowHeight)) SetZoom(nv);
            if (Widgets.IconButton(zin, "zoom-in", "Larger tiles")) SetZoom(o.RowHeight + 30);
            Rect nextR = new Rect(zout.x - s - Kit.S(8), r.y, s, s);
            Rect prevR = new Rect(nextR.x - s - Kit.S(2), r.y, s, s);
            Rect rndR = new Rect(prevR.x - s - Kit.S(2), r.y, s, s);
            if (Widgets.IconButton(prevR, "chevron-left", "Previous animation (applies it)")) Step(-1);
            if (Widgets.IconButton(nextR, "chevron-right", "Next animation (applies it)")) Step(1);
            if (Widgets.IconButton(rndR, "shuffle", "A random animation of this view")) StepRandom();
            float tabsW = Kit.S(220);
            Rect tabs = new Rect(rndR.x - Kit.S(8) - tabsW, r.y, tabsW, s);
            if (C.View != ViewKind.Recent)
            {
                int sel = Widgets.Tabs(tabs, SortLabels, C.Options.Sort);
                if (sel != C.Options.Sort) C.SetSort((SortMode)sel);
            }
            int n = C.Entries.Count, selN = C.Selected.Count;
            string text = n.ToString("N0") + (n == 1 ? " entry" : " entries") + (selN > 0 ? " · " + selN + " selected" : "");
            string where = C.View == ViewKind.Favorites ? "Favourites" : C.View == ViewKind.Recent ? "Recently used" :
                C.SelectedNode?.Kind == NodeKind.Root ? TreeColumn.AllLabel : C.SelectedNode?.Name ?? "";
            if (where.Length > 0) text = where + " · " + text;
            float tw = tabs.x - r.x - Kit.S(8);
            if (tw > Kit.S(40)) Widgets.Label(new Rect(r.x, r.y, tw, s), Kit.Fit(text, Kit.Small, tw), dim: true);
        }

        private void HandleZoom(Rect view)
        {
            Event e = Event.current;
            if (e.type == EventType.ScrollWheel && e.control && view.Contains(e.mousePosition) && !Menus.BlocksPointer())
            {
                SetZoom(C.Options.RowHeight - e.delta.y * 8f);
                e.Use();
            }
        }

        private void SetZoom(float h)
        {
            C.Options.RowHeight = Mathf.Clamp(h, 60, 400);
            _saveZoomAt = Time.realtimeSinceStartup + 1f;
        }

        private void EnsureLayout(float width)
        {
            float rowH = Kit.S(C.Options.RowHeight);
            if (_layout != null && _builtVersion == C.ViewVersion && Mathf.Abs(_builtWidth - width) < 0.5f && Mathf.Approximately(_builtRowH, rowH)) return;
            _builtVersion = C.ViewVersion;
            _builtWidth = width;
            _builtRowH = rowH;
            _tiles.Clear();
            for (int i = 0; i < C.Entries.Count; i++) _tiles.Add(new GalleryTile(i, TileAspect(C.Entries[i]), false));
            _layout = JustifiedRows.Build(_tiles, width, rowH, Kit.T.Gap, Array.Empty<int>(), _ => Array.Empty<GalleryTile>());
        }

        /// <summary>Width / height of the tile: its picture's, 1 without a picture.</summary>
        private float TileAspect(Entry e)
        {
            string? path = ThumbOf(e);
            if (path == null) return 1f;
            if (AspectOf.TryGetValue(path, out float a)) return a;
            a = 1f;
            try
            {
                using (var fs = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite))
                    if (Model.Capture.PngSize.TryRead(fs, out int w, out int h)) a = Model.Capture.PngSize.Aspect(w, h);
            }
            catch (Exception) { /* unreadable: square */ }
            AspectOf[path] = a;
            return a;
        }

        /// <summary>The largest rect of the texture's aspect inside <paramref name="r"/> (centred).</summary>
        private static Rect Fit(Rect r, int w, int h)
        {
            if (w <= 0 || h <= 0) return r;
            float s = Mathf.Min(r.width / w, r.height / h);
            float iw = w * s, ih = h * s;
            return new Rect(r.x + (r.width - iw) / 2f, r.y + (r.height - ih) / 2f, iw, ih);
        }

        private string? ThumbOf(Entry e)
        {
            if (_thumbOf.TryGetValue(e.Key, out var p)) return p;
            p = ThumbPaths.Find(e);
            _thumbOf[e.Key] = p;
            return p;
        }

        private void RequestThumbs(GalleryLayout layout, float scroll, float viewH)
        {
            if (Event.current.type != EventType.Repaint) return;
            _wanted.Clear();
            var (first, last) = layout.VisibleRows(scroll, viewH * 3f, 0);
            for (int ri = first; ri <= last && ri >= 0; ri++)
            {
                var row = layout.Rows[ri];
                for (int k = row.Start; k < row.Start + row.Count; k++)
                {
                    int i = layout.Tiles[k].Key;
                    if (i < 0 || i >= C.Entries.Count) continue;
                    if (ThumbOf(C.Entries[i]) is string p) _wanted.Add(p);
                }
            }
            _w.Thumbs.Request(_wanted);
        }

        // ---------------------------------------------------------------- tiles

        private void DrawTile(Rect r, int i)
        {
            var e = C.Entries[i];
            bool selected = C.Selected.Contains(e.Key);
            bool hover = Kit.Hover(r) && !Menus.BlocksPointer();
            var t = Kit.T;
            string name = C.NameOf(e);
            // hover: the recorded animation if the tile has one, else the stick figure
            Texture? sheet = hover && C.Options.HoverPreview ? _w.Sheets.Frame(e) : null;
            if (hover && sheet == null) _w.Preview.Hover(e);
            var phaseChips = PhaseChips(r, e);
            if (Event.current.type == EventType.Repaint)
            {
                Rect img = t.CaptionOverlay ? r : new Rect(r.x, r.y, r.width, Mathf.Max(0, r.height - Kit.S(20)));
                Gfx.Rect(r, hover ? Kit.CardHover : Kit.CardBg, t.RadiusCard);
                Texture? live = sheet ?? (hover && _w.Preview.ShownKey == e.Key ? _w.Preview.Texture : null);
                string? path = ThumbOf(e);
                var tex = path != null ? _w.Thumbs.Get(path) : null;
                if (live != null) Gfx.Texture(Fit(img, live.width, live.height), live, t.RadiusCard, Color.white);
                else if (tex != null) Gfx.Texture(img, tex, t.RadiusCard, Color.white);
                else Placeholder(img, e, path != null && !_w.Thumbs.Failed(path));
                Caption(r, name);
                float b = Kit.S(18);
                if (C.IsFavorite(e)) Icons.Draw(new Rect(r.xMax - b - Kit.S(5), r.y + Kit.S(5), b, b), "star", Kit.Accent);
                if (e.Card != null) RoleBadge(r, e);
                foreach (var (pr, label, _) in phaseChips) PhaseChip(pr, label);
                if (selected) Selection(r);
                if (hover || selected) CheckBox(r, selected);
            }
            if (hover) Tooltip.Set(r, TooltipOf(e, name));
            foreach (var (pr, _, phase) in phaseChips)
                if (Widgets.Clicked(pr))
                {
                    Select(e, i);
                    C.Apply(e, phase);
                    return;
                }
            HandleInput(r, e, i);
        }

        private string TooltipOf(Entry e, string name)
        {
            var sb = new System.Text.StringBuilder(name);
            var tree = C.Tree;
            if (tree != null)
            {
                string orig = e.Card == null ? (C.Snapshot?.Find(e.Single!.Value)?.Name ?? "") : "";
                if (orig.Length > 0 && orig != name) sb.Append('\n').Append(orig);
                sb.Append('\n').Append(C.PathOf(e.Primary));
            }
            if (e.Card != null) sb.Append("\nCard · ").Append(e.Card.Members.Count).Append(" animations · ").Append(RoleSummary(e.Card));
            var tags = C.Tags.TagsOf(e.Key);
            if (tags.Count > 0) sb.Append('\n').Append(string.Join(" · ", tags.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()));
            sb.Append("\nClick: apply · Ctrl/Shift: select · right-click: more");
            return sb.ToString();
        }

        /// <summary>"f · m" or "f1 · f2 · m" — the roles of a card in a stable order.</summary>
        public static string RoleSummary(CardData card)
        {
            var roles = card.Members.Select(m => RoleLabelOf(m)).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
            return roles.Length == 0 ? "no roles" : string.Join(" · ", roles);
        }

        public static string RoleLabelOf(CardMember m)
        {
            string g = m.Gender == Gender.Female ? "f" : m.Gender == Gender.Male ? "m" : "any";
            return m.Ordinal > 0 ? g + m.Ordinal : g;
        }

        public static string PhaseLabel(Phase p) => p == Phase.In ? "in" : p == Phase.Out ? "out" : p == Phase.Loop ? "loop" : "–";

        /// <summary>Rects of a card's phase chips (only when it has more than one phase).</summary>
        private List<(Rect R, string Label, Phase P)> PhaseChips(Rect r, Entry e)
        {
            var list = new List<(Rect, string, Phase)>();
            if (e.Card == null) return list;
            var phases = RoleAssign.Phases(e.Card);
            if (phases.Count < 2 || r.width < Kit.S(90)) return list;
            float h = Kit.S(18), x = r.x + Kit.S(5), y = r.y + Kit.S(5);
            foreach (var p in phases)
            {
                string label = PhaseLabel(p);
                float w = Kit.TextWidth(label, Kit.Small) + Kit.S(12);
                if (x + w > r.xMax - Kit.S(28)) break;
                list.Add((new Rect(x, y, w, h), label, p));
                x += w + Kit.S(3);
            }
            return list;
        }

        private static void PhaseChip(Rect r, string label)
        {
            bool hover = Kit.Hover(r);
            Gfx.Rect(r, hover ? Kit.Accent : new Color(0, 0, 0, 0.6f), Kit.S(9));
            Gfx.Text(r, label, Kit.Style(Kit.T.FontSizeSmall, true, TextAnchor.MiddleCenter), hover ? Kit.AccentText : Color.white);
        }

        private void RoleBadge(Rect r, Entry e)
        {
            string roles = RoleSummary(e.Card!);
            float w = Kit.TextWidth(roles, Kit.Small) + Kit.S(28);
            float capH = Kit.S(20);
            Rect br = new Rect(r.xMax - w - Kit.S(5), r.yMax - capH - Kit.S(24), w, Kit.S(20));
            if (br.x < r.x + Kit.S(28)) return;
            Gfx.Rect(br, new Color(0, 0, 0, 0.6f), Kit.S(10));
            Icons.Draw(new Rect(br.x + Kit.S(5), br.y + Kit.S(3), Kit.S(14), Kit.S(14)), "users", Kit.Accent);
            Gfx.Text(new Rect(br.x + Kit.S(22), br.y, w - Kit.S(24), br.height), roles, Kit.Small, Color.white);
        }

        private void HandleInput(Rect r, Entry e, int i)
        {
            float b = Kit.S(18);
            Rect check = new Rect(r.x + Kit.S(5), r.yMax - b - Kit.S(5) - (Kit.T.CaptionOverlay ? Kit.S(18) : Kit.S(20)), b, b);
            if (Widgets.Clicked(check))
            {
                Toggle(e);
                return;
            }
            if (Widgets.Clicked(r, 1))
            {
                if (!C.Selected.Contains(e.Key)) Select(e, i);
                Menus.Open("ab_tile", Event.current.mousePosition, _w.TileMenu(e));
                return;
            }
            if (!Widgets.Clicked(r)) return;
            Event ev = Event.current;
            if (ev.control) Toggle(e);
            else if (ev.shift && C.Anchor != null)
            {
                int a = C.Entries.FindIndex(x => x.Key == C.Anchor);
                if (a >= 0)
                    for (int k = Math.Min(a, i); k <= Math.Max(a, i); k++) C.Selected.Add(C.Entries[k].Key);
                _w.InspectorView.ShowSelection();
            }
            else
            {
                Select(e, i);
                C.Apply(e);
            }
        }

        private void Select(Entry e, int i)
        {
            C.Selected.Clear();
            C.Selected.Add(e.Key);
            C.Anchor = e.Key;
            _w.InspectorView.ShowSelection();
        }

        private void Toggle(Entry e)
        {
            if (!C.Selected.Remove(e.Key)) C.Selected.Add(e.Key);
            C.Anchor = e.Key;
            _w.InspectorView.ShowSelection();
        }

        public void SelectAllShown()
        {
            foreach (var e in C.Entries) C.Selected.Add(e.Key);
            _w.InspectorView.ShowSelection();
        }

        public void SelectNone()
        {
            C.Selected.Clear();
            C.Anchor = null;
        }

        /// <summary>Next/previous entry of the view (bar, hotkeys, radial menu); applies it when <paramref name="apply"/>.</summary>
        public void Step(int delta, bool apply = true)
        {
            if (C.Entries.Count == 0) return;
            int at = C.Anchor != null ? C.Entries.FindIndex(x => x.Key == C.Anchor) : -1;
            int next = at < 0 ? (delta > 0 ? 0 : C.Entries.Count - 1) : Mathf.Clamp(at + delta, 0, C.Entries.Count - 1);
            GoTo(next, apply);
        }

        public void StepRandom()
        {
            if (C.Entries.Count == 0) return;
            int at = C.Anchor != null ? C.Entries.FindIndex(x => x.Key == C.Anchor) : -1;
            int i = _random.Next(C.Entries.Count);
            if (C.Entries.Count > 1)
                while (i == at) i = _random.Next(C.Entries.Count);
            GoTo(i, true);
        }

        private void GoTo(int i, bool apply)
        {
            var e = C.Entries[i];
            Select(e, i);
            if (apply) C.Apply(e);
            if (_layout != null && _layout.TryGetRect(i, out var rect))
            {
                float y = VirtualScroll.Get(ScrollId);
                if (rect.Y < y) VirtualScroll.Set(ScrollId, rect.Y - Kit.S(8));
                else if (rect.YMax > y + _builtRowH * 3) VirtualScroll.Set(ScrollId, rect.YMax - _builtRowH * 3);
            }
        }

        // ---------------------------------------------------------------- pieces

        private void Placeholder(Rect r, Entry e, bool loading)
        {
            Gfx.Rect(r, Kit.Placeholder, Kit.T.RadiusCard);
            float s = Mathf.Min(Kit.S(28), r.height * 0.35f);
            int n = e.Card == null ? 1 : Math.Min(3, Math.Max(1, e.Card.Members.Select(m => (m.Gender, m.Ordinal)).Distinct().Count()));
            float total = n * s + (n - 1) * Kit.S(4);
            for (int k = 0; k < n; k++)
                Icons.Draw(new Rect(r.center.x - total * 0.5f + k * (s + Kit.S(4)), r.center.y - s * 0.6f, s, s), loading ? "image" : "person-standing",
                    Kit.TextDim * new Color(1, 1, 1, loading ? 0.35f : 0.5f));
        }

        private static void Caption(Rect r, string name)
        {
            var t = Kit.T;
            GUIStyle st = Kit.Small;
            if (t.CaptionOverlay)
            {
                Rect band = new Rect(r.x, r.yMax - Kit.S(20), r.width, Kit.S(20));
                Gfx.Rect(band, new Color(0, 0, 0, 0.55f), Mathf.Min(t.RadiusCard, Kit.S(3)));
                Gfx.Text(new Rect(band.x + Kit.S(6), band.y, band.width - Kit.S(12), band.height), Kit.Fit(name, st, band.width - Kit.S(12)), st, new Color(1, 1, 1, 0.92f));
            }
            else
            {
                Rect line = new Rect(r.x + Kit.S(6), r.yMax - Kit.S(20), r.width - Kit.S(12), Kit.S(20));
                Gfx.Text(line, Kit.Fit(name, st, line.width), st, Kit.Text);
            }
        }

        private static void Selection(Rect r)
        {
            var t = Kit.T;
            if (t.SelectionGlow) Gfx.Outline(new Rect(r.x - Kit.S(3), r.y - Kit.S(3), r.width + Kit.S(6), r.height + Kit.S(6)), Kit.Accent * new Color(1, 1, 1, 0.35f), t.RadiusCard + Kit.S(3), Kit.S(3));
            Gfx.Outline(r, Kit.Accent, t.RadiusCard, Kit.S(2));
        }

        private static void CheckBox(Rect r, bool on)
        {
            float b = Kit.S(18);
            Rect box = new Rect(r.x + Kit.S(5), r.yMax - b - Kit.S(5) - (Kit.T.CaptionOverlay ? Kit.S(18) : Kit.S(20)), b, b);
            Gfx.Rect(box, on ? Kit.Accent : new Color(0, 0, 0, 0.55f), Kit.S(4));
            if (on) Icons.Draw(Kit.Sq(box, b * 0.8f), "check", Kit.AccentText);
            else Gfx.Outline(box, new Color(1, 1, 1, 0.7f), Kit.S(4), Mathf.Max(1f, Kit.S(1)));
        }
    }
}
