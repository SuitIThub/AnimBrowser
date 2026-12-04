using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    /// <summary>A folder of the user's own (nestable). <see cref="Contents"/> holds node ids:
    /// group level (g:, ap:, gv:) or category level (c:, pc:, as:, cv:).</summary>
    public sealed class UserFolder
    {
        public string Id = "";
        public string Name = "";
        public string? ParentId;
        public int Order;
        public readonly List<string> Contents = new List<string>();
    }

    /// <summary>Several groups (or group pairs) shown as one node ("Special H" = base game + DLC).</summary>
    public sealed class GroupUnion
    {
        public string Id = "";
        public string Name = "";
        public readonly List<string> Sources = new List<string>();
    }

    /// <summary>Several category-level nodes shown as one category.</summary>
    public sealed class CategoryUnion
    {
        public string Id = "";
        public string Name = "";
        public readonly List<string> Sources = new List<string>();
    }

    /// <summary>The user layer of the library (spec §6.3), persisted as anim_library.json. Ids of things that no longer
    /// exist are kept untouched, so a mod that is removed and re-installed finds its place again.</summary>
    public sealed class LibraryData
    {
        public readonly List<UserFolder> Folders = new List<UserFolder>();
        public readonly List<GroupUnion> GroupUnions = new List<GroupUnion>();
        public readonly List<CategoryUnion> CategoryUnions = new List<CategoryUnion>();
        public readonly Dictionary<string, string> Renames = new Dictionary<string, string>(StringComparer.Ordinal);
        public readonly List<CardData> Cards = new List<CardData>();
        public readonly HashSet<string> Rejected = new HashSet<string>(StringComparer.Ordinal);
        public readonly HashSet<string> Confirmed = new HashSet<string>(StringComparer.Ordinal);
        public readonly Dictionary<string, int> NodeOrder = new Dictionary<string, int>(StringComparer.Ordinal);
        public bool HideNonStudio;

        /// <summary>Raised after every successful edit (the store saves on it).</summary>
        public event Action? Changed;

        public void Touch() => Changed?.Invoke();

        private static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 10);

        public UserFolder? Folder(string? id) => id == null ? null : Folders.FirstOrDefault(f => f.Id == id);

        // ------------------------------------------------------------------ folders

        public string CreateFolder(string name, string? parentId)
        {
            if (parentId != null && Folder(parentId) == null) parentId = null;
            var f = new UserFolder
            {
                Id = "f:" + NewId(),
                Name = string.IsNullOrWhiteSpace(name) ? "Folder" : name.Trim(),
                ParentId = parentId,
                Order = Folders.Count(x => x.ParentId == parentId)
            };
            Folders.Add(f);
            Touch();
            return f.Id;
        }

        /// <summary>True when <paramref name="folderId"/> is <paramref name="ancestorId"/> or lies inside it.</summary>
        public bool IsInside(string? folderId, string ancestorId)
        {
            var seen = new HashSet<string>();
            for (var f = Folder(folderId); f != null && seen.Add(f.Id); f = Folder(f.ParentId))
                if (f.Id == ancestorId) return true;
            return false;
        }

        /// <summary>The folder a node was moved into, or null (= its automatic place).</summary>
        public string? FolderOf(string contentId)
        {
            if (contentId.StartsWith("f:", StringComparison.Ordinal)) return Folder(contentId)?.ParentId;
            foreach (var f in Folders)
                if (f.Contents.Contains(contentId)) return f.Id;
            return null;
        }

        /// <summary>Moves a node into a folder; <paramref name="folderId"/> null puts it back where it belongs
        /// automatically (a folder: to the top level). Refuses moving a folder into itself or its own sub-folders.</summary>
        public bool Move(string contentId, string? folderId, out string reason)
        {
            reason = "";
            if (string.IsNullOrEmpty(contentId) || contentId == "root") { reason = "Nothing to move."; return false; }
            if (folderId != null && Folder(folderId) == null) { reason = "The target folder does not exist."; return false; }
            if (contentId.StartsWith("f:", StringComparison.Ordinal))
            {
                var f = Folder(contentId);
                if (f == null) { reason = "The folder does not exist."; return false; }
                if (folderId != null && IsInside(folderId, contentId)) { reason = "A folder cannot be moved into itself."; return false; }
                f.ParentId = folderId;
                f.Order = Folders.Count(x => x.ParentId == folderId && x != f);
                Touch();
                return true;
            }
            foreach (var f in Folders) f.Contents.Remove(contentId);
            Folder(folderId)?.Contents.Add(contentId);
            Touch();
            return true;
        }

        /// <summary>Deletes a folder: its sub-folders move up one level, its other contents go back to their
        /// automatic place. Nothing inside is lost.</summary>
        public bool DeleteFolder(string folderId)
        {
            var f = Folder(folderId);
            if (f == null) return false;
            foreach (var child in Folders.Where(x => x.ParentId == folderId)) child.ParentId = f.ParentId;
            Folders.Remove(f);
            Renames.Remove(folderId);
            Touch();
            return true;
        }

        // ------------------------------------------------------------------ unions

        public string UniteGroups(string name, IEnumerable<string> sources)
        {
            var src = Expand(sources, GroupUnions.Select(u => (u.Id, (IList<string>)u.Sources)));
            var u = new GroupUnion { Id = "gv:" + NewId(), Name = name.Trim() };
            u.Sources.AddRange(src);
            GroupUnions.RemoveAll(x => sources.Contains(x.Id));
            ReplaceInFolders(sources, u.Id);
            GroupUnions.Add(u);
            Touch();
            return u.Id;
        }

        public string UniteCategories(string name, IEnumerable<string> sources)
        {
            var src = Expand(sources, CategoryUnions.Select(u => (u.Id, (IList<string>)u.Sources)));
            var u = new CategoryUnion { Id = "cv:" + NewId(), Name = name.Trim() };
            u.Sources.AddRange(src);
            CategoryUnions.RemoveAll(x => sources.Contains(x.Id));
            // a source taken from another union leaves it
            foreach (var other in CategoryUnions) other.Sources.RemoveAll(s => u.Sources.Contains(s));
            CategoryUnions.RemoveAll(x => x.Sources.Count == 0);
            ReplaceInFolders(sources, u.Id);
            CategoryUnions.Add(u);
            Touch();
            return u.Id;
        }

        /// <summary>Union ids among the sources are replaced by their own sources (uniting a union with more).</summary>
        private static List<string> Expand(IEnumerable<string> sources, IEnumerable<(string Id, IList<string> Sources)> unions)
        {
            var map = unions.ToDictionary(x => x.Id, x => x.Sources);
            var list = new List<string>();
            foreach (var s in sources)
            {
                if (map.TryGetValue(s, out var inner)) { foreach (var i in inner) if (!list.Contains(i)) list.Add(i); }
                else if (!list.Contains(s)) list.Add(s);
            }
            return list;
        }

        /// <summary>When the first source sat in a folder, the union takes its place there; other sources leave folders.</summary>
        private void ReplaceInFolders(IEnumerable<string> sources, string unionId)
        {
            bool placed = false;
            foreach (var s in sources)
                foreach (var f in Folders)
                {
                    int i = f.Contents.IndexOf(s);
                    if (i < 0) continue;
                    if (!placed) { f.Contents[i] = unionId; placed = true; }
                    else f.Contents.RemoveAt(i);
                }
        }

        /// <summary>Takes one source out of a union again (the union dissolves when fewer than two remain).</summary>
        public bool PullOut(string unionId, string sourceId)
        {
            IList<string>? src = GroupUnions.FirstOrDefault(u => u.Id == unionId)?.Sources
                                 ?? CategoryUnions.FirstOrDefault(u => u.Id == unionId)?.Sources;
            if (src == null || !src.Remove(sourceId)) return false;
            if (src.Count < 2) Dissolve(unionId);
            Touch();
            return true;
        }

        public bool Dissolve(string unionId)
        {
            int n = GroupUnions.RemoveAll(u => u.Id == unionId) + CategoryUnions.RemoveAll(u => u.Id == unionId);
            if (n == 0) return false;
            foreach (var f in Folders) f.Contents.Remove(unionId);
            Renames.Remove(unionId);
            Touch();
            return true;
        }

        // ------------------------------------------------------------------ names, decisions, cards

        public void Rename(string id, string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) Renames.Remove(id);
            else Renames[id] = name!.Trim();
            if (id.StartsWith("gv:", StringComparison.Ordinal)) foreach (var u in GroupUnions.Where(u => u.Id == id)) u.Name = name?.Trim() ?? u.Name;
            if (id.StartsWith("cv:", StringComparison.Ordinal)) foreach (var u in CategoryUnions.Where(u => u.Id == id)) u.Name = name?.Trim() ?? u.Name;
            if (id.StartsWith("f:", StringComparison.Ordinal)) { var f = Folder(id); if (f != null && name != null) f.Name = name.Trim(); }
            Touch();
        }

        /// <summary>Rejection id that keeps one category out of the automatic same-name merge of its group.</summary>
        public static string NoNameMergeId(string unitId) => "nm:" + unitId;

        public void Reject(string autoId)
        {
            Rejected.Add(autoId);
            Confirmed.Remove(autoId);
            Touch();
        }

        public void Unreject(string autoId)
        {
            if (Rejected.Remove(autoId)) Touch();
        }

        public void Confirm(string autoId)
        {
            Confirmed.Add(autoId);
            Rejected.Remove(autoId);
            Touch();
        }

        /// <summary>Adds (or replaces by id) one of the user's own cards; an animation belongs to one own card only.</summary>
        public void AddCard(CardData card)
        {
            if (string.IsNullOrEmpty(card.Id)) card.Id = "u:" + NewId();
            Cards.RemoveAll(c => c.Id == card.Id);
            var refs = new HashSet<AnimRef>(card.Members.Select(m => m.Ref));
            foreach (var c in Cards) c.Members.RemoveAll(m => refs.Contains(m.Ref));
            Cards.RemoveAll(c => c.Members.Count == 0);
            Cards.Add(card);
            Touch();
        }

        public bool RemoveCard(string id)
        {
            if (Cards.RemoveAll(c => c.Id == id) == 0) return false;
            Touch();
            return true;
        }

        /// <summary>Stores the order of siblings as shown (index = position).</summary>
        public void SetOrder(IList<string> siblingIds)
        {
            for (int i = 0; i < siblingIds.Count; i++) NodeOrder[siblingIds[i]] = i;
            Touch();
        }

        // ------------------------------------------------------------------ JSON

        public string ToJson()
        {
            var sb = new StringBuilder(4096);
            sb.Append("{\n  \"version\": 1,\n  \"hideNonStudio\": ").Append(HideNonStudio ? "true" : "false").Append(",\n");
            sb.Append("  \"folders\": [");
            for (int i = 0; i < Folders.Count; i++)
            {
                var f = Folders[i];
                sb.Append(i == 0 ? "\n" : ",\n").Append("    {\"id\": ").Append(MiniJson.Quote(f.Id))
                  .Append(", \"name\": ").Append(MiniJson.Quote(f.Name))
                  .Append(", \"parent\": ").Append(f.ParentId == null ? "null" : MiniJson.Quote(f.ParentId))
                  .Append(", \"order\": ").Append(f.Order.ToString(CultureInfo.InvariantCulture))
                  .Append(", \"contents\": ").Append(StrList(f.Contents)).Append('}');
            }
            sb.Append(Folders.Count > 0 ? "\n  ],\n" : "],\n");
            sb.Append("  \"groupUnions\": [");
            for (int i = 0; i < GroupUnions.Count; i++)
                sb.Append(i == 0 ? "\n" : ",\n").Append("    {\"id\": ").Append(MiniJson.Quote(GroupUnions[i].Id))
                  .Append(", \"name\": ").Append(MiniJson.Quote(GroupUnions[i].Name)).Append(", \"sources\": ").Append(StrList(GroupUnions[i].Sources)).Append('}');
            sb.Append(GroupUnions.Count > 0 ? "\n  ],\n" : "],\n");
            sb.Append("  \"categoryUnions\": [");
            for (int i = 0; i < CategoryUnions.Count; i++)
                sb.Append(i == 0 ? "\n" : ",\n").Append("    {\"id\": ").Append(MiniJson.Quote(CategoryUnions[i].Id))
                  .Append(", \"name\": ").Append(MiniJson.Quote(CategoryUnions[i].Name)).Append(", \"sources\": ").Append(StrList(CategoryUnions[i].Sources)).Append('}');
            sb.Append(CategoryUnions.Count > 0 ? "\n  ],\n" : "],\n");
            sb.Append("  \"cards\": [");
            for (int i = 0; i < Cards.Count; i++)
            {
                var c = Cards[i];
                sb.Append(i == 0 ? "\n" : ",\n").Append("    {\"id\": ").Append(MiniJson.Quote(c.Id)).Append(", \"name\": ").Append(MiniJson.Quote(c.Name)).Append(", \"members\": [");
                for (int j = 0; j < c.Members.Count; j++)
                {
                    var m = c.Members[j];
                    if (j > 0) sb.Append(", ");
                    sb.Append("{\"ref\": ").Append(MiniJson.Quote(m.Ref.Key))
                      .Append(", \"gender\": ").Append(((int)m.Gender).ToString(CultureInfo.InvariantCulture))
                      .Append(", \"ord\": ").Append(m.Ordinal.ToString(CultureInfo.InvariantCulture))
                      .Append(", \"phase\": ").Append(((int)m.Phase).ToString(CultureInfo.InvariantCulture)).Append('}');
                }
                sb.Append("]}");
            }
            sb.Append(Cards.Count > 0 ? "\n  ],\n" : "],\n");
            sb.Append("  \"renames\": ").Append(StrMap(Renames)).Append(",\n");
            sb.Append("  \"order\": {");
            bool first = true;
            foreach (var kv in NodeOrder.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                sb.Append(first ? "" : ", ").Append(MiniJson.Quote(kv.Key)).Append(": ").Append(kv.Value.ToString(CultureInfo.InvariantCulture));
                first = false;
            }
            sb.Append("},\n");
            sb.Append("  \"rejected\": ").Append(StrList(Rejected.OrderBy(x => x, StringComparer.Ordinal))).Append(",\n");
            sb.Append("  \"confirmed\": ").Append(StrList(Confirmed.OrderBy(x => x, StringComparer.Ordinal))).Append('\n');
            sb.Append("}\n");
            return sb.ToString();
        }

        private static string StrList(IEnumerable<string> l) => "[" + string.Join(", ", l.Select(MiniJson.Quote).ToArray()) + "]";

        private static string StrMap(Dictionary<string, string> m)
        {
            if (m.Count == 0) return "{}";
            var sb = new StringBuilder("{");
            bool first = true;
            foreach (var kv in m.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                sb.Append(first ? "\n" : ",\n").Append("    ").Append(MiniJson.Quote(kv.Key)).Append(": ").Append(MiniJson.Quote(kv.Value));
                first = false;
            }
            return sb.Append("\n  }").ToString();
        }

        /// <summary>False when the text is not a library (broken or not a JSON object): the caller must keep the file aside
        /// instead of saving an empty library over it.</summary>
        public static bool TryFromJson(string? json, out LibraryData data)
        {
            data = new LibraryData();
            if (string.IsNullOrEmpty(json) || !MiniJson.TryParse(json!.TrimStart('﻿'), out var parsed) || MiniJson.Obj(parsed) == null) return false;
            data = FromJson(json);
            return true;
        }

        /// <summary>Reads anim_library.json; returns an empty library (never throws) when the text is broken.</summary>
        public static LibraryData FromJson(string? json)
        {
            var d = new LibraryData();
            if (string.IsNullOrEmpty(json) || !MiniJson.TryParse(json!.TrimStart('﻿'), out var parsed)) return d;
            var root = MiniJson.Obj(parsed);
            if (root == null) return d;
            d.HideNonStudio = MiniJson.GetBool(root, "hideNonStudio");
            foreach (var o in MiniJson.GetList(root, "folders").Select(MiniJson.Obj))
            {
                string? id = MiniJson.GetString(o, "id");
                if (string.IsNullOrEmpty(id) || d.Folder(id) != null) continue;
                var f = new UserFolder { Id = id!, Name = MiniJson.GetString(o, "name") ?? "Folder", ParentId = MiniJson.GetString(o, "parent"), Order = (int)MiniJson.GetNum(o, "order") };
                f.Contents.AddRange(Strings(o, "contents"));
                d.Folders.Add(f);
            }
            // a parent chain that loops (hand-edited file) is cut at the folder that closes it
            foreach (var f in d.Folders)
                if (f.ParentId != null && (d.Folder(f.ParentId) == null || d.IsInside(f.ParentId, f.Id))) f.ParentId = null;
            foreach (var o in MiniJson.GetList(root, "groupUnions").Select(MiniJson.Obj))
            {
                var u = new GroupUnion { Id = MiniJson.GetString(o, "id") ?? "gv:" + NewId(), Name = MiniJson.GetString(o, "name") ?? "" };
                u.Sources.AddRange(Strings(o, "sources"));
                d.GroupUnions.Add(u);
            }
            foreach (var o in MiniJson.GetList(root, "categoryUnions").Select(MiniJson.Obj))
            {
                var u = new CategoryUnion { Id = MiniJson.GetString(o, "id") ?? "cv:" + NewId(), Name = MiniJson.GetString(o, "name") ?? "" };
                u.Sources.AddRange(Strings(o, "sources"));
                d.CategoryUnions.Add(u);
            }
            foreach (var o in MiniJson.GetList(root, "cards").Select(MiniJson.Obj))
            {
                var c = new CardData { Id = MiniJson.GetString(o, "id") ?? "u:" + NewId(), Name = MiniJson.GetString(o, "name") ?? "" };
                foreach (var m in MiniJson.GetList(o, "members").Select(MiniJson.Obj))
                {
                    if (!AnimRef.TryParse(MiniJson.GetString(m, "ref"), out var r)) continue;
                    c.Members.Add(new CardMember
                    {
                        Ref = r,
                        Gender = (Gender)Clamp((int)MiniJson.GetNum(m, "gender"), 0, 2),
                        Ordinal = Clamp((int)MiniJson.GetNum(m, "ord"), 0, 9),
                        Phase = (Phase)Clamp((int)MiniJson.GetNum(m, "phase"), 0, 3)
                    });
                }
                if (c.Members.Count > 0) d.Cards.Add(c);
            }
            var ren = MiniJson.Obj(root.TryGetValue("renames", out var rv) ? rv : null);
            if (ren != null) foreach (var kv in ren) if (kv.Value is string s && s.Length > 0) d.Renames[kv.Key] = s;
            var ord = MiniJson.Obj(root.TryGetValue("order", out var ov) ? ov : null);
            if (ord != null) foreach (var kv in ord) if (kv.Value is double n) d.NodeOrder[kv.Key] = (int)n;
            foreach (var s in Strings(root, "rejected")) d.Rejected.Add(s);
            foreach (var s in Strings(root, "confirmed")) d.Confirmed.Add(s);
            return d;
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        private static IEnumerable<string> Strings(Dictionary<string, object?>? o, string key) =>
            MiniJson.GetList(o, key).OfType<string>().Where(s => s.Length > 0);
    }
}
