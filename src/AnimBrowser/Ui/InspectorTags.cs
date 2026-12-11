using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Tags;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Tag manager (drawn by the "Tag categories" dialog): every tag by category, with how often it is used; rename, move to another category, delete; tag
    /// categories (new, rename, order, "fits anywhere"). Same file format as the Pose Browser's categories.</summary>
    internal sealed partial class Inspector
    {
        private string? _tagEdit, _catEdit;
        private string _tagEditText = "", _catEditText = "";
        private Dictionary<string, int>? _tagUse;
        private int _tagUseVersion = -1;

        private int Uses(string tag)
        {
            if (_tagUse == null || _tagUseVersion != C.Tags.Version)
            {
                _tagUse = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var k in C.Tags.Keys)
                    foreach (var t in C.Tags.TagsOf(k))
                        _tagUse[t] = _tagUse.TryGetValue(t, out int n) ? n + 1 : 1;
                _tagUseVersion = C.Tags.Version;
            }
            return _tagUse.TryGetValue(tag, out int c) ? c : 0;
        }

        internal float DrawTagManager(float w, float y)
        {
            float rowH = Kit.T.RowH, lineH = Kit.S(24);
            if (Widgets.Button(new Rect(0, y, w, rowH), "New tag category", "plus", ButtonKind.Ghost))
            {
                var c = C.TagCats.Add("New category");
                C.TagCategoriesChanged();
                _catEdit = c.Id;
                _catEditText = c.Name;
            }
            y += rowH + Kit.S(8);
            var all = C.Tags.AllTags.ToList();
            var cats = C.TagCats.Categories.ToList();
            for (int ci = 0; ci < cats.Count; ci++)
            {
                var cat = cats[ci];
                var tags = all.Where(t => C.TagCats.CategoryOf(t) == cat.Id).OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList();
                // category header
                if (_catEdit == cat.Id)
                {
                    _catEditText = Widgets.TextField(new Rect(0, y, w - rowH - Kit.S(4), rowH), "ab_cat_edit", _catEditText, cat.Name);
                    if (Widgets.IconButton(new Rect(w - rowH, y, rowH, rowH), "check", "Save the name") || EnterIn("ab_cat_edit"))
                    {
                        if (_catEditText.Trim().Length > 0) { C.TagCats.Rename(cat.Id, _catEditText.Trim()); C.TagCategoriesChanged(); }
                        _catEdit = null;
                    }
                }
                else
                {
                    float bx = w;
                    bool other = cat.Id == TagCategories.OtherId;
                    Rect del = new Rect(bx -= rowH, y, rowH, rowH);
                    Rect down = new Rect(bx -= rowH, y, rowH, rowH);
                    Rect up = new Rect(bx -= rowH, y, rowH, rowH);
                    Rect pen = new Rect(bx -= rowH, y, rowH, rowH);
                    Widgets.Section(new Rect(0, y, bx - Kit.S(4), rowH), cat.Name.ToUpperInvariant() + " · " + tags.Count);
                    if (Widgets.IconButton(pen, "pencil", "Rename the category", enabled: !other)) { _catEdit = cat.Id; _catEditText = cat.Name; }
                    if (Widgets.IconButton(up, "arrow-up", "Earlier", enabled: ci > 0)) { C.TagCats.Move(cat.Id, ci - 1); C.TagCategoriesChanged(); return y; }
                    if (Widgets.IconButton(down, "arrow-down", "Later", enabled: ci < cats.Count - 1)) { C.TagCats.Move(cat.Id, ci + 1); C.TagCategoriesChanged(); return y; }
                    if (Widgets.IconButton(del, "trash-2", other ? "\u201COther\u201D always stays" : "Remove the category (its tags go to \u201COther\u201D)", enabled: !other))
                    {
                        C.TagCats.Remove(cat.Id);
                        C.TagCategoriesChanged();
                        C.RefreshEntries();
                        return y;
                    }
                }
                y += rowH;
                bool anywhere = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "No tag here = fits anywhere", cat.MissingMeansAny,
                    tooltip: "Entries without any tag of this category count as matching every tag of it when filtering.");
                if (anywhere != cat.MissingMeansAny)
                {
                    C.TagCats.SetMissingMeansAny(cat.Id, anywhere);
                    C.TagCategoriesChanged();
                    C.RefreshEntries();
                }
                y += Kit.S(24);
                foreach (var tag in tags)
                {
                    if (_tagEdit == tag)
                    {
                        _tagEditText = Widgets.TextField(new Rect(0, y, w - rowH - Kit.S(4), rowH), "ab_tag_edit", _tagEditText, tag);
                        if (Widgets.IconButton(new Rect(w - rowH, y, rowH, rowH), "check", "Rename the tag everywhere") || EnterIn("ab_tag_edit"))
                        {
                            if (_tagEditText.Trim().Length > 0 && _tagEditText.Trim() != tag) C.RenameTag(tag, _tagEditText);
                            _tagEdit = null;
                            return y;
                        }
                        y += rowH + Kit.S(2);
                        continue;
                    }
                    Rect row = new Rect(0, y, w, lineH);
                    Rect more = new Rect(w - lineH, y, lineH, lineH);
                    if (Event.current.type == EventType.Repaint)
                    {
                        if (Kit.Hover(row)) Gfx.Rect(row, Kit.CardHover, Kit.S(4));
                        string n = Uses(tag).ToString();
                        float nw = Kit.TextWidth(n, Kit.Small) + Kit.S(8);
                        Gfx.Text(new Rect(Kit.S(8), y, more.x - nw - Kit.S(12), lineH), Kit.Fit(tag, Kit.Body, more.x - nw - Kit.S(12)), Kit.Body, Kit.Text);
                        Gfx.Text(new Rect(more.x - nw, y, nw, lineH), n, Kit.Small, Kit.TextDim);
                    }
                    if (Widgets.IconButton(more, "ellipsis", "Rename, move, delete"))
                        Menus.Open("ab_tag_menu", new Vector2(more.x, more.yMax), TagMenu(tag));
                    y += lineH;
                }
                y += Kit.S(10);
            }
            return y;
        }

        private static bool EnterIn(string control)
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) || GUI.GetNameOfFocusedControl() != control) return false;
            e.Use();
            return true;
        }

        private List<MenuItem> TagMenu(string tag)
        {
            var items = new List<MenuItem>
            {
                new MenuItem("Rename…", "pencil", () => { _tagEdit = tag; _tagEditText = tag; }),
                new MenuItem("Show entries with it", "filter", () =>
                {
                    C.TagFilter.Include.Clear();
                    C.TagFilter.Exclude.Clear();
                    C.TagFilter.Include.Add(tag);
                    C.TagFilterChanged();
                }),
                MenuItem.Sep(),
            };
            string current = C.TagCats.CategoryOf(tag);
            foreach (var c in C.TagCats.Categories)
            {
                if (c.Id == current) continue;
                string id = c.Id;
                items.Add(new MenuItem("Move to " + c.Name, "arrow-up-down", () => { C.TagCats.Assign(tag, id); C.TagCategoriesChanged(); C.RefreshEntries(); }));
            }
            items.Add(MenuItem.Sep());
            items.Add(new MenuItem("Delete tag", "trash-2", () => C.DeleteTag(tag), danger: true));
            return items;
        }
    }
}
