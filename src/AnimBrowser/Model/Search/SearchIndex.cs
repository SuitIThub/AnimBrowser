using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using HS2SandboxPlugin.AnimBrowserNext.Model.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Search
{
    public sealed class SearchResult
    {
        /// <summary>Matching animations in library order.</summary>
        public readonly List<AnimRef> Anims = new List<AnimRef>();
        /// <summary>Gallery tiles (cards count once) that match, per node id, including all ancestors.</summary>
        public readonly Dictionary<string, int> CountByNode = new Dictionary<string, int>(StringComparer.Ordinal);
    }

    /// <summary>Full-text search over every animation (spec §6.6): its original, translated and renamed name, its card's
    /// name and the names of the nodes above it (original and shown), so "missionary" also finds "正常位" content.
    /// Every word of the query must occur. Rebuilt with the tree.</summary>
    public sealed class SearchIndex
    {
        private readonly List<(AnimRef Ref, string Text, string Entry, LibraryNode Node)> _rows = new List<(AnimRef, string, string, LibraryNode)>();

        public int Count => _rows.Count;

        public static SearchIndex Build(CatalogSnapshot s, LibraryTree t, NameResolver names)
        {
            var ix = new SearchIndex();
            var pathText = new Dictionary<LibraryNode, string>();
            foreach (var node in Walk(t.Root))
            {
                if (node.Cats.Count == 0) continue;
                foreach (var cat in node.Cats)
                {
                    if (!pathText.TryGetValue(node, out var path))
                    {
                        var parts = new List<string>();
                        for (var p = node; p != null && p.Kind != NodeKind.Root; p = p.Parent) parts.Add(p.Name);
                        foreach (var c in node.Cats)
                        {
                            parts.Add(c.Name);
                            parts.Add(s.GroupById(c.Group)?.Name ?? "");
                        }
                        pathText[node] = path = string.Join("\n", parts.Distinct().ToArray());
                    }
                    foreach (var a in Sorting.ModOrder(s.AnimsOf(cat.Group, cat.Id)))
                    {
                        if (t.Data.HideNonStudio && !a.StudioListed) continue;
                        t.CardOf.TryGetValue(a.Ref, out var card);
                        string text = a.Name + "\n" + names.Display(a.Name) + "\n" + t.AnimName(a.Ref) + "\n"
                                      + (card != null ? t.EntryName(new Entry(card, null, 0)) + "\n" : "") + path;
                        ix._rows.Add((a.Ref, text.ToLowerInvariant(), card != null ? card.Id : a.Ref.Key, node));
                    }
                }
            }
            return ix;
        }

        private static IEnumerable<LibraryNode> Walk(LibraryNode n)
        {
            yield return n;
            foreach (var c in n.Children)
                foreach (var x in Walk(c)) yield return x;
        }

        public static string[] Terms(string? query) =>
            (query ?? "").ToLowerInvariant().Split(new[] { ' ', '\t', '　' }, StringSplitOptions.RemoveEmptyEntries);

        public SearchResult Query(string? query)
        {
            var res = new SearchResult();
            var terms = Terms(query);
            if (terms.Length == 0) return res;
            var seen = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var row in _rows)
            {
                bool all = true;
                foreach (var term in terms)
                    if (row.Text.IndexOf(term, StringComparison.Ordinal) < 0) { all = false; break; }
                if (!all) continue;
                res.Anims.Add(row.Ref);
                for (var p = row.Node; p != null; p = p.Parent)
                {
                    if (!seen.TryGetValue(p.Id, out var set)) seen[p.Id] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.Add(row.Entry);
                }
            }
            foreach (var kv in seen) res.CountByNode[kv.Key] = kv.Value.Count;
            return res;
        }
    }
}
