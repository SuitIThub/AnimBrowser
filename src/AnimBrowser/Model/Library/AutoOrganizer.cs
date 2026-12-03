using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    public sealed class AutoOptions
    {
        /// <summary>Share of (category, number) keys two groups must have in common to be a female/male pair.</summary>
        public double PairOverlap = 0.8;
        /// <summary>Share of equally named animations at the common keys (guards against unrelated groups).</summary>
        public double NameMatch = 0.6;
    }

    /// <summary>Two groups Studio keeps apart by gender (e.g. "Female Caress" / "Male Caress").</summary>
    public sealed class AutoGroupPair
    {
        public string Id = "";
        public int Female, Male;
        public string Name = "";
        public double Overlap;
    }

    public sealed class RoleSlot
    {
        public int Category;
        public Gender Gender;
        public int Ordinal;
    }

    /// <summary>Categories of one group that hold the roles of one animation set ("Female A: X", "Female B: X", "Male: X").</summary>
    public sealed class AutoCategorySet
    {
        public string Id = "";
        public int Group;
        public string Name = "";
        public readonly List<RoleSlot> Roles = new List<RoleSlot>();
    }

    public sealed class AutoLayout
    {
        public readonly List<AutoGroupPair> Pairs = new List<AutoGroupPair>();
        public readonly List<AutoCategorySet> CategorySets = new List<AutoCategorySet>();
        public readonly List<CardData> Cards = new List<CardData>();
        public readonly Dictionary<AnimRef, CardData> CardOf = new Dictionary<AnimRef, CardData>();
        public readonly Dictionary<int, AutoGroupPair> PairOfGroup = new Dictionary<int, AutoGroupPair>();
        public readonly Dictionary<long, AutoCategorySet> SetOfCategory = new Dictionary<long, AutoCategorySet>();

        public void Index()
        {
            CardOf.Clear();
            PairOfGroup.Clear();
            SetOfCategory.Clear();
            foreach (var c in Cards)
                foreach (var m in c.Members)
                    CardOf[m.Ref] = c;
            foreach (var p in Pairs)
            {
                PairOfGroup[p.Female] = p;
                PairOfGroup[p.Male] = p;
            }
            foreach (var s in CategorySets)
                foreach (var r in s.Roles)
                    SetOfCategory[CatalogSnapshot.CatKey(s.Group, r.Category)] = s;
        }
    }

    /// <summary>The automatic basic order of the library (spec §6.2), computed without any user input:
    /// 1. female/male group pairs, 2. role splits inside a group, cards across the roles, 3. gender-labelled
    /// animations inside one category, 4. phase sequences (in/loop/out). Pure function of the snapshot.</summary>
    public static class AutoOrganizer
    {
        public static AutoLayout Run(CatalogSnapshot s, AutoOptions? o = null)
        {
            o ??= new AutoOptions();
            var layout = new AutoLayout();
            var used = new HashSet<AnimRef>();
            FindPairs(s, o, layout);
            foreach (var p in layout.Pairs) PairCards(s, p, layout, used);
            FindRoleSets(s, o, layout, used);
            foreach (var set in layout.CategorySets) SetCards(s, set, layout, used);
            CategoryCards(s, layout, used);
            MergePhases(s, layout);
            layout.Index();
            return layout;
        }

        // ------------------------------------------------------------------ 1. group pairs

        private static void FindPairs(CatalogSnapshot s, AutoOptions o, AutoLayout layout)
        {
            var keys = new Dictionary<int, HashSet<long>>();
            var byKey = new Dictionary<long, List<int>>();
            foreach (var a in s.Anims)
            {
                long k = ((long)a.Ref.Category << 32) | (uint)a.Ref.No;
                if (!keys.TryGetValue(a.Ref.Group, out var set)) keys[a.Ref.Group] = set = new HashSet<long>();
                if (!set.Add(k)) continue;
                if (!byKey.TryGetValue(k, out var gl)) byKey[k] = gl = new List<int>();
                gl.Add(a.Ref.Group);
            }
            var shared = new Dictionary<long, int>();
            foreach (var gl in byKey.Values)
                for (int i = 0; i < gl.Count; i++)
                    for (int j = i + 1; j < gl.Count; j++)
                    {
                        int a = Math.Min(gl[i], gl[j]), b = Math.Max(gl[i], gl[j]);
                        long pk = ((long)a << 32) | (uint)b;
                        shared.TryGetValue(pk, out int n);
                        shared[pk] = n + 1;
                    }
            var cands = new List<AutoGroupPair>();
            foreach (var kv in shared)
            {
                int g1 = (int)(kv.Key >> 32), g2 = (int)(kv.Key & 0xFFFFFFFF);
                int min = Math.Min(keys[g1].Count, keys[g2].Count);
                if (min < 2) continue;
                double overlap = kv.Value / (double)min;
                if (overlap < o.PairOverlap) continue;
                if (NameAgreement(s, g1, g2, keys[g1], keys[g2]) < o.NameMatch) continue;
                Gender a = GroupGender(s, g1), b = GroupGender(s, g2);
                int female, male;
                if (a == Gender.Female && b != Gender.Female) { female = g1; male = g2; }
                else if (b == Gender.Female && a != Gender.Female) { female = g2; male = g1; }
                else if (a == Gender.Male && b == Gender.Unknown) { female = g2; male = g1; }
                else if (b == Gender.Male && a == Gender.Unknown) { female = g1; male = g2; }
                else continue; // same gender on both sides, or no marker anywhere: not a pair we can label
                string name = NameHints.StripGender(s.GroupById(female)?.Name);
                cands.Add(new AutoGroupPair { Female = female, Male = male, Overlap = overlap, Name = name, Id = "ap:" + female + "+" + male });
            }
            var taken = new HashSet<int>();
            foreach (var c in cands.OrderByDescending(c => c.Overlap).ThenBy(c => c.Female))
            {
                if (taken.Contains(c.Female) || taken.Contains(c.Male)) continue;
                taken.Add(c.Female);
                taken.Add(c.Male);
                layout.Pairs.Add(c);
            }
            layout.Pairs.Sort((x, y) => Order(s, x.Female).CompareTo(Order(s, y.Female)));
        }

        private static int Order(CatalogSnapshot s, int group) => s.GroupById(group)?.Order ?? int.MaxValue;

        private static double NameAgreement(CatalogSnapshot s, int g1, int g2, HashSet<long> k1, HashSet<long> k2)
        {
            int same = 0, total = 0;
            foreach (long k in k1)
            {
                if (!k2.Contains(k)) continue;
                var a = s.Find(new AnimRef(g1, (int)(k >> 32), (int)(k & 0xFFFFFFFF)));
                var b = s.Find(new AnimRef(g2, (int)(k >> 32), (int)(k & 0xFFFFFFFF)));
                if (a == null || b == null) continue;
                total++;
                if (string.Equals(a.Name.Trim(), b.Name.Trim(), StringComparison.OrdinalIgnoreCase)) same++;
            }
            return total == 0 ? 0 : same / (double)total;
        }

        /// <summary>Gender of a group: its name's marker, else the majority marker of its animation names.</summary>
        private static Gender GroupGender(CatalogSnapshot s, int group)
        {
            var g = NameHints.Gender(s.GroupById(group)?.Name);
            if (g != Gender.Unknown) return g;
            int f = 0, m = 0;
            foreach (var c in s.CategoriesOf(group))
                foreach (var a in s.AnimsOf(group, c.Id))
                {
                    var ag = NameHints.Gender(a.Name);
                    if (ag == Gender.Female) f++;
                    else if (ag == Gender.Male) m++;
                }
            if (f > m * 2 && f >= 3) return Gender.Female;
            if (m > f * 2 && m >= 3) return Gender.Male;
            return Gender.Unknown;
        }

        private static void PairCards(CatalogSnapshot s, AutoGroupPair p, AutoLayout layout, HashSet<AnimRef> used)
        {
            foreach (var c in s.CategoriesOf(p.Female))
                foreach (var a in s.AnimsOf(p.Female, c.Id))
                {
                    var mr = new AnimRef(p.Male, c.Id, a.Ref.No);
                    var ma = s.Find(mr);
                    if (ma == null || used.Contains(a.Ref) || used.Contains(mr)) continue;
                    AddCard(layout, used, a.Name, new CardMember { Ref = a.Ref, Gender = Gender.Female }, new CardMember { Ref = mr, Gender = Gender.Male });
                }
        }

        private static void AddCard(AutoLayout layout, HashSet<AnimRef> used, string name, params CardMember[] members)
        {
            var card = new CardData { Name = name };
            foreach (var m in members)
            {
                card.Members.Add(m);
                used.Add(m.Ref);
            }
            card.Id = CardData.AutoId(card.Members.Select(m => m.Ref));
            layout.Cards.Add(card);
        }

        // ------------------------------------------------------------------ 2. role splits inside one group

        private struct CatRole
        {
            public CatCategory Cat;
            public RoleLabel Label;
        }

        private static void FindRoleSets(CatalogSnapshot s, AutoOptions o, AutoLayout layout, HashSet<AnimRef> used)
        {
            foreach (var g in s.Groups)
            {
                var cats = s.CategoriesOf(g.Id).Where(c => !s.AnimsOf(g.Id, c.Id).Any(a => used.Contains(a.Ref))).ToList();
                if (cats.Count < 2) continue;
                var roles = cats.Select(c => new CatRole { Cat = c, Label = NameHints.Role(c.Name) }).ToList();
                var placed = new HashSet<int>();
                // stage A: same name once the gender label is gone ("Female A: X", "Male: X", "３Ｐ 女a")
                foreach (var grp in roles.Where(r => r.Label.HasGender && r.Label.Base.Length > 0).GroupBy(r => r.Label.Base))
                    TryMakeSet(s, layout, g.Id, grp.Select(r => (r.Cat, r.Label.Gender, r.Label.Ordinal)).ToList(), grp.First().Label.Display, placed, 0.5);
                // stage B: a trailing role letter ("W Cowgirl A/B" next to "Male: W Cowgirl", "Tribbing A/B")
                var rest = roles.Where(r => !placed.Contains(r.Cat.Id)).ToList();
                var byBase = new Dictionary<string, List<(CatCategory Cat, Gender G, int Ord, string Disp)>>();
                foreach (var r in rest)
                {
                    string b = r.Label.Base, disp = r.Label.Display;
                    int ord = r.Label.Ordinal;
                    int sp = b.LastIndexOf(' ');
                    if (sp > 0 && b.Length - sp == 2 && b[b.Length - 1] >= 'a' && b[b.Length - 1] <= 'd')
                    {
                        ord = b[b.Length - 1] - 'a';
                        b = b.Substring(0, sp);
                        disp = disp.Length > 2 ? disp.Substring(0, disp.Length - 2).TrimEnd() : disp;
                    }
                    if (b.Length == 0) continue;
                    if (!byBase.TryGetValue(b, out var l)) byBase[b] = l = new List<(CatCategory, Gender, int, string)>();
                    l.Add((r.Cat, r.Label.Gender, ord, disp));
                }
                foreach (var l in byBase.Values)
                {
                    if (l.Count < 2) continue;
                    var disp = l.OrderBy(x => x.Disp.Length).First().Disp;
                    TryMakeSet(s, layout, g.Id, l.Select(x => (x.Cat, x.G, x.Ord)).ToList(), disp, placed, 0.2);
                }
            }
        }

        private static void TryMakeSet(CatalogSnapshot s, AutoLayout layout, int group,
            List<(CatCategory Cat, Gender G, int Ord)> members, string name, HashSet<int> placed, double nameMatch)
        {
            if (members.Count < 2) return;
            if (members.Select(m => (m.G, m.Ord)).Distinct().Count() != members.Count) return; // two categories claim one role
            // the categories must hold the same animation list
            var first = s.AnimsOf(group, members[0].Cat.Id);
            foreach (var m in members.Skip(1))
            {
                var other = s.AnimsOf(group, m.Cat.Id);
                if (Math.Abs(other.Count - first.Count) > Math.Max(1, first.Count / 5)) return;
                if (SequenceAgreement(first, other) < nameMatch) return;
            }
            var set = new AutoCategorySet { Group = group, Name = name };
            foreach (var m in members.OrderBy(m => m.G == Gender.Male ? 1 : 0).ThenBy(m => m.Ord))
                set.Roles.Add(new RoleSlot { Category = m.Cat.Id, Gender = m.G, Ordinal = m.Ord });
            set.Id = "as:" + group + ":" + string.Join("+", set.Roles.Select(r => r.Category).OrderBy(c => c).Select(c => c.ToString()).ToArray());
            layout.CategorySets.Add(set);
            foreach (var m in members) placed.Add(m.Cat.Id);
        }

        private static double SequenceAgreement(IReadOnlyList<CatAnim> a, IReadOnlyList<CatAnim> b)
        {
            int n = Math.Min(a.Count, b.Count);
            if (n == 0) return 0;
            int same = 0;
            for (int i = 0; i < n; i++)
                if (string.Equals(a[i].Name.Trim(), b[i].Name.Trim(), StringComparison.OrdinalIgnoreCase)) same++;
            return same / (double)Math.Max(a.Count, b.Count);
        }

        private static void SetCards(CatalogSnapshot s, AutoCategorySet set, AutoLayout layout, HashSet<AnimRef> used)
        {
            var lists = set.Roles.Select(r => s.AnimsOf(set.Group, r.Category)).ToList();
            bool byNo = true;
            var nos0 = new HashSet<int>(lists[0].Select(a => a.Ref.No));
            foreach (var l in lists.Skip(1))
                if (!l.Any(a => nos0.Contains(a.Ref.No))) byNo = false;
            int count = lists.Max(l => l.Count);
            for (int i = 0; i < count; i++)
            {
                var members = new List<CardMember>();
                string name = "";
                for (int r = 0; r < set.Roles.Count; r++)
                {
                    CatAnim? a;
                    if (byNo)
                    {
                        if (i >= lists[0].Count) break;
                        a = s.Find(new AnimRef(set.Group, set.Roles[r].Category, lists[0][i].Ref.No));
                    }
                    else a = i < lists[r].Count ? lists[r][i] : null;
                    if (a == null || used.Contains(a.Ref)) continue;
                    if (name.Length == 0) name = a.Name;
                    members.Add(new CardMember { Ref = a.Ref, Gender = set.Roles[r].Gender, Ordinal = set.Roles[r].Ordinal });
                }
                if (members.Count >= 2) AddCard(layout, used, name, members.ToArray());
            }
        }

        // ------------------------------------------------------------------ 3. gender-labelled animations inside one category

        private static void CategoryCards(CatalogSnapshot s, AutoLayout layout, HashSet<AnimRef> used)
        {
            foreach (var c in s.Categories)
            {
                var free = s.AnimsOf(c.Group, c.Id).Where(a => !used.Contains(a.Ref)).ToList();
                if (free.Count < 2) continue;
                var groups = new Dictionary<string, List<(CatAnim A, RoleLabel L)>>();
                foreach (var a in free)
                {
                    var l = NameHints.Role(a.Name);
                    if (!l.HasGender || l.Base.Length == 0) continue;
                    if (!groups.TryGetValue(l.Base, out var list)) groups[l.Base] = list = new List<(CatAnim, RoleLabel)>();
                    list.Add((a, l));
                }
                foreach (var list in groups.Values)
                {
                    if (list.Count < 2) continue;
                    if (list.Select(x => (x.L.Gender, x.L.Ordinal)).Distinct().Count() != list.Count) continue;
                    if (list.Select(x => x.L.Gender).Distinct().Count() < 2) continue;
                    AddCard(layout, used, list[0].L.Display,
                        list.Select(x => new CardMember { Ref = x.A.Ref, Gender = x.L.Gender, Ordinal = x.L.Ordinal }).ToArray());
                }
            }
        }

        // ------------------------------------------------------------------ 4. phase sequences (X In / X Loop / X Out)

        private static void MergePhases(CatalogSnapshot s, AutoLayout layout)
        {
            // units = existing cards + single animations, per category; units whose names share a base and carry
            // different phases become one card
            var cardOf = new Dictionary<AnimRef, CardData>();
            foreach (var c in layout.Cards) foreach (var m in c.Members) cardOf[m.Ref] = c;
            var newCards = new List<CardData>();
            var removed = new HashSet<CardData>();
            foreach (var cat in s.Categories)
            {
                var units = new Dictionary<string, List<(Phase P, CardData? Card, CatAnim? Single)>>();
                foreach (var a in s.AnimsOf(cat.Group, cat.Id))
                {
                    cardOf.TryGetValue(a.Ref, out var card);
                    if (card != null && card.Members[0].Ref != a.Ref) continue; // a card counts once, at its first member
                    var ph = NameHints.Phase(card?.Name ?? a.Name, out string b);
                    if (ph == Phase.None || b.Length == 0) continue;
                    string key = b.ToLowerInvariant();
                    if (!units.TryGetValue(key, out var l)) units[key] = l = new List<(Phase, CardData?, CatAnim?)>();
                    l.Add((ph, card, card == null ? a : null));
                }
                foreach (var l in units.Values)
                {
                    if (l.Count < 2 || l.Select(u => u.P).Distinct().Count() != l.Count) continue;
                    // only merge like with like: all singles, or cards with the same role layout
                    if (l.Any(u => u.Card != null) && l.Any(u => u.Card == null)) continue;
                    var merged = new CardData();
                    NameHints.Phase(l[0].Card?.Name ?? l[0].Single!.Name, out string baseName);
                    merged.Name = baseName;
                    foreach (var u in l.OrderBy(u => u.P == Phase.In ? 0 : u.P == Phase.Loop ? 1 : 2))
                    {
                        if (u.Card != null)
                        {
                            removed.Add(u.Card);
                            foreach (var m in u.Card.Members) { var c = m.Clone(); c.Phase = u.P; merged.Members.Add(c); }
                        }
                        else merged.Members.Add(new CardMember { Ref = u.Single!.Ref, Gender = NameHints.Gender(u.Single.Name), Phase = u.P });
                    }
                    merged.Id = CardData.AutoId(merged.Members.Select(m => m.Ref));
                    newCards.Add(merged);
                }
            }
            if (newCards.Count == 0) return;
            layout.Cards.RemoveAll(c => removed.Contains(c));
            layout.Cards.AddRange(newCards);
        }
    }
}
