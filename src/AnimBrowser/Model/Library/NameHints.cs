using System;
using System.Collections.Generic;
using System.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    public enum Gender { Unknown = 0, Male = 1, Female = 2 }

    public enum Phase { None = 0, In = 1, Loop = 2, Out = 3 }

    /// <summary>A parsed role label: the name without its gender marker, plus gender and ordinal
    /// ("Female B: Double Blowjob" → "Double Blowjob", Female, 1).</summary>
    public struct RoleLabel
    {
        public string Base;      // lower case, for matching
        public string Display;   // original case, for showing
        public Gender Gender;
        public int Ordinal;
        public bool HasGender;
        public bool HasOrdinal;
    }

    /// <summary>Name heuristics (engine-free): phase suffixes (in/loop/out, イン/ループ/アウト), gender labels (男/女,
    /// male/female/girl, trailing m/f, "Female A:", "女a") and role-neutral base names for matching role categories.
    /// The catalog stores no gender or phase, so everything here is a guess the user can correct.</summary>
    public static class NameHints
    {
        private static readonly string[] LoopTokens = { "loop", "ループ" };
        private static readonly string[] InTokens = { "in", "イン" };
        private static readonly string[] OutTokens = { "out", "アウト" };
        private static readonly string[] FemaleWords = { "female", "woman", "girl", "females", "women", "girls" };
        private static readonly string[] MaleWords = { "male", "man", "boy", "males", "men", "boys" };

        public static Phase Phase(string? name, out string baseName)
        {
            baseName = (name ?? "").Trim();
            if (baseName.Length == 0) return Library.Phase.None;
            if (StripSuffix(ref baseName, LoopTokens)) return Library.Phase.Loop;
            if (StripSuffix(ref baseName, OutTokens)) return Library.Phase.Out;
            if (StripSuffix(ref baseName, InTokens)) return Library.Phase.In;
            return Library.Phase.None;
        }

        private static bool StripSuffix(ref string text, string[] tokens)
        {
            foreach (var t in tokens)
            {
                if (text.Length <= t.Length || !text.EndsWith(t, StringComparison.OrdinalIgnoreCase)) continue;
                char before = text[text.Length - t.Length - 1];
                bool ascii = t[0] < 128;
                // "Login" must not count as "in": an ASCII token needs a separator (or a non-latin letter) before it
                if (ascii && char.IsLetter(before) && before < 128) continue;
                text = text.Substring(0, text.Length - t.Length).TrimEnd(' ', '_', '-', '(', '（');
                return true;
            }
            return false;
        }

        /// <summary>Gender from a label (animation, category or group name); Unknown when no marker is found.</summary>
        public static Gender Gender(string? label) => Role(label).Gender;

        /// <summary>Gender of one token, also "f2", "male1", "女1"; <paramref name="ordinal"/> = trailing number or 0.</summary>
        public static Gender TokenGender(string token, out int ordinal)
        {
            ordinal = 0;
            string t = token.ToLowerInvariant();
            int end = t.Length;
            while (end > 0 && char.IsDigit(t[end - 1])) end--;
            string head = t.Substring(0, end);
            if (end < t.Length && int.TryParse(t.Substring(end), out int n)) ordinal = n;
            if (head == "f" || head == "女" || Array.IndexOf(FemaleWords, head) >= 0) return Library.Gender.Female;
            if (head == "m" || head == "男" || Array.IndexOf(MaleWords, head) >= 0) return Library.Gender.Male;
            return Library.Gender.Unknown;
        }

        /// <summary>Lower-case name with gender markers (and the letter/number right after them) removed.</summary>
        public static string RoleBase(string? name) => Role(name).Base;

        /// <summary>The name with its gender label removed, original case ("Male Caress" → "Caress", "PH女挿入" → "PH挿入").</summary>
        public static string StripGender(string? name)
        {
            var r = Role(name);
            return r.Display.Length > 0 ? r.Display : (name ?? "").Trim();
        }

        private struct Tok
        {
            public int Start, Len;
            public string Text;
        }

        public static RoleLabel Role(string? name)
        {
            string s = name ?? "";
            var toks = SpanTokens(s);
            var drop = new bool[toks.Count];
            var res = new RoleLabel();
            // a CJK gender char starting a longer token ("女挿入") only marks gender; the rest of the token stays
            var dropFirstChar = new bool[toks.Count];
            for (int i = 0; i < toks.Count; i++)
            {
                // only the first marker is the role label ("Female: Male Restrained Standing" is a female role)
                if (res.HasGender) break;
                string t = toks[i].Text;
                Gender g = TokenGender(t, out int num);
                int ord = num > 0 ? num - 1 : 0;
                bool hasOrd = num > 0;
                if (g == Library.Gender.Unknown && t.Length == 2 && (t[0] == '男' || t[0] == '女') && IsLatinLetter(t[1]))
                {
                    g = t[0] == '男' ? Library.Gender.Male : Library.Gender.Female;
                    ord = char.ToLowerInvariant(t[1]) - 'a';
                    hasOrd = true;
                }
                else if (g == Library.Gender.Unknown && t.Length > 1 && (t[0] == '男' || t[0] == '女'))
                {
                    res.Gender = t[0] == '男' ? Library.Gender.Male : Library.Gender.Female;
                    res.HasGender = true;
                    dropFirstChar[i] = true;
                    continue;
                }
                if (g == Library.Gender.Unknown) continue;
                res.Gender = g;
                res.HasGender = true;
                drop[i] = true;
                // ordinal right after the marker: "Female A", "Male 2"
                if (!hasOrd && i + 1 < toks.Count && OnlySpaces(s, toks[i].Start + toks[i].Len, toks[i + 1].Start))
                {
                    string n = toks[i + 1].Text;
                    if (n.Length == 1 && char.ToLowerInvariant(n[0]) >= 'a' && char.ToLowerInvariant(n[0]) <= 'd')
                    {
                        ord = char.ToLowerInvariant(n[0]) - 'a';
                        hasOrd = true;
                        drop[i + 1] = true;
                    }
                    else if (IsNumber(n) && int.TryParse(n, out int k) && k >= 1 && k <= 9)
                    {
                        ord = k - 1;
                        hasOrd = true;
                        drop[i + 1] = true;
                    }
                }
                res.Ordinal = ord;
                res.HasOrdinal = hasOrd;
            }
            var lower = new List<string>();
            var display = new StringBuilder(s);
            for (int i = toks.Count - 1; i >= 0; i--)
            {
                if (drop[i]) display.Remove(toks[i].Start, toks[i].Len);
                else if (dropFirstChar[i]) display.Remove(toks[i].Start, 1);
            }
            for (int i = 0; i < toks.Count; i++)
            {
                if (drop[i]) continue;
                lower.Add((dropFirstChar[i] ? toks[i].Text.Substring(1) : toks[i].Text).ToLowerInvariant());
            }
            res.Base = string.Join(" ", lower.ToArray());
            res.Display = CleanDisplay(display.ToString());
            return res;
        }

        private static string CleanDisplay(string s)
        {
            var sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char c in s)
            {
                if (c == ' ' || c == '　') { space = sb.Length > 0; continue; }
                if (space) sb.Append(' ');
                space = false;
                sb.Append(c);
            }
            string r = sb.ToString();
            char[] edge = { ' ', ':', '：', '-', '_', '|', ',', '/' };
            r = r.Trim(edge);
            // "()" left behind by "(Male)"
            r = r.Replace("()", "").Replace("（）", "").Trim(edge);
            return r;
        }

        private static bool OnlySpaces(string s, int from, int to)
        {
            for (int i = from; i < to; i++) if (s[i] != ' ' && s[i] != '　') return false;
            return true;
        }

        private static bool IsLatinLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        private static bool IsNumber(string t)
        {
            foreach (char c in t) if (!char.IsDigit(c)) return false;
            return t.Length > 0;
        }

        /// <summary>Splits on spaces and punctuation; 男/女 inside CJK text starts its own token ("正常位女1" → "正常位", "女1").</summary>
        public static List<string> Tokens(string s)
        {
            var l = new List<string>();
            foreach (var t in SpanTokens(s)) l.Add(t.Text);
            return l;
        }

        private static List<Tok> SpanTokens(string s)
        {
            var list = new List<Tok>();
            int start = -1;
            for (int i = 0; i <= s.Length; i++)
            {
                char c = i < s.Length ? s[i] : ' ';
                bool word = i < s.Length && char.IsLetterOrDigit(c);
                if (word && (c == '男' || c == '女') && start >= 0)
                {
                    list.Add(new Tok { Start = start, Len = i - start, Text = s.Substring(start, i - start) });
                    start = i;
                    continue;
                }
                if (word && start < 0) start = i;
                else if (!word && start >= 0)
                {
                    list.Add(new Tok { Start = start, Len = i - start, Text = s.Substring(start, i - start) });
                    start = -1;
                }
            }
            return list;
        }
    }
}
