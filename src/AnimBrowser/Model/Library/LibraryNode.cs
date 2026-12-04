using System.Collections.Generic;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    public enum NodeKind { Root, Folder, Group, Category }

    /// <summary>One node of the library tree. Group level: g: (group), ap: (automatic female/male pair), gv: (the user's
    /// group union). Category level: c: (category), pc: (same category of a pair), as: (automatic role set),
    /// cv: (the user's category union). f: = the user's folder. <see cref="Cats"/> = the raw categories whose
    /// animations this node shows itself.</summary>
    public sealed class LibraryNode
    {
        public string Id = "";
        public string Name = "";
        public NodeKind Kind;
        public bool IsAuto;
        public LibraryNode? Parent;
        public readonly List<LibraryNode> Children = new List<LibraryNode>();
        public readonly List<CatCategory> Cats = new List<CatCategory>();
        /// <summary>Unit ids merged into this node (same-name categories); the first is <see cref="Id"/>.</summary>
        public readonly List<string> Units = new List<string>();

        public int Depth
        {
            get
            {
                int d = 0;
                for (var p = Parent; p != null; p = p.Parent) d++;
                return d;
            }
        }

        public bool IsDescendantOf(LibraryNode other)
        {
            for (var p = Parent; p != null; p = p.Parent) if (p == other) return true;
            return false;
        }

        public override string ToString() => Id + " " + Name;
    }

    public enum SortMode { Mod, Name, Recent }

    /// <summary>One tile of the gallery: a card (several animations) or a single animation.</summary>
    public readonly struct Entry
    {
        public readonly CardData? Card;
        public readonly AnimRef? Single;
        /// <summary>Position in mod order (list-file order of the first member).</summary>
        public readonly int SortKey;

        public Entry(CardData? card, AnimRef? single, int sortKey)
        {
            Card = card;
            Single = single;
            SortKey = sortKey;
        }

        /// <summary>The animation the tile shows and applies first.</summary>
        public AnimRef Primary => Card != null ? Card.Members[0].Ref : Single!.Value;

        public string Key => Card != null ? Card.Id : Single!.Value.Key;
    }
}
