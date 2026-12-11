using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Organize the library (spec §6.4), in the centre column: Studio's original order on the left (with where each
    /// node lands), the library on the right. Ctrl/Shift select, drag onto a folder to move, buttons for the rest; a
    /// button that cannot act says why. Every edit goes to a draft; Done writes it once, Cancel throws it away.</summary>
    internal sealed class OrganizeView
    {
        private enum Pane { Left, Right }

        private readonly AnimBrowserWindow _w;
        private LibraryData? _draft;
        private LibraryTree? _lib, _orig;
        private readonly Stack<string> _undo = new Stack<string>();
        private int _version;

        private readonly HashSet<string> _selL = new HashSet<string>(StringComparer.Ordinal), _selR = new HashSet<string>(StringComparer.Ordinal);
        private string? _anchorL, _anchorR;
        private readonly HashSet<string> _expL = new HashSet<string>(StringComparer.Ordinal), _expR = new HashSet<string>(StringComparer.Ordinal);
        private string _filterL = "", _filterR = "";
        private readonly List<(LibraryNode N, int D)> _rowsL = new List<(LibraryNode, int)>(), _rowsR = new List<(LibraryNode, int)>();
        private int _rowsVersionL = -1, _rowsVersionR = -1;
        private string _rowsFilterL = "", _rowsFilterR = "";
        private int _rowsExpL, _rowsExpR;

        // drag
        private bool _pressed, _dragging;
        private Pane _pressPane;
        private Vector2 _pressPos;
        private List<string> _dragIds = new List<string>();
        private string? _dropTarget;
        private bool _dropTop;
        private string _dragLabel = "";

        // rename
        private string? _renaming;
        private string _renameText = "";
        private bool _renameFocus;

        private float _cancelArmedAt = -100f;

        public OrganizeView(AnimBrowserWindow w) => _w = w;

        private AnimController C => _w.C;

        public bool Dirty => _undo.Count > 0;

        // ---------------------------------------------------------------- lifecycle

        public void Open(string? focusId = null, bool rename = false)
        {
            if (C.Snapshot == null || C.Auto == null) return;
            _draft = LibraryData.FromJson(C.Data.ToJson());
            _undo.Clear();
            _selL.Clear();
            _selR.Clear();
            _renaming = null;
            Rebuild();
            if (focusId != null && _lib!.Find(focusId) is { } n && n.Kind != NodeKind.Root)
            {
                for (var p = n.Parent; p != null; p = p.Parent) _expR.Add(p.Id);
                _selR.Add(n.Id);
                _anchorR = n.Id;
                if (rename) StartRename(n);
            }
            _w.MiddleView = AnimBrowserWindow.Middle.Organize;
        }

        private void Rebuild()
        {
            _lib = LibraryBuilder.Build(C.Snapshot!, C.Auto!, _draft!, C.Names.Display);
            _orig = LibraryBuilder.BuildOriginal(C.Snapshot!, _lib, C.Names.Display);
            _version++;
            _selR.RemoveWhere(id => _lib.Find(id) == null);
        }

        /// <summary>Runs one edit on the draft; false (with a message) leaves the draft as it was.</summary>
        private bool Do(Func<LibraryData, bool> op, string? refusal = null)
        {
            string before = _draft!.ToJson();
            bool ok;
            try { ok = op(_draft); }
            catch (Exception ex)
            {
                C.Message("That did not work: " + ex.Message, true);
                ok = false;
            }
            if (!ok)
            {
                _draft = LibraryData.FromJson(before);
                if (refusal != null) C.Message(refusal);
                return false;
            }
            _undo.Push(before);
            Rebuild();
            return true;
        }

        private void Undo()
        {
            if (_undo.Count == 0) return;
            _draft = LibraryData.FromJson(_undo.Pop());
            _renaming = null;
            Rebuild();
        }

        private void Done()
        {
            if (Dirty) C.CommitLibrary(_draft!);
            Close();
            if (Dirty) C.Message("The library was saved.");
        }

        private void Close()
        {
            _draft = null;
            _lib = _orig = null;
            _undo.Clear();
            _renaming = null;
            _w.MiddleView = AnimBrowserWindow.Middle.Gallery;
        }

        // ---------------------------------------------------------------- drawing

        public void Draw(Rect r)
        {
            if (_draft == null || _lib == null || _orig == null)
            {
                Open();
                if (_lib == null)
                {
                    Widgets.Empty(r, "refresh-cw", C.LoadingText);
                    return;
                }
            }
            var t = Kit.T;
            float rowH = t.RowH;
            if (Event.current.type == EventType.Repaint) Gfx.Rect(r, Kit.PanelBg * new Color(1, 1, 1, t.PanelAlpha), t.RadiusPanel);
            Rect inner = new Rect(r.x + Kit.S(8), r.y + Kit.S(8), r.width - Kit.S(16), r.height - Kit.S(16));

            // header
            Rect head = new Rect(inner.x, inner.y, inner.width, rowH);
            Rect done = new Rect(head.xMax - Kit.S(90), head.y, Kit.S(90), rowH);
            Rect cancel = new Rect(done.x - Kit.S(6) - Kit.S(120), head.y, Kit.S(120), rowH);
            Rect undo = new Rect(cancel.x - Kit.S(6) - rowH, head.y, rowH, rowH);
            if (Widgets.Button(done, "Done", "check", ButtonKind.Primary, tooltip: Dirty ? "Save the changes (" + _undo.Count + ")" : "Nothing changed")) { Done(); return; }
            bool armed = Time.realtimeSinceStartup - _cancelArmedAt < 3f;
            if (Widgets.Button(cancel, armed ? "Discard?" : "Cancel", "x", armed ? ButtonKind.Danger : ButtonKind.Ghost,
                    tooltip: Dirty ? "Throws away " + _undo.Count + " change(s); click twice" : "Close without changes"))
            {
                if (!Dirty || armed) { Close(); return; }
                _cancelArmedAt = Time.realtimeSinceStartup;
            }
            if (Widgets.IconButton(undo, "undo-2", "Undo the last change here", enabled: Dirty)) Undo();
            float tw = undo.x - head.x - Kit.S(8);
            Gfx.Text(new Rect(head.x, head.y, tw, rowH), Kit.Fit("Organize library" + (Dirty ? " · " + _undo.Count + " unsaved" : ""), Kit.Title, tw), Kit.Title, Kit.Text);

            // action bar (bottom) – measured first so the panes get the rest
            var actions = Actions();
            float barH = MeasureBar(actions, inner.width);
            Rect bar = new Rect(inner.x, inner.yMax - barH, inner.width, barH);
            Rect panes = new Rect(inner.x, head.yMax + Kit.S(8), inner.width, bar.y - head.yMax - Kit.S(16));
            float half = (panes.width - Kit.S(10)) * 0.5f;
            DrawPane(new Rect(panes.x, panes.y, half, panes.height), Pane.Left);
            DrawPane(new Rect(panes.x + half + Kit.S(10), panes.y, half, panes.height), Pane.Right);
            DrawBar(bar, actions);
            FinishDrag();
        }

        // ---------------------------------------------------------------- panes

        private void DrawPane(Rect r, Pane pane)
        {
            var t = Kit.T;
            float rowH = t.RowH;
            bool left = pane == Pane.Left;
            if (Event.current.type == EventType.Repaint) Gfx.Rect(r, Kit.CardBg * new Color(1, 1, 1, 0.5f), t.RadiusCard);
            Rect title = new Rect(r.x + Kit.S(8), r.y + Kit.S(4), r.width - Kit.S(16), rowH);
            if (left)
            {
                Gfx.Text(title, "ORIGINAL (Studio)", Kit.Style(t.FontSizeSmall, true), Kit.TextDim);
            }
            else
            {
                // the title line of the library is the drop zone for "top level"
                bool over = _dragging && Kit.Hover(title);
                if (over) { _dropTarget = null; _dropTop = true; }
                if (Event.current.type == EventType.Repaint && over) Gfx.Rect(title, Kit.Accent * new Color(1, 1, 1, 0.3f), Kit.S(4));
                Gfx.Text(title, _dragging ? "LIBRARY — drop here for the top level" : "LIBRARY", Kit.Style(t.FontSizeSmall, true), over ? Kit.Text : Kit.TextDim);
            }
            Rect filterR = new Rect(r.x + Kit.S(6), title.yMax + Kit.S(2), r.width - Kit.S(12), rowH);
            string f = Widgets.TextField(filterR, left ? "ab_org_fl" : "ab_org_fr", left ? _filterL : _filterR, "Filter", "search");
            if (left) _filterL = f; else _filterR = f;
            Rect list = new Rect(r.x + Kit.S(4), filterR.yMax + Kit.S(6), r.width - Kit.S(8), r.yMax - filterR.yMax - Kit.S(10));
            var rows = Rows(pane);
            float itemH = Kit.S(24);
            float scroll = VirtualScroll.Begin(list, left ? "ab_org_l" : "ab_org_r", rows.Count * itemH);
            try
            {
                float cw = VirtualScroll.ContentWidth(list, rows.Count * itemH);
                int first = Mathf.Max(0, (int)(scroll / itemH) - 1);
                int last = Mathf.Min(rows.Count - 1, (int)((scroll + list.height) / itemH) + 1);
                for (int i = first; i <= last; i++)
                    DrawRow(new Rect(0, i * itemH - scroll, cw, itemH), pane, rows, i);
            }
            finally
            {
                VirtualScroll.End();
            }
            if (rows.Count == 0) Widgets.Label(new Rect(list.x + Kit.S(6), list.y, list.width, Kit.S(20)), "Nothing matches the filter.", dim: true, small: true);
        }

        private List<(LibraryNode N, int D)> Rows(Pane pane)
        {
            bool left = pane == Pane.Left;
            var rows = left ? _rowsL : _rowsR;
            var exp = left ? _expL : _expR;
            string filter = (left ? _filterL : _filterR).Trim().ToLowerInvariant();
            int eh = exp.Count;
            foreach (var id in exp) eh = eh * 31 + id.GetHashCode();
            if (left ? (_rowsVersionL == _version && _rowsFilterL == filter && _rowsExpL == eh) : (_rowsVersionR == _version && _rowsFilterR == filter && _rowsExpR == eh)) return rows;
            if (left) { _rowsVersionL = _version; _rowsFilterL = filter; _rowsExpL = eh; }
            else { _rowsVersionR = _version; _rowsFilterR = filter; _rowsExpR = eh; }
            rows.Clear();
            var tree = left ? _orig! : _lib!;
            bool Matches(LibraryNode n) => n.Name.ToLowerInvariant().Contains(filter) || n.Children.Any(Matches);
            void Walk(LibraryNode n, int depth)
            {
                foreach (var ch in n.Children)
                {
                    if (filter.Length > 0 && !Matches(ch)) continue;
                    rows.Add((ch, depth));
                    if (filter.Length > 0 || exp.Contains(ch.Id)) Walk(ch, depth + 1);
                }
            }
            Walk(tree.Root, 0);
            return rows;
        }

        private void DrawRow(Rect r, Pane pane, List<(LibraryNode N, int D)> rows, int index)
        {
            var (n, depth) = rows[index];
            bool left = pane == Pane.Left;
            var sel = left ? _selL : _selR;
            var exp = left ? _expL : _expR;
            bool selected = sel.Contains(n.Id);
            bool hover = Kit.Hover(r) && !Menus.BlocksPointer();
            bool hasKids = n.Children.Count > 0;
            float indent = Kit.S(14) * depth;
            Rect arrow = new Rect(r.x + indent, r.y, Kit.S(18), r.height);
            bool isFolder = n.Kind == NodeKind.Folder;
            bool dropHere = !left && _dragging && hover && isFolder;
            if (dropHere) { _dropTarget = n.Id; _dropTop = false; }

            if (!left && _renaming == n.Id)
            {
                DrawRenameRow(r, n, indent);
                return;
            }

            string badge = Badge(pane, n, out string? badgeTip);
            if (Event.current.type == EventType.Repaint)
            {
                if (dropHere) Gfx.Rect(r, Kit.Accent * new Color(1, 1, 1, 0.35f), Kit.S(5));
                else if (selected) Gfx.Rect(r, Kit.Accent * new Color(1, 1, 1, 0.22f), Kit.S(5));
                else if (hover) Gfx.Rect(r, Kit.CardHover, Kit.S(5));
                if (hasKids) Icons.Draw(Kit.Sq(arrow, Kit.S(14)), exp.Contains(n.Id) || (left ? _filterL : _filterR).Length > 0 ? "chevron-down" : "chevron-right", Kit.TextDim);
                string icon = isFolder ? "folder" : n.Kind == NodeKind.Group ? "layers" : "film";
                Rect ir = new Rect(arrow.xMax, r.center.y - Kit.S(8), Kit.S(16), Kit.S(16));
                Icons.Draw(ir, icon, isFolder ? Kit.Accent : Kit.TextDim);
                float bw = badge.Length > 0 ? Mathf.Min(Kit.TextWidth(badge, Kit.Small) + Kit.S(12), r.width * 0.45f) : 0f;
                Rect nameR = new Rect(ir.xMax + Kit.S(6), r.y, r.xMax - ir.xMax - Kit.S(10) - bw, r.height);
                Gfx.Text(nameR, Kit.Fit(n.Name, Kit.Body, nameR.width), Kit.Body, Kit.Text);
                if (bw > 0)
                {
                    Rect br = new Rect(r.xMax - bw - Kit.S(2), r.y + Kit.S(3), bw, r.height - Kit.S(6));
                    bool auto = !left && n.IsAuto;
                    if (!left) Gfx.Rect(br, auto ? Kit.Accent * new Color(1, 1, 1, 0.25f) : Kit.CardBg, Kit.S(8));
                    Gfx.Text(br, Kit.Fit(badge, Kit.Small, bw - Kit.S(6)), Kit.Style(Kit.T.FontSizeSmall, false, left ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter), Kit.TextDim);
                }
            }
            if (hover && !_dragging) Tooltip.Set(r, n.Name + (badgeTip != null ? "\n" + badgeTip : "") + (left ? "\nDrag onto a folder on the right to move it." : ""));

            Event e = Event.current;
            if (hasKids && e.type == EventType.MouseDown && e.button == 0 && arrow.Contains(e.mousePosition) && !Menus.BlocksPointer())
            {
                if (!exp.Remove(n.Id)) exp.Add(n.Id);
                e.Use();
                return;
            }
            if (e.type == EventType.MouseDown && hover)
            {
                if (e.button == 1)
                {
                    if (!selected) SelectOnly(pane, n.Id);
                    Menus.Open("ab_org_menu", e.mousePosition, RowMenu(pane, n));
                    e.Use();
                    return;
                }
                if (e.button != 0) return;
                if (e.clickCount == 2 && hasKids)
                {
                    if (!exp.Remove(n.Id)) exp.Add(n.Id);
                }
                else if (e.control || e.command)
                {
                    ClearOther(pane);
                    if (!sel.Remove(n.Id)) sel.Add(n.Id);
                    SetAnchor(pane, n.Id);
                }
                else if (e.shift && Anchor(pane) is string a)
                {
                    ClearOther(pane);
                    int ai = rows.FindIndex(x => x.N.Id == a);
                    if (ai >= 0)
                        for (int k = Math.Min(ai, index); k <= Math.Max(ai, index); k++) sel.Add(rows[k].N.Id);
                }
                else if (!selected)
                {
                    SelectOnly(pane, n.Id);
                }
                _pressed = true;
                _pressPane = pane;
                _pressPos = GUIUtility.GUIToScreenPoint(e.mousePosition);
                e.Use();
            }
        }

        private string Badge(Pane pane, LibraryNode n, out string? tip)
        {
            tip = null;
            if (pane == Pane.Left)
            {
                string lands = OrganizeOps.LandsIn(_lib!, n.Id);
                tip = lands.Length > 0 ? "In the library: " + lands : null;
                int cut = lands.LastIndexOf(" › ", StringComparison.Ordinal);
                string shortLands = n.Kind == NodeKind.Category && cut > 0 ? lands.Substring(0, cut) : lands;
                return shortLands.Length > 0 ? "→ " + shortLands : "";
            }
            if (n.Id.StartsWith("gv:", StringComparison.Ordinal)) { tip = "Your union of groups"; return "united"; }
            if (n.Id.StartsWith("cv:", StringComparison.Ordinal)) { tip = "Your union of categories"; return "united " + n.Cats.Count; }
            if (n.Kind == NodeKind.Category && n.Units.Count > 1)
            {
                tip = "Categories with the same name, put together automatically. \"Do not merge\" keeps them apart.";
                return "auto · " + n.Units.Count + " same name";
            }
            if (n.Id.StartsWith("ap:", StringComparison.Ordinal)) { tip = "Found automatically: a female and a male group with the same animations, shown as one. \"Not automatic\" separates them."; return "auto · f/m pair"; }
            if (n.Id.StartsWith("as:", StringComparison.Ordinal)) { tip = "Found automatically: categories of one group that hold the roles of the same animations. \"Not automatic\" separates them."; return "auto · roles"; }
            if (n.Id.StartsWith("pc:", StringComparison.Ordinal)) { tip = "The female and male category of a pair, shown as one."; return "auto · f/m"; }
            if (n.Kind == NodeKind.Folder) return n.Children.Count.ToString();
            return "";
        }

        private void DrawRenameRow(Rect r, LibraryNode n, float indent)
        {
            Rect field = new Rect(r.x + indent + Kit.S(20), r.y + Kit.S(1), r.width - indent - Kit.S(20) - 2 * r.height, r.height - Kit.S(2));
            _renameText = Widgets.TextField(field, "ab_org_rename", _renameText, n.Name);
            if (_renameFocus && Event.current.type == EventType.Repaint)
            {
                _renameFocus = false;
                GUI.FocusControl("ab_org_rename");
            }
            Event e = Event.current;
            bool focused = GUI.GetNameOfFocusedControl() == "ab_org_rename";
            bool enter = e.type == EventType.KeyDown && focused && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            bool esc = e.type == EventType.KeyDown && focused && e.keyCode == KeyCode.Escape;
            if (Widgets.IconButton(new Rect(field.xMax + Kit.S(2), r.y, r.height, r.height), "check", "Save the name (empty = original name)") || enter)
            {
                string id = _renaming!, text = _renameText;
                _renaming = null;
                Do(d => { d.Rename(id, text); return true; });
                if (enter) e.Use();
            }
            else if (Widgets.IconButton(new Rect(field.xMax + r.height, r.y, r.height, r.height), "x", "Keep the name") || esc)
            {
                _renaming = null;
                if (esc) e.Use();
            }
        }

        private void StartRename(LibraryNode n)
        {
            _renaming = n.Id;
            _renameText = n.Name;
            _renameFocus = true;
        }

        // ---------------------------------------------------------------- selection helpers

        private void SelectOnly(Pane pane, string id)
        {
            _selL.Clear();
            _selR.Clear();
            (pane == Pane.Left ? _selL : _selR).Add(id);
            SetAnchor(pane, id);
        }

        private void ClearOther(Pane pane) => (pane == Pane.Left ? _selR : _selL).Clear();

        private string? Anchor(Pane pane) => pane == Pane.Left ? _anchorL : _anchorR;

        private void SetAnchor(Pane pane, string id)
        {
            if (pane == Pane.Left) _anchorL = id; else _anchorR = id;
        }

        /// <summary>Content ids of the current selection (whichever pane holds it).</summary>
        private List<string> SelectedContent()
        {
            var ids = new List<string>();
            if (_selL.Count > 0)
            {
                foreach (var id in _selL)
                    if (OrganizeOps.ContentOfOriginal(_lib!, id) is string c && !ids.Contains(c)) ids.Add(c);
            }
            else
            {
                foreach (var id in _selR)
                    foreach (var c in OrganizeOps.ContentOfLibrary(_lib!, id))
                        if (!ids.Contains(c)) ids.Add(c);
            }
            return ids;
        }

        private LibraryNode? SingleRight() => _selL.Count == 0 && _selR.Count == 1 ? _lib!.Find(_selR.First()) : null;

        // ---------------------------------------------------------------- drag & drop

        private void StartDrag(Pane pane)
        {
            _dragIds = SelectedContent();
            if (_dragIds.Count == 0) return;
            _dragging = true;
            var sel = pane == Pane.Left ? _selL : _selR;
            var tree = pane == Pane.Left ? _orig! : _lib!;
            _dragLabel = sel.Count == 1 ? tree.Find(sel.First())?.Name ?? "1 item" : sel.Count + " items";
        }

        private void FinishDrag()
        {
            Event e = Event.current;
            if (_pressed && !_dragging && e.rawType == EventType.MouseDrag
                && (GUIUtility.GUIToScreenPoint(e.mousePosition) - _pressPos).sqrMagnitude > Kit.S(6) * Kit.S(6))
                StartDrag(_pressPane);
            if (_dragging && e.type == EventType.Repaint)
            {
                Vector2 m = e.mousePosition;
                float w = Mathf.Min(Kit.S(260), Kit.TextWidth(_dragLabel, Kit.Small) + Kit.S(36));
                Rect g = new Rect(m.x + Kit.S(14), m.y + Kit.S(8), w, Kit.S(24));
                Gfx.Rect(g, new Color(0.05f, 0.055f, 0.07f, 0.92f), Kit.S(12));
                Icons.Draw(new Rect(g.x + Kit.S(6), g.y + Kit.S(4), Kit.S(16), Kit.S(16)), "move", Kit.Accent);
                Gfx.Text(new Rect(g.x + Kit.S(26), g.y, w - Kit.S(30), g.height), Kit.Fit(_dragLabel, Kit.Small, w - Kit.S(30)), Kit.Small, Color.white);
            }
            if (e.rawType == EventType.MouseUp)
            {
                if (_dragging)
                {
                    if (_dropTarget != null || _dropTop) MoveSelection(_dropTop ? null : _dropTarget);
                    else C.Message("Drop onto a folder in the library, or onto its title line for the top level.");
                }
                _pressed = _dragging = false;
                _dropTarget = null;
                _dropTop = false;
            }
            else if (_dragging && e.type == EventType.Repaint)
            {
                // the targets are found again while the rows are drawn next frame
                _dropTarget = null;
                _dropTop = false;
            }
        }

        private void MoveSelection(string? folderId)
        {
            var ids = _dragging ? _dragIds : SelectedContent();
            if (ids.Count == 0) return;
            string reason = "";
            Do(d =>
            {
                foreach (var id in ids)
                    if (!d.Move(id, folderId, out reason)) return false;
                return true;
            }, null);
            if (reason.Length > 0) C.Message(reason);
            if (folderId != null) _expR.Add(folderId);
        }

        // ---------------------------------------------------------------- actions

        private sealed class Act
        {
            public string Label = "", Icon = "", Tip = "";
            public bool Enabled;
            public ButtonKind Kind = ButtonKind.Normal;
            public Action Run = () => { };
        }

        private List<Act> Actions()
        {
            var list = new List<Act>();
            var content = SelectedContent();
            var single = SingleRight();
            int nSel = _selL.Count + _selR.Count;

            // new folder: inside the one selected folder, else top level
            string? parent = single?.Kind == NodeKind.Folder ? single.Id : null;
            list.Add(new Act
            {
                Label = "New folder", Icon = "folder-plus", Enabled = true,
                Tip = parent != null ? "A new folder inside “" + single!.Name + "”" : "A new folder at the top level",
                Run = () =>
                {
                    string id = "";
                    if (Do(d => { id = d.CreateFolder("New folder", parent); return true; }) && _lib!.Find(id) is { } f)
                    {
                        if (parent != null) _expR.Add(parent);
                        _selL.Clear(); _selR.Clear(); _selR.Add(id);
                        StartRename(f);
                    }
                }
            });
            bool movable = content.Count > 0;
            list.Add(new Act
            {
                Label = "Into new folder", Icon = "folder-tree", Enabled = movable,
                Tip = movable ? "Puts the selection into a new folder" : "Select groups, categories or folders first",
                Run = () =>
                {
                    string id = "";
                    string reason = "";
                    var ids = content;
                    if (Do(d =>
                        {
                            id = d.CreateFolder("New folder", null);
                            foreach (var c in ids)
                                if (!d.Move(c, id, out reason)) return false;
                            return true;
                        }) && _lib!.Find(id) is { } f)
                    {
                        _selL.Clear(); _selR.Clear(); _selR.Add(id); _expR.Add(id);
                        StartRename(f);
                    }
                    else if (reason.Length > 0) C.Message(reason);
                }
            });
            list.Add(new Act
            {
                Label = "Move to…", Icon = "move", Enabled = movable && _draft!.Folders.Count > 0,
                Tip = !movable ? "Select something first" : _draft!.Folders.Count == 0 ? "There is no folder yet" : "Choose a folder (or drag onto one)",
                Run = () => Menus.Open("ab_org_move", Event.current.mousePosition, MoveMenu())
            });
            var kind = OrganizeOps.CanUnite(content, out string uniteWhy);
            list.Add(new Act
            {
                Label = "Unite", Icon = "group", Enabled = kind != UniteKind.None, Tip = kind == UniteKind.None ? uniteWhy :
                    kind == UniteKind.Groups ? "Show these groups as one; categories with the same name inside are put together" : "Show these categories as one category",
                Run = () => Unite(kind, content)
            });
            var pull = _selL.Count == 1 ? OrganizeOps.PullOutTarget(_lib!, _draft!, _selL.First()) : null;
            list.Add(new Act
            {
                Label = "Pull out", Icon = "ungroup", Enabled = pull != null,
                Tip = pull != null ? "Takes it out of “" + (_lib!.Find(pull.Value.Union)?.Name ?? "the union") + "” again"
                    : _selL.Count != 1 ? "Select one group or category on the left that is part of one of your unions" : "This one is not part of a union of yours",
                Run = () => { var p = pull!.Value; Do(d => d.PullOut(p.Union, p.Source)); }
            });
            bool union = single != null && (single.Id.StartsWith("gv:", StringComparison.Ordinal) || single.Id.StartsWith("cv:", StringComparison.Ordinal));
            list.Add(new Act
            {
                Label = "Dissolve", Icon = "ungroup", Enabled = union,
                Tip = union ? "Everything in this union goes back to where it was" : "Select one of your unions on the right",
                Run = () => Do(d => d.Dissolve(single!.Id))
            });
            list.Add(new Act
            {
                Label = "Rename", Icon = "pencil", Enabled = single != null,
                Tip = single != null ? "Rename “" + single.Name + "” (F2)" : _selL.Count > 0 ? "Rename in the library pane on the right" : "Select one node on the right",
                Run = () => StartRename(single!)
            });
            string? rejectWhy;
            var reject = RejectAction(single, out rejectWhy);
            list.Add(new Act { Label = "Not automatic", Icon = "x", Enabled = reject != null, Tip = rejectWhy ?? "", Run = reject ?? (() => { }) });
            var inFolder = content.Where(c => !c.StartsWith("f:", StringComparison.Ordinal) && _draft!.FolderOf(c) != null).ToList();
            list.Add(new Act
            {
                Label = "Back to its place", Icon = "undo-2", Enabled = inFolder.Count > 0,
                Tip = inFolder.Count > 0 ? "Takes it out of its folder, back to where it belongs automatically" : "Only for things you moved into a folder",
                Run = () => { string r = ""; Do(d => { foreach (var c in inFolder) d.Move(c, null, out r); return true; }); }
            });
            bool folder = single?.Kind == NodeKind.Folder;
            list.Add(new Act
            {
                Label = "Delete folder", Icon = "trash-2", Kind = ButtonKind.Ghost, Enabled = folder,
                Tip = folder ? "Removes the folder; sub-folders move up, everything else goes back to its place. Nothing is lost." : "Select one folder on the right",
                Run = () => Do(d => d.DeleteFolder(single!.Id))
            });
            bool canOrder = single != null && single.Parent != null && single.Parent.Children.Count > 1;
            list.Add(new Act { Label = "", Icon = "arrow-up", Enabled = canOrder && single!.Parent!.Children[0] != single, Tip = canOrder ? "Earlier among its siblings" : "Select one node on the right", Run = () => Reorder(single!, -1) });
            list.Add(new Act { Label = "", Icon = "arrow-down", Enabled = canOrder && single!.Parent!.Children[single.Parent.Children.Count - 1] != single, Tip = canOrder ? "Later among its siblings" : "Select one node on the right", Run = () => Reorder(single!, 1) });
            int rejected = RejectedAuto().Count;
            list.Add(new Act
            {
                Label = "Turned off (" + rejected + ")", Icon = "eye-off", Kind = ButtonKind.Ghost, Enabled = rejected > 0,
                Tip = rejected > 0 ? "Automatic groupings you turned off; click to turn one on again" : "You have not turned off any automatic grouping",
                Run = () => Menus.Open("ab_org_rejected", Event.current.mousePosition, RejectedMenu())
            });
            if (nSel > 0 && Event.current.type == EventType.KeyDown && GUIUtility.keyboardControl == 0)
            {
                if (Event.current.keyCode == KeyCode.F2 && single != null) { StartRename(single); Event.current.Use(); }
                if (Event.current.keyCode == KeyCode.Escape) { _selL.Clear(); _selR.Clear(); Event.current.Use(); }
            }
            return list;
        }

        private Action? RejectAction(LibraryNode? n, out string? why)
        {
            why = null;
            if (n == null) { why = "Select one automatic node on the right (marked “auto”)"; return null; }
            string id = n.Id;
            if (id.StartsWith("ap:", StringComparison.Ordinal) || id.StartsWith("as:", StringComparison.Ordinal))
            {
                why = "Separates what was put together automatically; you can turn it on again under “Turned off”";
                return () => Do(d => { d.Reject(id); return true; });
            }
            if (id.StartsWith("pc:", StringComparison.Ordinal))
            {
                var pair = id.Substring(3, id.LastIndexOf(':') - 3);
                why = "Separates the female/male pair “" + (_lib!.Find("ap:" + pair)?.Name ?? pair) + "” this category belongs to";
                return () => Do(d => { d.Reject("ap:" + pair); return true; });
            }
            if (n.Kind == NodeKind.Category && n.Units.Count > 1 && !id.StartsWith("cv:", StringComparison.Ordinal))
            {
                var others = n.Units.Skip(1).ToList();
                why = "Keeps these " + n.Units.Count + " same-name categories apart";
                return () => Do(d => { foreach (var u in others) d.Reject(LibraryData.NoNameMergeId(u)); return true; });
            }
            why = n.IsAuto ? "This automatic node cannot be turned off on its own" : "“" + n.Name + "” was not put together automatically";
            return null;
        }

        private List<string> RejectedAuto() =>
            _draft!.Rejected.Where(x => x.StartsWith("ap:", StringComparison.Ordinal) || x.StartsWith("as:", StringComparison.Ordinal) || x.StartsWith("nm:", StringComparison.Ordinal))
                .OrderBy(x => x, StringComparer.Ordinal).ToList();

        private string RejectedName(string id)
        {
            var auto = C.Auto!;
            if (id.StartsWith("ap:", StringComparison.Ordinal)) return "Pair: " + C.Names.Display(auto.Pairs.FirstOrDefault(p => p.Id == id)?.Name ?? id);
            if (id.StartsWith("as:", StringComparison.Ordinal)) return "Roles: " + C.Names.Display(auto.CategorySets.FirstOrDefault(p => p.Id == id)?.Name ?? id);
            string unit = id.Substring(3);
            var cats = _lib!.UnitCats.TryGetValue(unit, out var l) ? l : null;
            return "Same name: " + (cats != null && cats.Count > 0 ? C.Names.Display(cats[0].Name) + " (" + C.Names.Display(C.Snapshot!.GroupById(cats[0].Group)?.Name ?? "") + ")" : unit);
        }

        private List<MenuItem> RejectedMenu()
        {
            var items = new List<MenuItem>();
            foreach (var id in RejectedAuto())
            {
                string x = id;
                items.Add(new MenuItem("Turn on: " + RejectedName(x), "eye", () => Do(d => { d.Unreject(x); return true; })));
            }
            return items;
        }

        private List<MenuItem> MoveMenu()
        {
            var items = new List<MenuItem> { new MenuItem("Top level", "layers", () => MoveSelection(null)) };
            void Walk(string? parent, int depth)
            {
                foreach (var f in _draft!.Folders.Where(f => f.ParentId == parent).OrderBy(f => f.Order))
                {
                    string id = f.Id;
                    string name = _draft.Renames.TryGetValue(id, out var rn) ? rn : f.Name;
                    items.Add(new MenuItem(new string(' ', depth * 3) + name, "folder", () => MoveSelection(id)));
                    if (depth < 8) Walk(f.Id, depth + 1);
                }
            }
            Walk(null, 0);
            return items;
        }

        private List<MenuItem> RowMenu(Pane pane, LibraryNode n)
        {
            var items = new List<MenuItem>();
            foreach (var a in Actions())
            {
                if (a.Label.Length == 0) continue;
                var act = a;
                items.Add(new MenuItem(a.Label, a.Icon, () => act.Run(), a.Enabled));
            }
            return items;
        }

        private void Unite(UniteKind kind, List<string> ids)
        {
            string name = ids.Select(id => _lib!.Find(id)?.Name).FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? "United";
            string uid = "";
            if (Do(d => { uid = kind == UniteKind.Groups ? d.UniteGroups(name, ids) : d.UniteCategories(name, ids); return true; }) && _lib!.Find(uid) is { } u)
            {
                for (var p = u.Parent; p != null; p = p.Parent) _expR.Add(p.Id);
                _selL.Clear(); _selR.Clear(); _selR.Add(uid);
                StartRename(u);
            }
        }

        private void Reorder(LibraryNode n, int delta)
        {
            var sibs = n.Parent!.Children.Select(c => c.Id).ToList();
            int i = sibs.IndexOf(n.Id), j = i + delta;
            if (i < 0 || j < 0 || j >= sibs.Count) return;
            (sibs[i], sibs[j]) = (sibs[j], sibs[i]);
            Do(d => { d.SetOrder(sibs); return true; });
        }

        // ---------------------------------------------------------------- bar

        private float ButtonWidth(Act a) => a.Label.Length == 0 ? Kit.T.RowH : Kit.TextWidth(a.Label, Kit.Body) + Kit.S(40);

        private float MeasureBar(List<Act> acts, float width)
        {
            float rowH = Kit.T.RowH, x = 0, y = Kit.S(22) + rowH;
            foreach (var a in acts)
            {
                float w = ButtonWidth(a);
                if (x + w > width && x > 0) { x = 0; y += rowH + Kit.S(4); }
                x += w + Kit.S(4);
            }
            return y;
        }

        private void DrawBar(Rect r, List<Act> acts)
        {
            float rowH = Kit.T.RowH;
            int nL = _selL.Count, nR = _selR.Count;
            string what = nL + nR == 0 ? "Nothing selected · click, Ctrl/Shift+click, drag onto a folder" :
                (nL > 0 ? nL + " selected in the original" : nR + " selected in the library") + " · " + SelectedContent().Count + " item(s)";
            Gfx.Text(new Rect(r.x, r.y, r.width, Kit.S(20)), Kit.Fit(what, Kit.Small, r.width), Kit.Small, Kit.TextDim);
            float x = r.x, y = r.y + Kit.S(22);
            Act? run = null;
            foreach (var a in acts)
            {
                float w = ButtonWidth(a);
                if (x + w > r.xMax && x > r.x) { x = r.x; y += rowH + Kit.S(4); }
                if (Widgets.Button(new Rect(x, y, w, rowH), a.Label, a.Icon, a.Kind, a.Enabled, a.Tip)) run = a;
                x += w + Kit.S(4);
            }
            run?.Run();
        }
    }
}
