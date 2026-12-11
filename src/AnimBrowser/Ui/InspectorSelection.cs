using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Layout;
using HS2SandboxPlugin.AnimBrowserNext.Model;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Selection tab (spec §5.3): picture, name (rename), original name, place, tags, favourite, apply (by phase),
    /// and card editing — roles per member, bundle the selection into a card, dissolve a card.</summary>
    internal sealed partial class Inspector
    {
        private const string SelScroll = "ab_insp_sel";
        private string? _renaming;
        private string _renameText = "";
        private float _selContentH = 400f;

        private List<Entry> SelectedEntries()
        {
            var list = new List<Entry>();
            foreach (var key in C.Selected)
                if (C.EntryByKey(key) is { } e) list.Add(e);
            return list;
        }

        private void DrawSelection(Rect body)
        {
            if (C.Loading)
            {
                Widgets.Empty(body, "refresh-cw", C.LoadingText);
                return;
            }
            var sel = SelectedEntries();
            if (sel.Count == 0)
            {
                Rect hint = new Rect(body.x, body.y, body.width, Mathf.Min(body.height, Kit.S(180)));
                Widgets.Empty(hint, "image", "Click an animation to apply it.\nCtrl or Shift + click selects without applying.");
                if (C.ImportNote != null && body.height > Kit.S(260))
                {
                    Rect note = new Rect(body.x, hint.yMax + Kit.S(8), body.width, body.yMax - hint.yMax - Kit.S(8));
                    Widgets.Section(new Rect(note.x, note.y, note.width, Kit.T.RowH), "Taken over from v1");
                    GUI.Label(new Rect(note.x, note.y + Kit.T.RowH, note.width, note.height - Kit.T.RowH), C.ImportNote, WrapStyle());
                }
                return;
            }
            float scroll = VirtualScroll.Begin(body, SelScroll, _selContentH);
            try
            {
                float w = VirtualScroll.ContentWidth(body, _selContentH);
                float y = -scroll;
                if (sel.Count == 1) y = DrawOne(sel[0], w, y);
                else y = DrawMany(sel, w, y);
                _selContentH = y + scroll + Kit.S(8);
            }
            finally
            {
                VirtualScroll.End();
            }
        }

        private static GUIStyle? _wrap;

        private static GUIStyle WrapStyle()
        {
            if (_wrap == null || _wrap.fontSize != Kit.Small.fontSize)
                _wrap = new GUIStyle(Kit.Small) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            _wrap.normal.textColor = Kit.TextDim;
            return _wrap;
        }

        private float Line(float y, float w, string text, bool dim = false, bool small = false)
        {
            float h = small ? Kit.S(18) : Kit.T.RowH;
            Widgets.Label(new Rect(0, y, w, h), Kit.Fit(text, small ? Kit.Small : Kit.Body, w), dim, small);
            return y + h;
        }

        // ---------------------------------------------------------------- one entry

        private float DrawOne(Entry e, float w, float y)
        {
            var t = Kit.T;
            float rowH = t.RowH;
            string name = C.NameOf(e);

            // picture (live preview while the mouse is over it)
            float picH = Mathf.Min(w, Kit.S(220));
            Rect pic = new Rect(0, y, w, picH);
            bool overPic = Kit.Hover(pic) || _w.DevHoverKey == e.Key;
            Texture? sheet = overPic && C.Options.HoverPreview ? _w.Sheets.Frame(e) : null;
            if (overPic && sheet == null) _w.Preview.Hover(e);
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(pic, Kit.Placeholder, t.RadiusCard);
                Texture? live = sheet ?? (overPic && _w.Preview.ShownKey == e.Key ? _w.Preview.Texture : null);
                string? path = ThumbPaths.Find(e);
                var tex = live ?? (path != null ? _w.Thumbs.Get(path) : null);
                if (path != null && tex == null) _w.Thumbs.Request(new List<string> { path });
                if (tex != null)
                {
                    float a = tex.width / (float)Mathf.Max(1, tex.height);
                    float pw = Mathf.Min(pic.width, pic.height * a), ph = pw / a;
                    Gfx.Texture(new Rect(pic.center.x - pw * 0.5f, pic.center.y - ph * 0.5f, pw, ph), tex, t.RadiusCard, Color.white);
                }
                else Icons.Draw(Kit.Sq(pic, Kit.S(36)), "person-standing", Kit.TextDim * new Color(1, 1, 1, 0.5f));
            }
            if (overPic) Tooltip.Set(pic, !C.Options.HoverPreview ? "Hover preview is off (⋯ → Settings…)"
                : sheet != null ? "Recorded animation while the mouse is here" : "Stick-figure preview while the mouse is here (Smart capture records the real animation)");
            y += picH + Kit.S(8);

            // name + rename
            Rect starR = new Rect(w - rowH, y, rowH, rowH);
            Rect penR = new Rect(starR.x - rowH - Kit.S(2), y, rowH, rowH);
            if (_renaming == e.Key)
            {
                _renameText = Widgets.TextField(new Rect(0, y, penR.x - Kit.S(4), rowH), "ab_rename", _renameText, name);
                Event ev = Event.current;
                bool enter = ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == "ab_rename";
                if (Widgets.IconButton(penR, "check", "Save the name (empty = original name)") || enter)
                {
                    C.Edit(d => { d.Rename(e.Key, _renameText); return true; });
                    _renaming = null;
                    if (enter) ev.Use();
                }
            }
            else
            {
                Gfx.Text(new Rect(0, y, penR.x - Kit.S(4), rowH), Kit.Fit(name, Kit.Title, penR.x - Kit.S(4)), Kit.Title, Kit.Text);
                if (Widgets.IconButton(penR, "pencil", "Rename"))
                {
                    _renaming = e.Key;
                    _renameText = C.Data.Renames.TryGetValue(e.Key, out var cur) ? cur : name;
                }
            }
            bool fav = C.IsFavorite(e);
            if (Widgets.IconButton(starR, "star", fav ? "Remove from favourites" : "Add to favourites", fav)) C.ToggleFavorite(e);
            y += rowH;

            // original name, place
            string original = e.Card != null ? e.Card.Name : C.Snapshot?.Find(e.Single!.Value)?.Name ?? "";
            if (original.Length > 0 && original != name) y = Line(y, w, original, dim: true, small: true);
            y = Line(y, w, C.PathOf(e.Primary), dim: true, small: true);
            if (e.Card == null) y = Line(y, w, "ID " + e.Single!.Value.Key, dim: true, small: true);
            y += Kit.S(6);

            // tags
            y = DrawTagEditor(new List<Entry> { e }, w, y) + Kit.S(6);

            // apply
            if (e.Card == null)
            {
                if (Widgets.Button(new Rect(0, y, w, rowH), "Apply to selected characters", "play", ButtonKind.Primary)) C.Apply(e);
                y += rowH + Kit.S(8);
                return OneActions(e, w, y) + Kit.S(4);
            }
            var phases = RoleAssign.Phases(e.Card);
            if (phases.Count <= 1)
            {
                if (Widgets.Button(new Rect(0, y, w, rowH), "Apply card by roles", "play", ButtonKind.Primary)) C.Apply(e);
            }
            else
            {
                float bw = (w - (phases.Count - 1) * Kit.S(4)) / phases.Count;
                for (int i = 0; i < phases.Count; i++)
                    if (Widgets.Button(new Rect(i * (bw + Kit.S(4)), y, bw, rowH), GalleryView.PhaseLabel(phases[i]), i == 0 ? "play" : null,
                            phases[i] == RoleAssign.DefaultPhase(e.Card) ? ButtonKind.Primary : ButtonKind.Normal))
                        C.Apply(e, phases[i]);
            }
            y += rowH + Kit.S(8);
            y = OneActions(e, w, y) + Kit.S(4);
            return DrawCard(e, w, y);
        }

        /// <summary>The action row of one tile, as in the Pose Browser.</summary>
        private float OneActions(Entry e, float w, float y)
        {
            var actions = new List<(string label, string icon, Action run, string? tip)>
            {
                ("Image", "camera", () => _w.OpenSmartCapture(new List<Entry> { e }),
                    C.SmartCaptureAvailable ? "Capture a new thumbnail (Smart Capture)" : "Capture a new thumbnail by hand"),
                ("Tree", "folder-tree", () => _w.RevealInTree(e), "Show this tile in the tree"),
                ("Controls", "sliders-horizontal", () => Tab = InspectorTabs.Controls, "Speed, time, loop, FK/IK of the selected characters"),
            };
            return ActionButtons(w, y, actions);
        }

        private readonly List<float> _actionWidths = new List<float>();
        private readonly List<Box> _actionFlow = new List<Box>();

        /// <summary>Buttons spread evenly per line (the Pose Browser's inspector action row).</summary>
        private float ActionButtons(float w, float y, List<(string label, string icon, Action run, string? tip)> actions)
        {
            float rowH = Kit.T.RowH;
            _actionWidths.Clear();
            foreach (var a in actions) _actionWidths.Add(Mathf.Max(Kit.S(86), Kit.TextWidth(a.label, Kit.Body) + Kit.S(40)));
            FlowWrap.Layout(_actionWidths, w, rowH, Kit.S(6), _actionFlow, out float h);
            var rects = _actionFlow;
            for (int i = 0; i < actions.Count; i++)
            {
                var b = rects[i];
                float lineW = 0;
                int count = 0;
                for (int k = 0; k < rects.Count; k++)
                    if (Mathf.Approximately(rects[k].Y, b.Y)) { lineW += rects[k].W; count++; }
                float extra = count > 0 ? (w - lineW - (count - 1) * Kit.S(6)) / count : 0;
                int pos = 0;
                for (int k = 0; k < i; k++)
                    if (Mathf.Approximately(rects[k].Y, b.Y)) pos++;
                float x = b.X + pos * extra;
                if (Widgets.Button(new Rect(x, y + b.Y, b.W + extra, rowH), actions[i].label, actions[i].icon, ButtonKind.Normal, tooltip: actions[i].tip))
                    actions[i].run();
            }
            return y + h + Kit.S(6);
        }

        private float DrawCard(Entry e, float w, float y)
        {
            var card = e.Card!;
            float rowH = Kit.T.RowH;
            var tree = C.Tree!;
            bool own = tree.IsUserCard(card);
            Widgets.Section(new Rect(0, y, w, rowH), own ? "Your card · " + card.Members.Count + " animations" : "Found automatically · " + card.Members.Count + " animations");
            y += rowH;
            CardMember? removeMember = null;
            foreach (var m in card.Members.OrderBy(m => (int)m.Phase).ThenBy(m => m.Gender == Gender.Female ? 0 : m.Gender == Gender.Male ? 1 : 2).ThenBy(m => m.Ordinal))
            {
                Rect row = new Rect(0, y, w, rowH);
                string role = GalleryView.RoleLabelOf(m);
                float rw = Kit.S(40), pw = Kit.S(40);
                Rect roleR = new Rect(0, y + Kit.S(2), rw, rowH - Kit.S(4));
                Rect phaseR = new Rect(rw + Kit.S(4), y + Kit.S(2), pw, rowH - Kit.S(4));
                Rect delR = new Rect(w - rowH, y, rowH, rowH);
                Rect playR = new Rect(delR.x - rowH, y, rowH, rowH);
                Rect nameR = new Rect(phaseR.xMax + Kit.S(6), y, playR.x - phaseR.xMax - Kit.S(8), rowH);
                if (Widgets.Chip(roleR, role, null, ChipState.Include, "Role: click = female → male → anyone · right-click = next number") is var rc && rc != ChipClick.None)
                {
                    var target = m;
                    EditCard(e, c =>
                    {
                        var mm = c.Members.First(x => x.Ref == target.Ref);
                        if (rc == ChipClick.Left) mm.Gender = mm.Gender == Gender.Female ? Gender.Male : mm.Gender == Gender.Male ? Gender.Unknown : Gender.Female;
                        else mm.Ordinal = (mm.Ordinal + 1) % 5;
                    });
                    return y;
                }
                if (Widgets.Chip(phaseR, GalleryView.PhaseLabel(m.Phase), null, ChipState.Neutral, "Phase: click = in → loop → out → none") != ChipClick.None)
                {
                    var target = m;
                    EditCard(e, c =>
                    {
                        var mm = c.Members.First(x => x.Ref == target.Ref);
                        mm.Phase = mm.Phase == Phase.In ? Phase.Loop : mm.Phase == Phase.Loop ? Phase.Out : mm.Phase == Phase.Out ? Phase.None : Phase.In;
                    });
                    return y;
                }
                string an = tree.AnimName(m.Ref);
                Gfx.Text(nameR, Kit.Fit(an, Kit.Small, nameR.width), Kit.Small, Kit.Text);
                if (Kit.Hover(nameR)) Tooltip.Set(nameR, an + "\n" + C.PathOf(m.Ref) + "\nID " + m.Ref.Key);
                if (Widgets.IconButton(playR, "play", "Apply only this animation, to the character that fits its role"))
                    C.ApplyMember(m);
                if (card.Members.Count > 2 && Widgets.IconButton(delR, "x", "Take this animation out of the card")) removeMember = m;
                y += rowH;
            }
            if (removeMember != null)
            {
                var target = removeMember;
                EditCard(e, c => c.Members.RemoveAll(x => x.Ref == target.Ref));
                return y;
            }
            y += Kit.S(6);
            if (Widgets.Button(new Rect(0, y, w, rowH), own ? "Dissolve card" : "Not a card — show singly", "ungroup", ButtonKind.Ghost,
                    tooltip: own ? "The animations show as single tiles again." : "This card was found automatically; it will not be built again (undo in the Selection of a single member)."))
            {
                if (own) C.Edit(d => d.RemoveCard(card.Id));
                else C.Edit(d => { d.Reject(card.Id); return true; });
                C.Selected.Clear();
                return y;
            }
            y += rowH + Kit.S(4);
            if (!own && !C.Data.Confirmed.Contains(card.Id))
            {
                if (Widgets.Button(new Rect(0, y, w, rowH), "This card is right", "check", ButtonKind.Ghost, tooltip: "Marks the automatic card as checked (kept even if the detection changes)."))
                    C.Edit(d => { d.Confirm(card.Id); return true; });
                y += rowH + Kit.S(4);
            }
            return y;
        }

        private void EditCard(Entry e, Action<CardData> change)
        {
            if (e.Card != null) C.EditCard(e.Card, change);
        }

        // ---------------------------------------------------------------- tags

        private string _tagText = "";

        /// <summary>Tags of the entries (for several: the ones all of them have, others dimmed); click a tag to remove it,
        /// type to add one (existing tags are offered as you type).</summary>
        private float DrawTagEditor(List<Entry> entries, float w, float y)
        {
            float rowH = Kit.T.RowH, chipH = Kit.S(22);
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in entries)
                foreach (var t in C.Tags.TagsOf(e.Key))
                    counts[t] = counts.TryGetValue(t, out int n) ? n + 1 : 1;
            float x = 0;
            foreach (var kv in counts.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                bool allHave = kv.Value == entries.Count;
                string label = allHave || entries.Count == 1 ? kv.Key : kv.Key + " " + kv.Value + "/" + entries.Count;
                float cw = Mathf.Min(w, Widgets.ChipWidth(label, null));
                if (x + cw > w && x > 0) { x = 0; y += chipH + Kit.S(4); }
                var click = Widgets.Chip(new Rect(x, y, cw, chipH), label, null, allHave ? ChipState.Include : ChipState.Neutral,
                    "Click: remove" + (entries.Count > 1 ? " from all selected" : "") + (allHave ? "" : " · right-click: add to all selected"));
                if (click == ChipClick.Left) { C.RemoveTag(entries, kv.Key); return y; }
                if (click == ChipClick.Right && !allHave) { C.AddTag(entries, kv.Key); return y; }
                x += cw + Kit.S(4);
            }
            if (counts.Count > 0) y += chipH + Kit.S(6);
            Rect addR = new Rect(w - rowH, y, rowH, rowH);
            _tagText = Widgets.TextField(new Rect(0, y, addR.x - Kit.S(4), rowH), "ab_tag_add", _tagText, "Add a tag…", "tag");
            Event ev = Event.current;
            bool enter = ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == "ab_tag_add";
            if ((Widgets.IconButton(addR, "plus", "Add the tag", enabled: _tagText.Trim().Length > 0) || enter) && _tagText.Trim().Length > 0)
            {
                C.AddTag(entries, _tagText);
                _tagText = "";
                if (enter) ev.Use();
            }
            y += rowH + Kit.S(4);
            string typed = _tagText.Trim();
            if (typed.Length > 0)
            {
                var offer = C.Tags.AllTags.Where(t => t.IndexOf(typed, StringComparison.OrdinalIgnoreCase) >= 0 && !counts.ContainsKey(t))
                    .OrderBy(t => t.StartsWith(typed, StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenBy(t => t, StringComparer.OrdinalIgnoreCase).Take(8).ToList();
                x = 0;
                foreach (var t in offer)
                {
                    float cw = Mathf.Min(w, Widgets.ChipWidth(t, null));
                    if (x + cw > w && x > 0) { x = 0; y += chipH + Kit.S(4); }
                    if (Widgets.Chip(new Rect(x, y, cw, chipH), t, null, ChipState.Neutral, "Add this tag") == ChipClick.Left)
                    {
                        C.AddTag(entries, t);
                        _tagText = "";
                        return y;
                    }
                    x += cw + Kit.S(4);
                }
                if (offer.Count > 0) y += chipH + Kit.S(4);
            }
            return y;
        }

        // ---------------------------------------------------------------- several entries

        private float DrawMany(List<Entry> sel, float w, float y)
        {
            float rowH = Kit.T.RowH;
            int anims = sel.Sum(e => e.Card?.Members.Count ?? 1);
            Gfx.Text(new Rect(0, y, w, rowH), sel.Count + " selected · " + anims + " animations", Kit.Title, Kit.Text);
            y += rowH + Kit.S(6);
            foreach (var e in sel.Take(8)) y = Line(y, w, "· " + C.NameOf(e), small: true);
            if (sel.Count > 8) y = Line(y, w, "… and " + (sel.Count - 8) + " more", dim: true, small: true);
            y += Kit.S(8);
            y = DrawTagEditor(sel, w, y) + Kit.S(6);
            bool allFav = sel.All(C.IsFavorite);
            var many = sel;
            y = ActionButtons(w, y, new List<(string label, string icon, Action run, string? tip)>
            {
                ("Images", "camera", () => _w.OpenSmartCapture(many), "Capture thumbnails of the selected tiles (Smart Capture)"),
                (allFav ? "Unstar" : "Star all", "star", () => { foreach (var e in many) C.Tags.SetFavorite(e.Key, !allFav); },
                    allFav ? "Remove all from favourites" : "Add all to favourites"),
            });
            bool canBundle = anims >= 2 && anims <= 24;
            if (Widgets.Button(new Rect(0, y, w, rowH), "Bundle into one card", "group", ButtonKind.Primary, canBundle,
                    canBundle ? "One tile; roles and phases come from the names and can be changed afterwards." : "A card holds 2 to 24 animations."))
                Bundle(sel);
            y += rowH + Kit.S(4);
            if (Widgets.Button(new Rect(0, y, w, rowH), "Select none", "square-dashed", ButtonKind.Ghost)) _w.Gallery.SelectNone();
            return y + rowH;
        }

        private void Bundle(List<Entry> sel)
        {
            var tree = C.Tree;
            if (tree == null) return;
            var refs = new List<AnimRef>();
            foreach (var e in sel)
                if (e.Card != null) refs.AddRange(e.Card.Members.Select(m => m.Ref));
                else refs.Add(e.Single!.Value);
            refs = refs.Distinct().ToList();
            var card = new CardData { Name = C.NameOf(sel[0]) };
            foreach (var r in refs)
            {
                string n = C.Snapshot?.Find(r)?.Name ?? "";
                var phase = NameHints.Phase(n, out _);
                var role = NameHints.Role(n);
                card.Members.Add(new CardMember { Ref = r, Phase = phase, Gender = role.HasGender ? role.Gender : Gender.Unknown, Ordinal = role.HasOrdinal ? role.Ordinal : 0 });
            }
            var autoCards = sel.Where(e => e.Card != null && !tree.IsUserCard(e.Card)).Select(e => e.Card!.Id).ToList();
            C.Edit(d =>
            {
                foreach (var id in autoCards) d.Reject(id);
                d.AddCard(card);
                return true;
            });
            C.Selected.Clear();
            C.Selected.Add(card.Id);
            C.Anchor = card.Id;
            C.Message("Card created. Check the roles in the list below the picture.");
        }
    }
}
