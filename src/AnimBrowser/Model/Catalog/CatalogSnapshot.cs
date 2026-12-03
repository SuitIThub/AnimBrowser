using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Catalog
{
    /// <summary>Stable reference into Studio's animation catalog: group / category / number.</summary>
    public readonly struct AnimRef : IEquatable<AnimRef>, IComparable<AnimRef>
    {
        public readonly int Group;
        public readonly int Category;
        public readonly int No;

        public AnimRef(int group, int category, int no)
        {
            Group = group;
            Category = category;
            No = no;
        }

        public string Key => Group.ToString(CultureInfo.InvariantCulture) + "/" + Category.ToString(CultureInfo.InvariantCulture) + "/" + No.ToString(CultureInfo.InvariantCulture);

        public bool Equals(AnimRef o) => Group == o.Group && Category == o.Category && No == o.No;
        public override bool Equals(object? obj) => obj is AnimRef o && Equals(o);
        public override int GetHashCode() => unchecked((Group * 397 + Category) * 397 + No);
        public static bool operator ==(AnimRef a, AnimRef b) => a.Equals(b);
        public static bool operator !=(AnimRef a, AnimRef b) => !a.Equals(b);
        public override string ToString() => Key;

        public int CompareTo(AnimRef o)
        {
            int c = Group.CompareTo(o.Group);
            if (c != 0) return c;
            c = Category.CompareTo(o.Category);
            return c != 0 ? c : No.CompareTo(o.No);
        }

        public static bool TryParse(string? token, out AnimRef result)
        {
            result = default;
            if (string.IsNullOrEmpty(token)) return false;
            string[] p = token!.Split('/');
            if (p.Length != 3) return false;
            if (!int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int g) ||
                !int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int c) ||
                !int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                return false;
            result = new AnimRef(g, c, n);
            return true;
        }
    }

    public sealed class CatGroup
    {
        public int Id;
        public string Name = "";
        public int Sort;
        /// <summary>Enumeration index in Studio's dictionary (= load order).</summary>
        public int Order;
    }

    public sealed class CatCategory
    {
        public int Group;
        public int Id;
        public string Name = "";
        public int Sort;
        public int Order;
    }

    public sealed class CatAnim
    {
        public AnimRef Ref;
        public string Name = "";
        public int Sort;
        /// <summary>Enumeration index inside its category (= order of the mod's list file).</summary>
        public int Order;
        public bool MainGame;
        public bool StudioListed;
    }

    /// <summary>Engine-free copy of Studio's animation catalog (groups → categories → animations). Read once from
    /// Studio on the main thread, then analysed off-thread. <see cref="Seal"/> builds the lookups and the
    /// <see cref="Signature"/> (changes whenever the set of animations or their names change).</summary>
    public sealed class CatalogSnapshot
    {
        public readonly List<CatGroup> Groups = new List<CatGroup>();
        public readonly List<CatCategory> Categories = new List<CatCategory>();
        public readonly List<CatAnim> Anims = new List<CatAnim>();
        public string Signature { get; private set; } = "";

        private readonly Dictionary<AnimRef, CatAnim> _anims = new Dictionary<AnimRef, CatAnim>();
        private readonly Dictionary<int, CatGroup> _groups = new Dictionary<int, CatGroup>();
        private readonly Dictionary<long, CatCategory> _cats = new Dictionary<long, CatCategory>();
        private readonly Dictionary<int, List<CatCategory>> _catsOf = new Dictionary<int, List<CatCategory>>();
        private readonly Dictionary<long, List<CatAnim>> _animsOf = new Dictionary<long, List<CatAnim>>();
        private static readonly List<CatAnim> NoAnims = new List<CatAnim>();
        private static readonly List<CatCategory> NoCats = new List<CatCategory>();

        public static long CatKey(int group, int category) => ((long)group << 32) | (uint)category;

        public void Seal()
        {
            _anims.Clear(); _groups.Clear(); _cats.Clear(); _catsOf.Clear(); _animsOf.Clear();
            foreach (var g in Groups) _groups[g.Id] = g;
            foreach (var c in Categories)
            {
                _cats[CatKey(c.Group, c.Id)] = c;
                if (!_catsOf.TryGetValue(c.Group, out var l)) _catsOf[c.Group] = l = new List<CatCategory>();
                l.Add(c);
            }
            foreach (var a in Anims)
            {
                _anims[a.Ref] = a;
                long k = CatKey(a.Ref.Group, a.Ref.Category);
                if (!_animsOf.TryGetValue(k, out var l)) _animsOf[k] = l = new List<CatAnim>();
                l.Add(a);
            }
            foreach (var l in _catsOf.Values) l.Sort((x, y) => x.Order.CompareTo(y.Order));
            foreach (var l in _animsOf.Values) l.Sort((x, y) => x.Order.CompareTo(y.Order));
            ulong h = 14695981039346656037UL;
            foreach (var a in Anims)
            {
                h = Fnv(h, a.Ref.Key);
                h = Fnv(h, a.Name);
            }
            foreach (var g in Groups) h = Fnv(h, "g" + g.Id + g.Name);
            foreach (var c in Categories) h = Fnv(h, "c" + c.Group + "/" + c.Id + c.Name);
            Signature = h.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static ulong Fnv(ulong h, string s)
        {
            foreach (char ch in s)
            {
                h ^= ch;
                h *= 1099511628211UL;
            }
            h ^= 0xFF;
            return h * 1099511628211UL;
        }

        public CatAnim? Find(AnimRef r) => _anims.TryGetValue(r, out var a) ? a : null;
        public CatGroup? GroupById(int id) => _groups.TryGetValue(id, out var g) ? g : null;
        public CatCategory? CategoryById(int group, int id) => _cats.TryGetValue(CatKey(group, id), out var c) ? c : null;
        public IReadOnlyList<CatCategory> CategoriesOf(int group) => _catsOf.TryGetValue(group, out var l) ? l : NoCats;
        public IReadOnlyList<CatAnim> AnimsOf(int group, int category) => _animsOf.TryGetValue(CatKey(group, category), out var l) ? l : NoAnims;

        // ------------------------------------------------------------------ TSV (dump, cache, test data)

        private const string Header = "#animcatalog 1";

        public string ToTsv()
        {
            var sb = new StringBuilder(Anims.Count * 40 + 64);
            sb.Append(Header).Append('\n');
            foreach (var g in Groups)
                sb.Append("G\t").Append(I(g.Id)).Append('\t').Append(I(g.Sort)).Append('\t').Append(I(g.Order)).Append('\t').Append(Esc(g.Name)).Append('\n');
            foreach (var c in Categories)
                sb.Append("C\t").Append(I(c.Group)).Append('\t').Append(I(c.Id)).Append('\t').Append(I(c.Sort)).Append('\t').Append(I(c.Order)).Append('\t').Append(Esc(c.Name)).Append('\n');
            foreach (var a in Anims)
            {
                int flags = (a.MainGame ? 1 : 0) | (a.StudioListed ? 2 : 0);
                sb.Append("A\t").Append(I(a.Ref.Group)).Append('\t').Append(I(a.Ref.Category)).Append('\t').Append(I(a.Ref.No)).Append('\t')
                  .Append(I(a.Sort)).Append('\t').Append(I(a.Order)).Append('\t').Append(I(flags)).Append('\t').Append(Esc(a.Name)).Append('\n');
            }
            return sb.ToString();
        }

        public static CatalogSnapshot FromTsv(string tsv)
        {
            var s = new CatalogSnapshot();
            foreach (var raw in tsv.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split('\t');
                try
                {
                    switch (p[0])
                    {
                        case "G" when p.Length >= 5:
                            s.Groups.Add(new CatGroup { Id = P(p[1]), Sort = P(p[2]), Order = P(p[3]), Name = Unesc(p[4]) });
                            break;
                        case "C" when p.Length >= 6:
                            s.Categories.Add(new CatCategory { Group = P(p[1]), Id = P(p[2]), Sort = P(p[3]), Order = P(p[4]), Name = Unesc(p[5]) });
                            break;
                        case "A" when p.Length >= 8:
                            int f = P(p[6]);
                            s.Anims.Add(new CatAnim
                            {
                                Ref = new AnimRef(P(p[1]), P(p[2]), P(p[3])), Sort = P(p[4]), Order = P(p[5]),
                                MainGame = (f & 1) != 0, StudioListed = (f & 2) != 0, Name = Unesc(p[7])
                            });
                            break;
                    }
                }
                catch (FormatException) { /* skip broken line */ }
            }
            s.Seal();
            return s;
        }

        private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);
        private static int P(string v) => int.Parse(v, NumberStyles.Integer, CultureInfo.InvariantCulture);

        internal static string Esc(string s)
        {
            if (s.IndexOfAny(new[] { '\\', '\t', '\n', '\r' }) < 0) return s;
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        internal static string Unesc(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    sb.Append(n == 't' ? '\t' : n == 'n' ? '\n' : n == 'r' ? '\r' : n);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
