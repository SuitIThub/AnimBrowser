using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    public sealed class LegacyImportResult
    {
        public LibraryData Data = new LibraryData();
        public readonly List<string> Notes = new List<string>();
    }

    /// <summary>One-time import of v1's anim_browser_groups.json (spec §10): v1 cards identical to an automatic card
    /// become confirmations, all others the user's own cards; v1 tree merges become unions (or renames when the
    /// automatic order already does the merge); v1 display names become renames. Never throws: whatever cannot be
    /// read is skipped and reported in <see cref="LegacyImportResult.Notes"/>.</summary>
    public static class LegacyImport
    {
        public static LegacyImportResult Run(string? legacyJson, CatalogSnapshot s, AutoLayout auto)
        {
            var res = new LegacyImportResult();
            Dictionary<string, object?>? root = null;
            try
            {
                if (!string.IsNullOrEmpty(legacyJson) && MiniJson.TryParse(legacyJson!.TrimStart('﻿'), out var parsed))
                    root = MiniJson.Obj(parsed);
            }
            catch (Exception e)
            {
                res.Notes.Add("v1 file could not be read: " + e.Message);
            }
            if (root == null)
            {
                res.Notes.Add("v1 file is empty or not valid JSON; nothing imported.");
                return res;
            }
            var d = res.Data;
            var ctx = new Ctx(s, auto, d, res.Notes);
            Safe(res, "tree merges", () => ImportMerges(ctx, MiniJson.GetList(root, "treeMerges")));
            Safe(res, "names", () => ImportNames(ctx, MiniJson.GetList(root, "displayNames")));
            Safe(res, "cards", () => ImportCards(ctx, MiniJson.GetList(root, "displayGroups")));
            return res;
        }

        /// <summary>v1's "hide animations Studio does not list" (anim_browser_options.json); v1's default was on.</summary>
        public static bool HideNonStudioFromOptions(string? optionsJson)
        {
            try
            {
                if (string.IsNullOrEmpty(optionsJson) || !MiniJson.TryParse(optionsJson!.TrimStart('﻿'), out var parsed)) return true;
                return MiniJson.GetBool(MiniJson.Obj(parsed), "hideNonStudioCatalogAnimations", true);
            }
            catch (Exception)
            {
                return true;
            }
        }

        private static void Safe(LegacyImportResult r, string what, Action a)
        {
            try { a(); }
            catch (Exception e) { r.Notes.Add("v1 " + what + ": stopped early (" + e.GetType().Name + ": " + e.Message + ")"); }
        }

        private sealed class Ctx
        {
            public readonly CatalogSnapshot S;
            public readonly AutoLayout Auto;
            public readonly LibraryData D;
            public readonly List<string> Notes;
            /// <summary>v1 group-merge id → its groups (for "node:mgc:…" names).</summary>
            public readonly Dictionary<string, List<int>> MergeGroups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            private LibraryTree? _tree;

            public Ctx(CatalogSnapshot s, AutoLayout auto, LibraryData d, List<string> notes)
            {
                S = s; Auto = auto; D = d; Notes = notes;
            }

            /// <summary>The tree as far as imported (units are what unions and renames refer to).</summary>
            public LibraryTree Tree => _tree ??= LibraryBuilder.Build(S, Auto, D, x => x);
            public void Invalidate() => _tree = null;

            public string? UnitOf(int group, int category)
            {
                foreach (var kv in Tree.UnitCats)
                    if (!kv.Key.StartsWith("cv:", StringComparison.Ordinal) && kv.Value.Any(c => c.Group == group && c.Id == category))
                        return kv.Key;
                return null;
            }

            public string OwnerOf(int group)
            {
                return Auto.PairOfGroup.TryGetValue(group, out var p) ? p.Id : "g:" + group.ToString(CultureInfo.InvariantCulture);
            }

            public IEnumerable<(int Group, CatCategory Cat)> BucketCats(IEnumerable<int> groups, string bucket)
            {
                foreach (int g in groups)
                {
                    var sibs = S.CategoriesOf(g).Select(c => (c.Id, c.Name)).ToList();
                    foreach (var c in S.CategoriesOf(g))
                        if (LegacyKeys.BucketKey(c.Id, c.Name, sibs) == bucket) yield return (g, c);
                }
            }
        }

        private static bool ParseSource(string? src, out int group, out int category)
        {
            group = category = -1;
            if (src == null) return false;
            var p = src.Split('/');
            return p.Length == 3
                   && int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out group)
                   && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out category);
        }

        // ------------------------------------------------------------------ tree merges

        private static void ImportMerges(Ctx x, List<object?> merges)
        {
            foreach (var m in merges.Select(MiniJson.Obj))
            {
                if (m == null) continue;
                string name = (MiniJson.GetString(m, "name") ?? "").Trim();
                string id = MiniJson.GetString(m, "id") ?? "";
                int kind = (int)MiniJson.GetNum(m, "kind", -1);
                var sources = MiniJson.GetList(m, "sources").OfType<string>().ToList();
                if (name.Length == 0) { x.Notes.Add("v1 merge without a name skipped."); continue; }
                if (kind == 1) ImportGroupMerge(x, id, name, sources, MiniJson.Obj(m.TryGetValue("subcategoryBucketAliases", out var al) ? al : null));
                else if (kind == 0) ImportCategoryMerge(x, name, sources);
                else x.Notes.Add("v1 merge '" + name + "' has an unknown kind; skipped.");
            }
        }

        private static void ImportGroupMerge(Ctx x, string mergeId, string name, List<string> sources, Dictionary<string, object?>? aliases)
        {
            var groups = new List<int>();
            foreach (var src in sources)
                if (ParseSource(src, out int g, out _) && !groups.Contains(g)) groups.Add(g); // missing groups stay in the union
            if (mergeId.Length > 0) x.MergeGroups[mergeId] = groups;
            if (groups.Count == 0) { x.Notes.Add("v1 merge '" + name + "': none of its groups is installed."); return; }
            // a pair counts only when both of its groups are in the merge
            var owners = new List<string>();
            foreach (int g in groups)
            {
                string o = x.OwnerOf(g);
                if (o.StartsWith("ap:", StringComparison.Ordinal))
                {
                    var p = x.Auto.PairOfGroup[g];
                    if (!groups.Contains(p.Female) || !groups.Contains(p.Male)) o = "g:" + g.ToString(CultureInfo.InvariantCulture);
                }
                if (!owners.Contains(o)) owners.Add(o);
            }
            string target;
            if (owners.Count == 1)
            {
                target = owners[0];
                if (x.Tree.Find(target)?.Name != name) x.D.Rename(target, name);
            }
            else target = x.D.UniteGroups(name, owners);
            x.Invalidate();
            if (aliases == null) return;
            foreach (var kv in aliases)
            {
                if (!(kv.Value is string to)) continue;
                var fromCats = x.BucketCats(groups, kv.Key).ToList();
                var toCats = x.BucketCats(groups, to).ToList();
                if (fromCats.Count == 0 || toCats.Count == 0) { x.Notes.Add("v1 alias '" + kv.Key + "' in '" + name + "' does not match any installed category."); continue; }
                var units = toCats.Concat(fromCats).Select(c => x.UnitOf(c.Group, c.Cat.Id)).Where(u => u != null).Select(u => u!).Distinct().ToList();
                if (units.Count < 2) continue;
                string unionName = x.Tree.Find(units[0])?.Name ?? NameHints.StripGender(toCats[0].Cat.Name);
                x.D.UniteCategories(unionName, units);
                x.Invalidate();
            }
        }

        private static void ImportCategoryMerge(Ctx x, string name, List<string> sources)
        {
            var units = new List<string>();
            foreach (var src in sources)
            {
                if (!ParseSource(src, out int g, out int c)) continue;
                var cats = c < 0 ? x.S.CategoriesOf(g).ToList() : (x.S.CategoryById(g, c) is CatCategory cc ? new List<CatCategory> { cc } : new List<CatCategory>());
                foreach (var cat in cats)
                {
                    string? u = x.UnitOf(cat.Group, cat.Id);
                    if (u != null && !units.Contains(u)) units.Add(u);
                }
            }
            if (units.Count == 0) { x.Notes.Add("v1 merge '" + name + "': none of its categories is installed."); return; }
            if (units.Count == 1)
            {
                // the automatic order already holds them together: keep v1's name
                var node = x.Tree.Find(units[0]);
                if (node == null || node.Name != name) x.D.Rename(units[0], name);
            }
            else x.D.UniteCategories(name, units);
            x.Invalidate();
        }

        // ------------------------------------------------------------------ names

        private static void ImportNames(Ctx x, List<object?> names)
        {
            int unknown = 0;
            foreach (var o in names.Select(MiniJson.Obj))
            {
                string key = MiniJson.GetString(o, "key") ?? "";
                string name = (MiniJson.GetString(o, "name") ?? "").Trim();
                if (key.Length == 0 || name.Length == 0) { unknown++; continue; }
                if (key.StartsWith("category:", StringComparison.Ordinal))
                {
                    var p = key.Substring(9).Split('.');
                    if (p.Length != 2 || !int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int g)
                        || !int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int c)) { unknown++; continue; }
                    string? u = x.UnitOf(g, c);
                    if (u == null) { unknown++; continue; }
                    if (!x.D.Renames.ContainsKey(u)) x.D.Renames[u] = name;
                }
                else if (key.StartsWith("group:", StringComparison.Ordinal))
                {
                    if (!int.TryParse(key.Substring(6), NumberStyles.Integer, CultureInfo.InvariantCulture, out int g)) { unknown++; continue; }
                    if (x.Auto.PairOfGroup.TryGetValue(g, out var pair))
                    {
                        if (pair.Female == g && !x.D.Renames.ContainsKey(pair.Id)) x.D.Renames[pair.Id] = NameHints.StripGender(name);
                    }
                    else if (!x.D.Renames.ContainsKey("g:" + g)) x.D.Renames["g:" + g] = name;
                }
                else if (key.StartsWith("node:mgc:", StringComparison.Ordinal))
                {
                    string rest = key.Substring(9);
                    int colon = rest.IndexOf(':');
                    if (colon <= 0 || !x.MergeGroups.TryGetValue(rest.Substring(0, colon), out var groups)) { unknown++; continue; }
                    var units = x.BucketCats(groups, rest.Substring(colon + 1)).Select(c => x.UnitOf(c.Group, c.Cat.Id)).Where(u => u != null).Distinct().ToList();
                    if (units.Count == 0) { unknown++; continue; }
                    foreach (var u in units) if (!x.D.Renames.ContainsKey(u!)) x.D.Renames[u!] = name;
                }
                else if (key.StartsWith("anim:", StringComparison.Ordinal) && AnimRef.TryParse(key.Substring(5), out var r))
                    x.D.Renames[r.Key] = name;
                else unknown++;
            }
            if (unknown > 0) x.Notes.Add(unknown + " v1 names refer to things that are not installed or not known; skipped.");
            x.Invalidate();
        }

        // ------------------------------------------------------------------ cards

        private static void ImportCards(Ctx x, List<object?> groups)
        {
            int skipped = 0, confirmed = 0, own = 0;
            var ownRefs = new HashSet<AnimRef>();
            foreach (var o in groups.Select(MiniJson.Obj))
            {
                if (o == null) { skipped++; continue; }
                var members = new List<CardMember>();
                var seen = new HashSet<AnimRef>();
                foreach (var m in MiniJson.GetList(o, "members").Select(MiniJson.Obj))
                {
                    if (!AnimRef.TryParse(MiniJson.GetString(m, "ref"), out var r) || !seen.Add(r)) continue; // missing mods stay in the card
                    members.Add(new CardMember
                    {
                        Ref = r,
                        Gender = (Gender)Clamp((int)MiniJson.GetNum(m, "gender"), 0, 2),
                        Ordinal = Clamp((int)MiniJson.GetNum(m, "ord"), 0, 9),
                        Phase = (Phase)Clamp((int)MiniJson.GetNum(m, "phase"), 0, 3)
                    });
                }
                if (members.Count < 2) { skipped++; continue; }
                if (x.Auto.CardOf.TryGetValue(members[0].Ref, out var ac) && Same(ac, members))
                {
                    x.D.Confirmed.Add(ac.Id);
                    confirmed++;
                    continue;
                }
                if (members.Any(m => ownRefs.Contains(m.Ref))) { skipped++; continue; } // v1 never had overlapping cards; a broken file might
                string id = MiniJson.GetString(o, "id") ?? "";
                var card = new CardData { Id = "u:" + (id.Length > 0 ? id : Guid.NewGuid().ToString("N").Substring(0, 10)), Name = (MiniJson.GetString(o, "name") ?? "").Trim() };
                card.Members.AddRange(members);
                foreach (var m in members) ownRefs.Add(m.Ref);
                x.D.Cards.Add(card);
                own++;
            }
            x.Notes.Add("v1 cards: " + confirmed + " match the automatic ones, " + own + " kept as your own" + (skipped > 0 ? ", " + skipped + " skipped (missing animations)" : "") + ".");
        }

        private static bool Same(CardData auto, List<CardMember> members)
        {
            if (auto.Members.Count != members.Count) return false;
            foreach (var m in members)
            {
                var a = auto.Members.FirstOrDefault(z => z.Ref == m.Ref);
                if (a == null || a.Gender != m.Gender || a.Ordinal != m.Ordinal || a.Phase != m.Phase) return false;
            }
            return true;
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
