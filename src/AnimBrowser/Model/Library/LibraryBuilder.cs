using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    /// <summary>The built library: tree, effective cards and gallery entries. Immutable once built; rebuilt after every edit.</summary>
    public sealed class LibraryTree
    {
        public readonly LibraryNode Root = new LibraryNode { Id = "root", Name = "Library", Kind = NodeKind.Root };
        public readonly Dictionary<string, LibraryNode> ById = new Dictionary<string, LibraryNode>(StringComparer.Ordinal);
        /// <summary>Cards in effect: the user's own first, then automatic ones not rejected and not overlapping them.</summary>
        public readonly List<CardData> Cards = new List<CardData>();
        public readonly Dictionary<AnimRef, CardData> CardOf = new Dictionary<AnimRef, CardData>();
        public readonly HashSet<string> UserCardIds = new HashSet<string>(StringComparer.Ordinal);
        internal readonly Dictionary<long, LibraryNode> NodeOfCat = new Dictionary<long, LibraryNode>();
        /// <summary>Unit id (c:, pc:, as:, cv:) → its raw categories; also ids that are no longer a node of their own.</summary>
        public readonly Dictionary<string, List<CatCategory>> UnitCats = new Dictionary<string, List<CatCategory>>(StringComparer.Ordinal);
        internal CatalogSnapshot Snapshot = null!;
        internal LibraryData Data = null!;
        internal Func<string, string> DisplayName = s => s;

        public LibraryNode NodeOfCategory(int group, int category) =>
            NodeOfCat.TryGetValue(CatalogSnapshot.CatKey(group, category), out var n) ? n : null!;

        public LibraryNode? Find(string id) => ById.TryGetValue(id, out var n) ? n : null;

        public bool IsUserCard(CardData c) => UserCardIds.Contains(c.Id);

        /// <summary>Gallery entries of a node: its own animations and those of everything below it, cards once
        /// (at their first member), in the chosen order. <paramref name="recent"/> = last-used stamp, higher = newer.</summary>
        public List<Entry> EntriesOf(LibraryNode? node, SortMode mode, Func<AnimRef, long>? recent)
        {
            var list = new List<Entry>();
            if (node == null) return list;
            var seenCards = new HashSet<CardData>();
            int key = 0;
            foreach (var cat in CatsBelow(node))
                foreach (var a in Sorting.ModOrder(Snapshot.AnimsOf(cat.Group, cat.Id)))
                {
                    key++;
                    if (Data.HideNonStudio && !a.StudioListed) continue;
                    if (CardOf.TryGetValue(a.Ref, out var card))
                    {
                        if (seenCards.Add(card)) list.Add(new Entry(card, null, key));
                    }
                    else list.Add(new Entry(null, a.Ref, key));
                }
            return Sorting.Sort(list, mode, e => EntryName(e), recent);
        }

        /// <summary>The raw categories of a node and all its descendants, in tree order.</summary>
        public IEnumerable<CatCategory> CatsBelow(LibraryNode node)
        {
            foreach (var c in node.Cats) yield return c;
            foreach (var ch in node.Children)
                foreach (var c in CatsBelow(ch)) yield return c;
        }

        public string EntryName(Entry e)
        {
            if (e.Card != null)
                return Data.Renames.TryGetValue(e.Card.Id, out var r) ? r : DisplayName(e.Card.Name);
            return AnimName(e.Single!.Value);
        }

        public string AnimName(AnimRef r)
        {
            if (Data.Renames.TryGetValue(r.Key, out var n)) return n;
            var a = Snapshot.Find(r);
            return a == null ? r.Key : DisplayName(a.Name);
        }
    }

    /// <summary>Builds the library tree from catalog + automatic layout + the user's layer (spec §6). Guarantees that
    /// every raw category of the catalog appears in exactly one node, whatever the user data says.</summary>
    public static class LibraryBuilder
    {
        private sealed class Unit
        {
            public string Id = "";
            public string Name = "";
            public bool IsAuto;
            public string Owner = "";
            public readonly List<CatCategory> Cats = new List<CatCategory>();
            public int SortGroup, SortCat;
        }

        private sealed class Owner
        {
            public string Id = "";
            public string Name = "";
            public bool IsAuto;
            public int Sort;
            public readonly List<int> Groups = new List<int>();
        }

        public static LibraryTree Build(CatalogSnapshot s, AutoLayout auto, LibraryData d, Func<string, string> displayName)
        {
            var t = new LibraryTree { Snapshot = s, Data = d, DisplayName = displayName };
            t.ById[t.Root.Id] = t.Root;

            // ---- group level owners: pairs (not rejected) and single groups
            var owners = new Dictionary<string, Owner>(StringComparer.Ordinal);
            var ownerOfGroup = new Dictionary<int, Owner>();
            foreach (var p in auto.Pairs)
            {
                if (d.Rejected.Contains(p.Id) || s.GroupById(p.Female) == null || s.GroupById(p.Male) == null) continue;
                var o = new Owner { Id = p.Id, Name = p.Name, IsAuto = true, Sort = Math.Min(GOrder(s, p.Female), GOrder(s, p.Male)) };
                o.Groups.Add(p.Female);
                o.Groups.Add(p.Male);
                owners[o.Id] = o;
                ownerOfGroup[p.Female] = o;
                ownerOfGroup[p.Male] = o;
            }
            foreach (var g in s.Groups)
            {
                if (ownerOfGroup.ContainsKey(g.Id)) continue;
                var o = new Owner { Id = "g:" + g.Id, Name = g.Name, Sort = g.Order };
                o.Groups.Add(g.Id);
                owners[o.Id] = o;
                ownerOfGroup[g.Id] = o;
            }

            // ---- category level units: role sets, pair categories, single categories
            var units = new Dictionary<string, Unit>(StringComparer.Ordinal);
            var unitOfCat = new Dictionary<long, Unit>();
            void AddUnit(Unit u)
            {
                units[u.Id] = u;
                foreach (var c in u.Cats) unitOfCat[CatalogSnapshot.CatKey(c.Group, c.Id)] = u;
                var first = u.Cats[0];
                u.SortGroup = GOrder(s, first.Group);
                u.SortCat = first.Order;
            }
            foreach (var set in auto.CategorySets)
            {
                if (d.Rejected.Contains(set.Id)) continue;
                var cats = set.Roles.Select(r => s.CategoryById(set.Group, r.Category)).Where(c => c != null).Select(c => c!).ToList();
                if (cats.Count < 2 || cats.Any(c => unitOfCat.ContainsKey(CatalogSnapshot.CatKey(c.Group, c.Id)))) continue;
                var u = new Unit { Id = set.Id, Name = set.Name, IsAuto = true, Owner = ownerOfGroup[set.Group].Id };
                u.Cats.AddRange(cats.OrderBy(c => c.Order));
                AddUnit(u);
            }
            foreach (var o in owners.Values.Where(o => o.IsAuto))
            {
                int f = o.Groups[0], m = o.Groups[1];
                foreach (var fc in s.CategoriesOf(f))
                {
                    var mc = s.CategoryById(m, fc.Id);
                    if (mc == null || unitOfCat.ContainsKey(CatalogSnapshot.CatKey(f, fc.Id)) || unitOfCat.ContainsKey(CatalogSnapshot.CatKey(m, fc.Id))) continue;
                    var u = new Unit { Id = "pc:" + f + "+" + m + ":" + fc.Id, Name = fc.Name, IsAuto = true, Owner = o.Id };
                    u.Cats.Add(fc);
                    u.Cats.Add(mc);
                    AddUnit(u);
                }
            }
            foreach (var c in s.Categories)
            {
                if (unitOfCat.ContainsKey(CatalogSnapshot.CatKey(c.Group, c.Id))) continue;
                var u = new Unit { Id = "c:" + c.Group + ":" + c.Id, Name = c.Name, Owner = ownerOfGroup.TryGetValue(c.Group, out var o) ? o.Id : "g:" + c.Group };
                u.Cats.Add(c);
                if (!owners.ContainsKey(u.Owner))
                {
                    // a category whose group is missing from the group list: give it an owner of its own
                    var no = new Owner { Id = u.Owner, Name = "Group " + c.Group, Sort = int.MaxValue - 1 };
                    no.Groups.Add(c.Group);
                    owners[no.Id] = no;
                    ownerOfGroup[c.Group] = no;
                }
                AddUnit(u);
            }
            foreach (var u in units.Values) t.UnitCats[u.Id] = u.Cats;

            // ---- the user's group unions: owners → union owner
            var ownerRedirect = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var gu in d.GroupUnions)
            {
                var members = new List<Owner>();
                foreach (var src in gu.Sources)
                {
                    Owner? o = owners.TryGetValue(src, out var x) ? x : null;
                    if (o == null && src.StartsWith("g:", StringComparison.Ordinal) && int.TryParse(src.Substring(2), out int gid))
                        o = ownerOfGroup.TryGetValue(gid, out var y) ? y : null;
                    if (o != null && !ownerRedirect.ContainsKey(o.Id) && !members.Contains(o)) members.Add(o);
                }
                if (members.Count == 0) continue;
                var uo = new Owner { Id = gu.Id, Name = gu.Name, Sort = members.Min(m => m.Sort) };
                foreach (var m in members) { uo.Groups.AddRange(m.Groups); ownerRedirect[m.Id] = uo.Id; }
                owners[uo.Id] = uo;
            }
            foreach (var u in units.Values)
                if (ownerRedirect.TryGetValue(u.Owner, out var to)) u.Owner = to;
            foreach (var from in ownerRedirect.Keys) owners.Remove(from);

            // ---- the user's category unions: units → union unit
            var unitRedirect = new Dictionary<string, string>(StringComparer.Ordinal);
            var unionUnits = new List<Unit>();
            foreach (var cu in d.CategoryUnions)
            {
                var members = cu.Sources.Where(id => units.ContainsKey(id) && !unitRedirect.ContainsKey(id)).Select(id => units[id]).ToList();
                if (members.Count == 0) continue;
                var u = new Unit { Id = cu.Id, Name = cu.Name, Owner = members[0].Owner, SortGroup = members[0].SortGroup, SortCat = members[0].SortCat };
                foreach (var m in members) { u.Cats.AddRange(m.Cats); unitRedirect[m.Id] = u.Id; }
                unionUnits.Add(u);
                t.UnitCats[u.Id] = u.Cats;
            }
            foreach (var from in unitRedirect.Keys) units.Remove(from);
            foreach (var u in unionUnits) units[u.Id] = u;

            // ---- where the user moved things
            var placedIn = new Dictionary<string, string>(StringComparer.Ordinal); // content id → folder id
            var folders = d.Folders.Where(f => !string.IsNullOrEmpty(f.Id)).GroupBy(f => f.Id).Select(g => g.First()).ToList();
            foreach (var f in folders)
                foreach (var c in f.Contents)
                    if (!placedIn.ContainsKey(c) && (units.ContainsKey(c) || owners.ContainsKey(c))) placedIn[c] = f.Id;

            // ---- group level nodes
            var ownerNodes = new Dictionary<string, LibraryNode>(StringComparer.Ordinal);
            foreach (var o in owners.Values)
            {
                var n = new LibraryNode { Id = o.Id, Name = Name(d, displayName, o.Id, o.Name, !o.Id.StartsWith("gv:", StringComparison.Ordinal)), Kind = NodeKind.Group, IsAuto = o.IsAuto };
                ownerNodes[o.Id] = n;
            }
            var unitNodes = new List<(Unit U, LibraryNode N)>();
            foreach (var u in units.Values.OrderBy(u => u.SortGroup).ThenBy(u => u.SortCat).ThenBy(u => u.Id, StringComparer.Ordinal))
            {
                var n = new LibraryNode { Id = u.Id, Name = Name(d, displayName, u.Id, u.Name, !u.Id.StartsWith("cv:", StringComparison.Ordinal)), Kind = NodeKind.Category, IsAuto = u.IsAuto };
                n.Cats.AddRange(u.Cats);
                n.Units.Add(u.Id);
                unitNodes.Add((u, n));
            }
            // categories in their owner, same names merged (not the user's unions, nor renamed ones)
            var byOwner = new Dictionary<string, List<LibraryNode>>(StringComparer.Ordinal);
            var looseUnits = new List<LibraryNode>();
            foreach (var (u, n) in unitNodes)
            {
                if (placedIn.ContainsKey(u.Id)) { looseUnits.Add(n); continue; }
                if (!byOwner.TryGetValue(u.Owner, out var l)) byOwner[u.Owner] = l = new List<LibraryNode>();
                l.Add(n);
            }
            foreach (var kv in byOwner)
            {
                if (!ownerNodes.TryGetValue(kv.Key, out var on)) continue;
                var mergedByName = new Dictionary<string, LibraryNode>(StringComparer.Ordinal);
                foreach (var n in kv.Value)
                {
                    // a renamed category merges with others of the same new name (v1 node names rename every
                    // category of the node); the user's unions never merge
                    bool mergeable = !n.Id.StartsWith("cv:", StringComparison.Ordinal) && !d.Rejected.Contains(LibraryData.NoNameMergeId(n.Id));
                    string key = (d.Renames.TryGetValue(n.Id, out var rn) ? "=" + rn : units[n.Id].Name ?? "").Trim().ToLowerInvariant();
                    if (mergeable && key.Length > 0 && mergedByName.TryGetValue(key, out var target))
                    {
                        target.Cats.AddRange(n.Cats);
                        target.Units.Add(n.Id);
                        continue;
                    }
                    if (mergeable && key.Length > 0) mergedByName[key] = n;
                    Attach(on, n);
                }
            }

            // ---- folders
            var folderNodes = new Dictionary<string, LibraryNode>(StringComparer.Ordinal);
            foreach (var f in folders)
                folderNodes[f.Id] = new LibraryNode { Id = f.Id, Name = d.Renames.TryGetValue(f.Id, out var rn) ? rn : f.Name, Kind = NodeKind.Folder };
            var folderParent = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var f in folders)
            {
                string? p = f.ParentId != null && folderNodes.ContainsKey(f.ParentId) ? f.ParentId : null;
                folderParent[f.Id] = p;
            }
            // cut parent chains that loop (malformed file): the folder that closes the loop goes to the top
            foreach (var f in folders)
            {
                var seen = new HashSet<string> { f.Id };
                for (var p = folderParent[f.Id]; p != null; p = folderParent[p])
                    if (!seen.Add(p)) { folderParent[f.Id] = null; break; }
            }
            foreach (var f in folders.OrderBy(f => f.Order))
            {
                var parent = folderParent[f.Id] is string pid ? folderNodes[pid] : t.Root;
                Attach(parent, folderNodes[f.Id]);
            }
            // folder contents in the order the user put them
            var looseById = looseUnits.ToDictionary(n => n.Id, StringComparer.Ordinal);
            foreach (var f in folders)
                foreach (var c in f.Contents)
                {
                    if (!placedIn.TryGetValue(c, out var fid) || fid != f.Id) continue;
                    if (looseById.TryGetValue(c, out var un)) Attach(folderNodes[f.Id], un);
                    else if (ownerNodes.TryGetValue(c, out var on)) Attach(folderNodes[f.Id], on);
                }

            // ---- top level: owners not moved, in catalog order
            foreach (var o in owners.Values.OrderBy(o => o.Sort).ThenBy(o => o.Id, StringComparer.Ordinal))
            {
                var n = ownerNodes[o.Id];
                if (n.Parent == null) Attach(t.Root, n);
            }

            // ---- collapse group nodes with a single category; drop empty group nodes
            foreach (var n in ownerNodes.Values)
            {
                if (n.Children.Count == 1 && n.Cats.Count == 0)
                {
                    var only = n.Children[0];
                    n.Cats.AddRange(only.Cats);
                    n.Units.AddRange(only.Units);
                    n.Children.Clear();
                }
                if (n.Children.Count == 0 && n.Cats.Count == 0) n.Parent?.Children.Remove(n);
            }

            // ---- the user's order of siblings
            ApplyOrder(t.Root, d);

            // ---- index
            Index(t, t.Root);

            // ---- cards: own first, then automatic ones
            BuildCards(t, s, auto, d);
            return t;
        }

        /// <summary>Studio's own order (spec §6.1 "Original"): every group with its categories, nothing merged. Cards,
        /// names and the user data are those of <paramref name="library"/>, so a card looks the same in both views.</summary>
        public static LibraryTree BuildOriginal(CatalogSnapshot s, LibraryTree library, Func<string, string> displayName)
        {
            var t = new LibraryTree { Snapshot = s, Data = library.Data, DisplayName = displayName };
            t.ById[t.Root.Id] = t.Root;
            foreach (var g in s.Groups.OrderBy(g => g.Order))
            {
                var gn = new LibraryNode { Id = "og:" + g.Id, Name = displayName(g.Name), Kind = NodeKind.Group };
                Attach(t.Root, gn);
                foreach (var c in s.CategoriesOf(g.Id))
                {
                    var cn = new LibraryNode { Id = "oc:" + g.Id + ":" + c.Id, Name = displayName(c.Name), Kind = NodeKind.Category };
                    cn.Cats.Add(c);
                    Attach(gn, cn);
                }
            }
            Index(t, t.Root);
            t.Cards.AddRange(library.Cards);
            foreach (var kv in library.CardOf) t.CardOf[kv.Key] = kv.Value;
            t.UserCardIds.UnionWith(library.UserCardIds);
            return t;
        }

        private static int GOrder(CatalogSnapshot s, int group) => s.GroupById(group)?.Order ?? int.MaxValue - 1;

        private static string Name(LibraryData d, Func<string, string> display, string id, string raw, bool translate)
        {
            if (d.Renames.TryGetValue(id, out var r)) return r;
            return translate ? display(raw) : raw;
        }

        private static void Attach(LibraryNode parent, LibraryNode child)
        {
            child.Parent?.Children.Remove(child);
            child.Parent = parent;
            parent.Children.Add(child);
        }

        private static void ApplyOrder(LibraryNode n, LibraryData d)
        {
            if (n.Children.Count > 1 && d.NodeOrder.Count > 0)
            {
                var indexed = n.Children.Select((c, i) => (c, k: d.NodeOrder.TryGetValue(c.Id, out var o) ? o : 100000 + i)).ToList();
                // folders keep going first unless the user placed something before them
                var sorted = indexed.OrderBy(x => x.k).Select(x => x.c).ToList();
                n.Children.Clear();
                n.Children.AddRange(sorted);
            }
            foreach (var c in n.Children) ApplyOrder(c, d);
        }

        private static void Index(LibraryTree t, LibraryNode n)
        {
            t.ById[n.Id] = n;
            foreach (var u in n.Units) if (!t.ById.ContainsKey(u)) t.ById[u] = n;
            foreach (var c in n.Cats) t.NodeOfCat[CatalogSnapshot.CatKey(c.Group, c.Id)] = n;
            foreach (var c in n.Children) Index(t, c);
        }

        private static void BuildCards(LibraryTree t, CatalogSnapshot s, AutoLayout auto, LibraryData d)
        {
            var taken = new HashSet<AnimRef>();
            foreach (var c in d.Cards)
            {
                var present = c.Members.Where(m => s.Find(m.Ref) != null && !taken.Contains(m.Ref)).ToList();
                if (present.Count < 1) continue;
                var eff = new CardData { Id = c.Id, Name = c.Name };
                foreach (var m in present) { eff.Members.Add(m.Clone()); taken.Add(m.Ref); }
                t.Cards.Add(eff);
                t.UserCardIds.Add(eff.Id);
            }
            // links the user rejected: a rejected pair or role set takes its cards along
            var rejectedPairs = auto.Pairs.Where(p => d.Rejected.Contains(p.Id)).ToList();
            var rejectedSets = auto.CategorySets.Where(x => d.Rejected.Contains(x.Id)).ToList();
            foreach (var c in auto.Cards)
            {
                if (d.Rejected.Contains(c.Id)) continue;
                if (c.Members.Any(m => taken.Contains(m.Ref))) continue;
                if (rejectedPairs.Any(p => c.Members.Any(m => m.Ref.Group == p.Female) && c.Members.Any(m => m.Ref.Group == p.Male))) continue;
                if (rejectedSets.Any(x => c.Members.Where(m => m.Ref.Group == x.Group && x.Roles.Any(r => r.Category == m.Ref.Category))
                                                    .Select(m => m.Ref.Category).Distinct().Count() > 1)) continue;
                var present = c.Members.Where(m => s.Find(m.Ref) != null).ToList();
                if (present.Count < 2) continue;
                CardData eff = c;
                if (present.Count != c.Members.Count)
                {
                    eff = new CardData { Id = c.Id, Name = c.Name };
                    foreach (var m in present) eff.Members.Add(m.Clone());
                }
                foreach (var m in eff.Members) taken.Add(m.Ref);
                t.Cards.Add(eff);
            }
            foreach (var c in t.Cards)
                foreach (var m in c.Members)
                    t.CardOf[m.Ref] = c;
        }
    }
}
