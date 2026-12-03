using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using HS2SandboxPlugin.AnimBrowserNext.Model.Tags;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Tags (spec §6.6): the tag filter over the current view (OR inside a tag category, AND across them),
    /// tag editing and the suggestion review.</summary>
    internal sealed partial class AnimController
    {
        public readonly FilterState TagFilter = new FilterState();
        public FacetResult TagResult { get; private set; } = new FacetResult();
        public int TagViewTotal { get; private set; }

        public bool TagFilterActive => TagFilter.Include.Count > 0 || TagFilter.Exclude.Count > 0 || TagFilter.IncludeUntagged || TagFilter.FavoritesOnly;

        public void TagFilterChanged() => RefreshEntries();

        public void ClearTagFilter()
        {
            TagFilter.Include.Clear();
            TagFilter.Exclude.Clear();
            TagFilter.IncludeUntagged = false;
            TagFilter.FavoritesOnly = false;
            RefreshEntries();
        }

        /// <summary>Filters the view by tags; counts are for the view before the tag filter.</summary>
        private List<Entry> ApplyTagFilter(List<Entry> list)
        {
            TagViewTotal = list.Count;
            var items = new List<FacetItem>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                items.Add(new FacetItem
                {
                    Index = i,
                    RelPath = e.Key,
                    NameLower = "",
                    Tags = Tags.TagsOf(e.Key).ToArray(),
                    IsFavorite = Tags.IsFavorite(e.Key),
                });
            }
            var ix = new FacetIndex(items, TagCats);
            TagResult = ix.Evaluate(TagFilter);
            if (!TagFilterActive) return list;
            var keep = new HashSet<int>(TagResult.Matches);
            var result = new List<Entry>(keep.Count);
            for (int i = 0; i < list.Count; i++)
                if (keep.Contains(i)) result.Add(list[i]);
            return result;
        }

        // ---------------------------------------------------------------- editing

        public void AddTag(IEnumerable<Entry> entries, string tag)
        {
            tag = AnimTagStore.Clean(tag);
            if (tag.Length == 0) return;
            bool known = Tags.AllTags.Contains(tag, StringComparer.OrdinalIgnoreCase);
            foreach (var e in entries) Tags.Add(e.Key, tag);
            if (!known && TagCats.CategoryOf(tag) == TagCategories.OtherId) TagCategoriesChanged();
            RefreshEntries();
        }

        public void RemoveTag(IEnumerable<Entry> entries, string tag)
        {
            foreach (var e in entries) Tags.Remove(e.Key, tag);
            RefreshEntries();
        }

        public void RenameTag(string from, string to)
        {
            to = AnimTagStore.Clean(to);
            if (to.Length == 0) return;
            string cat = TagCats.CategoryOf(from);
            Tags.RenameTag(from, to);
            TagCats.Assign(to, cat);
            Rename(TagFilter.Include, from, to);
            Rename(TagFilter.Exclude, from, to);
            TagCategoriesChanged();
            RefreshEntries();
        }

        private static void Rename(HashSet<string> set, string from, string to)
        {
            if (set.Remove(from)) set.Add(to);
        }

        public void DeleteTag(string tag)
        {
            int n = Tags.DeleteTag(tag);
            TagFilter.Include.Remove(tag);
            TagFilter.Exclude.Remove(tag);
            RefreshEntries();
            Message("Tag \u201C" + tag + "\u201D removed from " + n + " item(s).");
        }

        // ---------------------------------------------------------------- suggestions

        public List<TagSuggestion>? Suggestions { get; private set; }

        /// <summary>Suggests tags for the entries of the current view (names and places; spec §6.6).</summary>
        public void ComputeSuggestions()
        {
            var tree = Tree;
            if (tree == null) return;
            var items = Entries.Select(e => (e.Key, NameOf(e), PathOf(e.Primary))).ToList();
            try
            {
                Suggestions = TagSuggester.Suggest(items, Tags.AllTags, k => Tags.TagsOf(k));
            }
            catch (Exception ex)
            {
                Suggestions = new List<TagSuggestion>();
                Message("Suggestions failed: " + ex.Message, true);
            }
        }

        public void ClearSuggestions() => Suggestions = null;
    }
}
