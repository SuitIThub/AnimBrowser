using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    /// <summary>Which character gets which animation of a card — v1's group apply, unchanged (spec §7.2): female roles
    /// go to the female characters and male roles to the male ones, each in role order (f, f2, …) and in the priority
    /// order of the character list; more roles than characters rotate with <c>offset</c> on repeated clicks; roles
    /// without a gender go to anyone. A card with phases applies one phase (default: loop).</summary>
    public static class RoleAssign
    {
        /// <summary>v1's single-member apply: the member's role goes to the character of its gender at its ordinal (the first
        /// of them when there are fewer), to the first character of all when nobody has that gender; a role without a gender
        /// goes to everyone.</summary>
        public static List<int> MemberTargets(CardMember m, IReadOnlyList<int> females, IReadOnlyList<int> males, IReadOnlyList<int> anyone)
        {
            if (m.Gender == Gender.Unknown) return anyone.ToList();
            var list = m.Gender == Gender.Female ? females : males;
            if (list.Count == 0) list = anyone;
            if (list.Count == 0) return new List<int>();
            return new List<int> { list[m.Ordinal >= 0 && m.Ordinal < list.Count ? m.Ordinal : 0] };
        }

        public static List<Phase> Phases(CardData card) =>
            card.Members.Select(m => m.Phase).Where(p => p != Phase.None).Distinct().OrderBy(p => (int)p).ToList();

        public static Phase DefaultPhase(CardData card)
        {
            var ph = Phases(card);
            if (ph.Count == 0) return Phase.None;
            return ph.Contains(Phase.Loop) ? Phase.Loop : ph[0];
        }

        /// <param name="females">Female characters in priority order (ids are the caller's).</param>
        /// <param name="males">Male characters in priority order.</param>
        /// <param name="anyone">All characters in priority order (for roles without a gender).</param>
        public static List<(int Char, AnimRef Anim)> Assign(CardData card, Phase? phase, IReadOnlyList<int> females,
            IReadOnlyList<int> males, IReadOnlyList<int> anyone, int offset)
        {
            var result = new List<(int, AnimRef)>();
            bool phased = Phases(card).Count > 0;
            Phase want = phase ?? DefaultPhase(card);
            var slots = card.Members.Where(m => !phased || m.Phase == want).ToList();
            var male = slots.Where(m => m.Gender == Gender.Male).OrderBy(m => m.Ordinal).ToList();
            var female = slots.Where(m => m.Gender == Gender.Female).OrderBy(m => m.Ordinal).ToList();
            var unknown = slots.Where(m => m.Gender == Gender.Unknown).OrderBy(m => m.Ordinal).ToList();
            bool any = Stream(male, males, offset, result) | Stream(female, females, offset, result);
            if (!any && unknown.Count > 0)
            {
                if (unknown.Count == 1) foreach (int c in anyone) result.Add((c, unknown[0].Ref));
                else Stream(unknown, anyone, offset, result);
            }
            return result;
        }

        private static bool Stream(List<CardMember> slots, IReadOnlyList<int> chars, int offset, List<(int, AnimRef)> result)
        {
            if (slots.Count == 0 || chars.Count == 0) return false;
            if (slots.Count > chars.Count)
            {
                for (int j = 0; j < chars.Count; j++) result.Add((chars[j], slots[((offset % slots.Count) + j) % slots.Count].Ref));
            }
            else
            {
                for (int i = 0; i < slots.Count; i++) result.Add((chars[i], slots[i].Ref));
            }
            return true;
        }
    }
}
