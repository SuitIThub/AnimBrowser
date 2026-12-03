using System.Collections.Generic;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    /// <summary>One animation inside a card with its role: gender, ordinal (m2 = Male/1) and phase.</summary>
    public sealed class CardMember
    {
        public AnimRef Ref;
        public Gender Gender;
        public int Ordinal;
        public Phase Phase;

        public CardMember Clone() => new CardMember { Ref = Ref, Gender = Gender, Ordinal = Ordinal, Phase = Phase };
    }

    /// <summary>Several animations shown and applied as one card (automatic or the user's own).</summary>
    public sealed class CardData
    {
        public string Id = "";
        public string Name = "";
        public readonly List<CardMember> Members = new List<CardMember>();

        public CardData Clone()
        {
            var c = new CardData { Id = Id, Name = Name };
            foreach (var m in Members) c.Members.Add(m.Clone());
            return c;
        }

        /// <summary>Id of an automatic card: "auto:" + its member keys, sorted (stable across sessions).</summary>
        public static string AutoId(IEnumerable<AnimRef> refs)
        {
            var l = new List<AnimRef>(refs);
            l.Sort();
            var keys = new string[l.Count];
            for (int i = 0; i < l.Count; i++) keys[i] = l[i].Key;
            return "auto:" + string.Join("+", keys);
        }
    }
}
