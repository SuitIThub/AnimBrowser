using System;
using System.Collections.Generic;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Left column (spec §5.1): search, shortcuts (favourites, recent), Library | Original switch and the nested
    /// tree. While searching, every node shows how many tiles match below it and nodes without hits fade. The first row,
    /// "All animations", is the library root: one gallery over every folder (the search switches to it).</summary>
    internal sealed class TreeColumn
    {
        private const string ScrollId = "ab_tree";
        private readonly AnimBrowserWindow _w;
        private readonly List<(LibraryNode Node, int Depth)> _rows = new List<(LibraryNode, int)>();
        private readonly Dictionary<string, int> _animCount = new Dictionary<string, int>(StringComparer.Ordinal);
        private int _rowsTreeVersion = -1, _rowsExpandHash, _countsVersion = -1;
        private string _rowsQuery = "";
        private bool _rowsOriginal;
        private string _searchText = "";
        private float _searchChangedAt = -1f;

        private readonly TagFilterSection _tags;

        public TreeColumn(AnimBrowserWindow w)
        {
            _w = w;
            _tags = new TagFilterSection(w);
        }

        private AnimController C => _w.C;

        public void Draw(Rect r)
        {
            var t = Kit.T;
            Rect inner = r; // no panel frame, as in the Pose Browser
            float y = inner.y, rowH = t.RowH;

            // search (debounced: the index walks thousands of rows)
            string typed = Widgets.TextField(new Rect(inner.x, y, inner.width, rowH), "ab_search", _searchText, "Search animations…", "search");
            if (typed != _searchText)
            {
                _searchText = typed;
                _searchChangedAt = Time.realtimeSinceStartup;
            }
            if (_searchChangedAt > 0 && Time.realtimeSinceStartup - _searchChangedAt > 0.2f)
            {
                _searchChangedAt = -1f;
                C.SetQuery(_searchText);
            }
            y += rowH + Kit.S(6);

            // shortcuts
            float half = (inner.width - Kit.S(4)) * 0.5f;
            if (Widgets.Button(new Rect(inner.x, y, half, rowH), "Favourites", "star", C.View == ViewKind.Favorites ? ButtonKind.Primary : ButtonKind.Ghost))
                C.ShowView(C.View == ViewKind.Favorites ? ViewKind.Node : ViewKind.Favorites);
            if (Widgets.Button(new Rect(inner.x + half + Kit.S(4), y, half, rowH), "Recent", "history", C.View == ViewKind.Recent ? ButtonKind.Primary : ButtonKind.Ghost))
                C.ShowView(C.View == ViewKind.Recent ? ViewKind.Node : ViewKind.Recent);
            y += rowH + Kit.S(6);

            // library | original
            int view = Widgets.Tabs(new Rect(inner.x, y, inner.width, rowH), new[] { "Library", "Original" }, C.Options.OriginalView ? 1 : 0);
            if ((view == 1) != C.Options.OriginalView) C.SetOriginalView(view == 1);
            y += rowH + Kit.S(6);

            // Smart Capture, as in the Pose Browser: a button with its handbook page next to it
            {
                float hb = rowH;
                bool smart = C.SmartCaptureAvailable;
                int n = C.Entries.Count;
                string what = C.Selected.Count > 0 ? C.Selected.Count + " selected" : n.ToString("N0") + " in view";
                if (Widgets.Button(new Rect(inner.x, y, inner.width - hb - Kit.S(4), rowH), (smart ? "Smart capture" : "Capture thumbnails") + " · " + what, "camera",
                        ButtonKind.Normal, n > 0 && !_w.CaptureBusy && !C.Loading,
                        smart ? "Takes the tile pictures by itself: framing measured over the animation, scene put back afterwards"
                              : "Frame the tile pictures by hand"))
                    _w.OpenSmartCapture();
                if (Widgets.IconButton(new Rect(inner.xMax - hb, y, hb, hb), "circle-help", "How Smart Capture works"))
                    _w.OpenHelp(Model.Help.HelpTopics.Capture);
                y += rowH + Kit.S(8);
            }

            // tag filter (fold-out, at most ~45 % of the column)
            y += _tags.Draw(new Rect(inner.x, y, inner.width, inner.yMax - y), (inner.yMax - y) * 0.45f);

            Rect list = new Rect(inner.x, y, inner.width, inner.yMax - y);
            var tree = C.Tree;
            if (tree == null)
            {
                Widgets.Empty(list, "refresh-cw", "Loading…");
                return;
            }
            EnsureRows(tree);
            float itemH = Kit.S(24);
            float scroll = VirtualScroll.Begin(list, ScrollId, _rows.Count * itemH);
            try
            {
                float cw = VirtualScroll.ContentWidth(list, _rows.Count * itemH);
                int first = Mathf.Max(0, (int)(scroll / itemH) - 1);
                int last = Mathf.Min(_rows.Count - 1, (int)((scroll + list.height) / itemH) + 1);
                for (int i = first; i <= last; i++)
                    DrawRow(new Rect(0, i * itemH - scroll, cw, itemH), _rows[i].Node, _rows[i].Depth);
            }
            finally
            {
                VirtualScroll.End();
            }
        }

        private int ExpandHash()
        {
            int h = C.Options.Expanded.Count;
            foreach (var id in C.Options.Expanded) h = h * 31 + id.GetHashCode();
            return h;
        }

        /// <summary>Visible rows: "All animations" (the root), then the expanded branches; while searching, every branch
        /// with hits is open.</summary>
        private void EnsureRows(LibraryTree tree)
        {
            int eh = ExpandHash();
            if (_rowsTreeVersion == C.TreeVersion && _rowsExpandHash == eh && _rowsQuery == C.Query && _rowsOriginal == C.Options.OriginalView) return;
            _rowsTreeVersion = C.TreeVersion;
            _rowsExpandHash = eh;
            _rowsQuery = C.Query;
            _rowsOriginal = C.Options.OriginalView;
            _rows.Clear();
            var hits = C.SearchHits;
            void Walk(LibraryNode n, int depth)
            {
                foreach (var ch in n.Children)
                {
                    if (hits != null && !hits.CountByNode.ContainsKey(ch.Id)) continue;
                    _rows.Add((ch, depth));
                    bool open = hits != null || C.Options.Expanded.Contains(ch.Id);
                    if (open) Walk(ch, depth + 1);
                }
            }
            _rows.Add((tree.Root, 0));
            Walk(tree.Root, 0);
        }

        private int AnimCount(LibraryTree tree, LibraryNode n)
        {
            if (_countsVersion != C.TreeVersion)
            {
                _animCount.Clear();
                _countsVersion = C.TreeVersion;
            }
            if (_animCount.TryGetValue(n.Id, out int c)) return c;
            var snap = C.Snapshot;
            c = 0;
            if (snap != null)
                foreach (var cat in tree.CatsBelow(n))
                    foreach (var a in snap.AnimsOf(cat.Group, cat.Id))
                        if (!tree.Data.HideNonStudio || a.StudioListed) c++;
            _animCount[n.Id] = c;
            return c;
        }

        private void DrawRow(Rect r, LibraryNode n, int depth)
        {
            var tree = C.Tree!;
            bool selected = C.View == ViewKind.Node && C.SelectedNode == n;
            bool hover = Kit.Hover(r) && !Menus.BlocksPointer();
            float indent = Kit.S(14) * depth;
            Rect arrow = new Rect(r.x + indent, r.y, Kit.S(18), r.height);
            bool isAll = n.Kind == NodeKind.Root;
            bool hasKids = !isAll && n.Children.Count > 0;
            string name = isAll ? AllLabel : n.Name;
            bool open = C.SearchHits != null || C.Options.Expanded.Contains(n.Id);
            string count;
            if (C.SearchHits != null) count = C.SearchHits.CountByNode.TryGetValue(n.Id, out int h) ? h.ToString() : "0";
            else count = AnimCount(tree, n).ToString();
            if (Event.current.type == EventType.Repaint)
            {
                if (selected) Gfx.Rect(r, Kit.Accent * new Color(1, 1, 1, 0.22f), Kit.S(5));
                else if (hover) Gfx.Rect(r, Kit.CardHover, Kit.S(5));
                if (hasKids) Icons.Draw(Kit.Sq(arrow, Kit.S(14)), open ? "chevron-down" : "chevron-right", Kit.TextDim);
                string icon = isAll ? "layout-grid" : n.Kind == NodeKind.Folder ? (open && hasKids ? "folder-open" : "folder") : n.Kind == NodeKind.Group ? "layers" : "film";
                Rect ir = new Rect(arrow.xMax, r.center.y - Kit.S(8), Kit.S(16), Kit.S(16));
                Icons.Draw(ir, icon, isAll || (!n.IsAuto && n.Kind == NodeKind.Folder) ? Kit.Accent : Kit.TextDim);
                float cw = Kit.TextWidth(count, Kit.Small) + Kit.S(6);
                Rect nameR = new Rect(ir.xMax + Kit.S(6), r.y, r.xMax - ir.xMax - Kit.S(10) - cw, r.height);
                Gfx.Text(nameR, Kit.Fit(name, Kit.Body, nameR.width), Kit.Body, selected ? Kit.Text : Kit.Text * new Color(1, 1, 1, 0.92f));
                Gfx.Text(new Rect(r.xMax - cw, r.y, cw, r.height), count, Kit.Small, Kit.TextDim);
            }
            if (hasKids && Widgets.Clicked(arrow))
            {
                ToggleOpen(n);
                return;
            }
            if (!isAll && Widgets.Clicked(r, 1))
            {
                Menus.Open("ab_node", Event.current.mousePosition, _w.NodeMenu(n));
                return;
            }
            if (Widgets.Clicked(r))
            {
                if (selected && hasKids) ToggleOpen(n);
                else
                {
                    C.SelectNode(n);
                    if (hasKids && !C.Options.Expanded.Contains(n.Id)) C.Options.Expanded.Add(n.Id);
                }
            }
            if (hover && isAll) Tooltip.Set(r, "Every folder in one gallery");
            else if (hover && Kit.Fit(n.Name, Kit.Body, r.width) != n.Name) Tooltip.Set(r, n.Name);
        }

        /// <summary>Name of the root row (and of the gallery over every folder).</summary>
        public const string AllLabel = "All animations";

        private void ToggleOpen(LibraryNode n)
        {
            if (!C.Options.Expanded.Remove(n.Id)) C.Options.Expanded.Add(n.Id);
        }

        public void FocusSearch() => _w.FocusSearchPending = true;

        public void ClearSearch()
        {
            _searchText = "";
            _searchChangedAt = -1f;
            C.SetQuery("");
        }
    }
}
