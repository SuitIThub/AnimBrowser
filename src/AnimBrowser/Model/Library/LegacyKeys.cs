using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    /// <summary>v1's category bucket keys, ported unchanged from v1's AnimGroupHeuristics (engine-free part only), so
    /// the import resolves v1's "node:mgc:…:&lt;bucket&gt;" names and bucket aliases exactly as v1 computed them.</summary>
    internal static class LegacyKeys
    {
        private static readonly string[] PhaseLoopTokens = { "loop", "ループ" };
        private static readonly string[] PhaseInTokens = { "in", "イン" };
        private static readonly string[] PhaseOutTokens = { "out", "アウト" };

        /// <summary>v1 bucket key of a category inside its group: normalized name + "#" + rank among same-key siblings.
        /// v1 ranked siblings by translated name; the raw name is used here (only matters for duplicates).</summary>
        public static string BucketKey(int categoryId, string name, IEnumerable<(int Id, string Name)> siblings)
        {
            string norm = NormalizeCategoryKey(name);
            if (norm.Length == 0) norm = (name ?? "").Trim().ToLowerInvariant();
            int ordinal = 0;
            foreach (var s in siblings.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Id))
            {
                string sn = NormalizeCategoryKey(s.Name);
                if (sn.Length == 0) sn = s.Name.Trim().ToLowerInvariant();
                if (!string.Equals(sn, norm, StringComparison.Ordinal)) continue;
                if (s.Id == categoryId) return norm + "#" + ordinal.ToString(CultureInfo.InvariantCulture);
                ordinal++;
            }
            return norm + "#0";
        }

        public static string NormalizeCategoryKey(string? categoryName)
        {
            if (categoryName == null || categoryName.Trim().Length == 0) return "";
            DetectGender(categoryName.Trim(), out string withoutGender);
            return NormalizeBase(withoutGender);
        }

        public static string NormalizeBase(string? name)
        {
            DetectPhase(name, out string withoutPhase);
            DetectGender(withoutPhase, out string withoutGender);
            return CollapseSpaces(withoutGender).ToLowerInvariant();
        }

        private static int DetectPhase(string? name, out string baseName)
        {
            baseName = (name ?? "").Trim();
            if (baseName.Length == 0) return 0;
            if (TryStripSuffix(baseName, PhaseLoopTokens, out string stripped)) { baseName = stripped; return 2; }
            if (TryStripSuffix(baseName, PhaseOutTokens, out stripped)) { baseName = stripped; return 3; }
            if (TryStripSuffix(baseName, PhaseInTokens, out stripped)) { baseName = stripped; return 1; }
            return 0;
        }

        private static int DetectGender(string? name, out string baseName)
        {
            baseName = (name ?? "").Trim();
            if (baseName.Length == 0) return 0;
            if (baseName[0] == '男' || baseName[0] == '女')
            {
                int g = baseName[0] == '男' ? 1 : 2;
                baseName = baseName.Substring(1).Trim();
                StripLeadingSeparator(ref baseName);
                return g;
            }
            if (TryStripWord(ref baseName, "female") || TryStripWord(ref baseName, "girl") ||
                TryStripWord(ref baseName, "woman") || TryStripTrailingToken(ref baseName, "f"))
            {
                StripLeadingSeparator(ref baseName);
                return 2;
            }
            if (TryStripWord(ref baseName, "male") || TryStripWord(ref baseName, "man") ||
                TryStripWord(ref baseName, "boy") || TryStripTrailingToken(ref baseName, "m"))
            {
                StripLeadingSeparator(ref baseName);
                return 1;
            }
            return 0;
        }

        private static bool TryStripSuffix(string text, string[] tokens, out string result)
        {
            foreach (var token in tokens)
            {
                if (text.Length > token.Length && text.EndsWith(token, StringComparison.OrdinalIgnoreCase))
                {
                    result = text.Substring(0, text.Length - token.Length).TrimEnd();
                    return true;
                }
            }
            result = text;
            return false;
        }

        private static bool TryStripWord(ref string text, string word)
        {
            int idx = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return false;
            bool leftOk = idx == 0 || !char.IsLetter(text[idx - 1]);
            int after = idx + word.Length;
            bool rightOk = after >= text.Length || !char.IsLetter(text[after]);
            if (!leftOk || !rightOk) return false;
            if (idx == 0)
            {
                text = text.Substring(after).TrimStart();
                return true;
            }
            text = CollapseSpaces((text.Substring(0, idx) + " " + text.Substring(after)).Trim());
            return true;
        }

        private static void StripLeadingSeparator(ref string text)
        {
            text = text.TrimStart();
            while (text.Length > 0 && (text[0] == ':' || text[0] == '：' || text[0] == '-' || text[0] == '_' || text[0] == '|'))
                text = text.Substring(1).TrimStart();
        }

        private static bool TryStripTrailingToken(ref string text, string token)
        {
            string trimmed = text.TrimEnd();
            if (trimmed.Length <= token.Length + 1) return false;
            if (!trimmed.EndsWith(token, StringComparison.OrdinalIgnoreCase)) return false;
            char before = trimmed[trimmed.Length - token.Length - 1];
            if (before != ' ' && before != '_' && before != '-') return false;
            text = trimmed.Substring(0, trimmed.Length - token.Length - 1).TrimEnd();
            return true;
        }

        private static string CollapseSpaces(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new StringBuilder(text.Length);
            bool prevSpace = false;
            foreach (char c in text)
            {
                if (c == ' ')
                {
                    if (!prevSpace && sb.Length > 0) sb.Append(' ');
                    prevSpace = true;
                }
                else
                {
                    sb.Append(c);
                    prevSpace = false;
                }
            }
            return sb.ToString().Trim();
        }
    }
}
